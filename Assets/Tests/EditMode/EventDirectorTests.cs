using System.Collections.Generic;
using System.Linq;
using Drowned.Core;
using Drowned.Population;
using Drowned.Resources;
using NUnit.Framework;

namespace Drowned.Tests
{
    public class EventDirectorTests
    {
        private ResourceManager _resources;
        private PopulationManager _population;

        [SetUp]
        public void SetUp()
        {
            _resources = new ResourceManager(new ResourceBundle(100f, 100f, 100f), 10);
            // 5 habitantes, 8 vagas de moradia
            _population = new PopulationManager(new PopulationConfig(5, 1, 1, 1, ResourceBundle.Zero), _resources, 8);
        }

        private static GameEventConfig Gain(string id, ResourceType type, float amount, int weight = 1) =>
            new GameEventConfig(id, id, "texto", GameEventType.ResourceChange, type, amount, 0, ResourceBundle.Zero, weight);

        private static GameEventConfig Modifier(string id, ResourceType type, float amount, int days) =>
            new GameEventConfig(id, id, "texto", GameEventType.ProductionModifier, type, amount, days, ResourceBundle.Zero, 1);

        private EventDirector Director(int seed, params GameEventConfig[] events) =>
            new EventDirector(events, firstDay: 3, minDays: 2, maxDays: 4, _resources, _population, new System.Random(seed));

        [Test]
        public void NadaAconteceAntesDoPrimeiroDiaEDepoisRespeitaOIntervalo()
        {
            var director = Director(1, Gain("cardume", ResourceType.Food, 30f));
            var applied = new List<string>();
            director.OnEventApplied += e => applied.Add(e.Id);

            director.AdvanceDay(2);
            Assert.IsEmpty(applied);
            director.AdvanceDay(3);
            Assert.AreEqual(1, applied.Count);
            Assert.AreEqual(130f, _resources.Stock.Food);
            Assert.That(director.NextEventDay, Is.InRange(5, 7), "próximo entre 2 e 4 dias depois do dia 3");

            for (int day = 4; day < director.NextEventDay; day++) director.AdvanceDay(day);
            Assert.AreEqual(1, applied.Count, "não dispara antes do dia marcado");
        }

        [Test]
        public void PerdaNaoDeixaOEstoqueNegativo()
        {
            var director = Director(1, Gain("vazamento", ResourceType.Oxygen, -250f));
            director.AdvanceDay(3);
            Assert.AreEqual(0f, _resources.Stock.Oxygen);
        }

        [Test]
        public void ModificadorDeProducaoDuraOsDiasEDepoisVoltaAoNormal()
        {
            var director = Director(1);
            var ended = new List<string>();
            director.OnModifierEnded += e => ended.Add(e.Id);

            director.Trigger(Modifier("corrente", ResourceType.Energy, -0.25f, 2));
            Assert.AreEqual(0.75f, _resources.ProductionMultiplier.Energy, 1e-5f);
            Assert.AreEqual(1, director.ActiveModifiers.Count);

            director.AdvanceDay(2);
            Assert.AreEqual(0.75f, _resources.ProductionMultiplier.Energy, 1e-5f, "ainda falta um dia");
            director.AdvanceDay(3);
            Assert.AreEqual(1f, _resources.ProductionMultiplier.Energy, 1e-5f);
            Assert.AreEqual(new[] { "corrente" }, ended.ToArray());
            Assert.IsEmpty(director.ActiveModifiers);
        }

