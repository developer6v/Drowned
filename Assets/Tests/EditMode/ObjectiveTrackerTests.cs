using System.Collections.Generic;
using Drowned.Core;
using Drowned.Resources;
using NUnit.Framework;

namespace Drowned.Tests
{
    public class ObjectiveTrackerTests
    {
        private ResourceManager _resources;
        private Dictionary<string, float> _world;

        [SetUp]
        public void SetUp()
        {
            _resources = new ResourceManager(new ResourceBundle(10f, 10f, 10f), 10);
            _world = new Dictionary<string, float>();
        }

        private float Measure(ObjectiveConfig o) => _world.TryGetValue(o.Id, out float v) ? v : 0f;

        private static ObjectiveConfig Objective(string id, float amount, float rewardEnergy = 0f) =>
            new ObjectiveConfig(id, "Texto " + id, ObjectiveType.Population, "", amount, new ResourceBundle(rewardEnergy, 0f, 0f));

        [Test]
        public void MostraOPrimeiroENaoCumpreAntesDaHora()
        {
            var tracker = new ObjectiveTracker(new[] { Objective("a", 8f, 30f), Objective("b", 2f) }, Measure, _resources);
            _world["a"] = 7f;
            tracker.Evaluate();
            Assert.AreEqual("a", tracker.Current.Id);
            Assert.AreEqual(7f, tracker.CurrentValue);
            Assert.AreEqual(0, tracker.CompletedCount);
            Assert.AreEqual(10f, _resources.Stock.Energy);
        }

        [Test]
        public void CumprirPagaARecompensaEPassaParaOProximo()
        {
            var tracker = new ObjectiveTracker(new[] { Objective("a", 8f, 30f), Objective("b", 2f) }, Measure, _resources);
            var done = new List<string>();
            int changes = 0;
            tracker.OnCompleted += o => done.Add(o.Id);
            tracker.OnChanged += () => changes++;

            _world["a"] = 8f;
            tracker.Evaluate();
            Assert.AreEqual(new[] { "a" }, done.ToArray());
            Assert.AreEqual(40f, _resources.Stock.Energy, "recompensa de 30 no estoque");
            Assert.AreEqual("b", tracker.Current.Id);
            Assert.AreEqual(1, changes);

            tracker.Evaluate();
            Assert.AreEqual(1, done.Count, "não paga duas vezes");
        }

        [Test]
        public void ObjetivosJaAtendidosSaoCumpridosEmCadeia()
        {
            var tracker = new ObjectiveTracker(new[] { Objective("a", 1f, 5f), Objective("b", 1f, 5f), Objective("c", 9f) }, Measure, _resources);
            _world["a"] = 1f;
            _world["b"] = 3f;
            tracker.Evaluate();
            Assert.AreEqual(2, tracker.CompletedCount);
            Assert.AreEqual("c", tracker.Current.Id);
            Assert.AreEqual(20f, _resources.Stock.Energy);
        }

        [Test]
        public void AcabarAListaERestaurarDeUmSave()
        {
            var tracker = new ObjectiveTracker(new[] { Objective("a", 1f, 5f), Objective("b", 1f, 5f) }, Measure, _resources);
            tracker.Restore(1);
            Assert.AreEqual("b", tracker.Current.Id);
            Assert.AreEqual(10f, _resources.Stock.Energy, "restaurar não paga recompensa");

            _world["b"] = 1f;
            tracker.Evaluate();
            Assert.IsTrue(tracker.AllDone);
            Assert.IsNull(tracker.Current);
            tracker.Evaluate(); // sem objetivo: não faz nada
            tracker.Restore(99);
            Assert.AreEqual(2, tracker.CompletedCount, "limitado ao tamanho da lista");
        }

        [Test]
        public void SemObjetivosNaoFazNada()
        {
            var tracker = new ObjectiveTracker(null, Measure, _resources);
            tracker.Evaluate();
            Assert.IsTrue(tracker.AllDone);
            Assert.AreEqual(0f, tracker.CurrentValue);
        }
    }
}