        [Test]
        public void EventoComCustoViraOfertaEAceitarPagaERecebe()
        {
            var offer = new GameEventConfig("mercador", "Mercador", "texto", GameEventType.ResourceChange, ResourceType.Oxygen, 50f, 0,
                new ResourceBundle(40f, 0f, 0f), 1);
            var director = Director(1);
            var applied = new List<string>();
            director.OnEventApplied += e => applied.Add(e.Id);

            director.Trigger(offer);
            Assert.AreEqual(offer, director.PendingOffer);
            Assert.AreEqual(100f, _resources.Stock.Oxygen, "nada acontece até aceitar");
            Assert.IsEmpty(applied);

            Assert.IsTrue(director.AcceptOffer());
            Assert.IsNull(director.PendingOffer);
            Assert.AreEqual(60f, _resources.Stock.Energy);
            Assert.AreEqual(150f, _resources.Stock.Oxygen);
            Assert.AreEqual(new[] { "mercador" }, applied.ToArray());
            Assert.IsFalse(director.AcceptOffer(), "sem oferta pendente");
        }

        [Test]
        public void AceitarSemRecursoFalhaERecusarLimpa()
        {
            var offer = new GameEventConfig("caro", "Caro", "texto", GameEventType.ResourceChange, ResourceType.Oxygen, 50f, 0,
                new ResourceBundle(500f, 0f, 0f), 1);
            var director = Director(1);
            director.Trigger(offer);
            Assert.IsFalse(director.AcceptOffer());
            Assert.AreEqual(offer, director.PendingOffer, "continua pendente");
            Assert.AreEqual(100f, _resources.Stock.Energy);

            director.DeclineOffer();
            Assert.IsNull(director.PendingOffer);
        }

        [Test]
        public void SobreviventesSaoLimitadosPelasVagas()
        {
            var director = Director(1);
            director.Trigger(new GameEventConfig("s", "S", "t", GameEventType.Survivors, ResourceType.Food, 2f, 0, ResourceBundle.Zero, 1));
            Assert.AreEqual(7, _population.Population);
            director.Trigger(new GameEventConfig("s", "S", "t", GameEventType.Survivors, ResourceType.Food, 5f, 0, ResourceBundle.Zero, 1));
            Assert.AreEqual(8, _population.Population, "só havia uma vaga");
        }

        [Test]
        public void SorteioRespeitaOsPesos()
        {
            var common = Gain("comum", ResourceType.Food, 1f, weight: 9);
            var rare = Gain("raro", ResourceType.Energy, 1f, weight: 1);
            var never = Gain("nunca", ResourceType.Oxygen, 1f, weight: 0);
            var director = new EventDirector(new[] { common, rare, never }, 1, 1, 1, _resources, _population, new System.Random(7));
            var counts = new Dictionary<string, int> { { "comum", 0 }, { "raro", 0 }, { "nunca", 0 } };
            director.OnEventApplied += e => counts[e.Id]++;
            for (int day = 1; day <= 400; day++) director.AdvanceDay(day);

            Assert.AreEqual(400, counts.Values.Sum(), "um por dia com intervalo 1");
            Assert.AreEqual(0, counts["nunca"], "peso zero nunca sai");
            Assert.Greater(counts["comum"], counts["raro"] * 4);
            Assert.Greater(counts["raro"], 0);
        }

        [Test]
        public void RestoreReaplicaModificadoresERecolocaAOferta()
        {
            var mod = Modifier("nutrientes", ResourceType.Food, 0.3f, 2);
            var offer = new GameEventConfig("mercador", "Mercador", "t", GameEventType.ResourceChange, ResourceType.Oxygen, 50f, 0,
                new ResourceBundle(40f, 0f, 0f), 1);
            var director = Director(1, mod, offer);
            director.Restore(12, "mercador", new[] { ("nutrientes", 1), ("nao_existe", 3) });

            Assert.AreEqual(12, director.NextEventDay);
            Assert.AreEqual(offer, director.PendingOffer);
            Assert.AreEqual(1.3f, _resources.ProductionMultiplier.Food, 1e-5f);
            Assert.AreEqual(1, director.ActiveModifiers.Count);

            director.AdvanceDay(5);
            Assert.AreEqual(1f, _resources.ProductionMultiplier.Food, 1e-5f, "o dia que faltava passou");
        }
    }
}
