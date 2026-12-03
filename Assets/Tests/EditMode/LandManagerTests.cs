using System.Collections.Generic;
using Drowned.Resources;
using Drowned.World;
using NUnit.Framework;

namespace Drowned.Tests
{
    public class LandManagerTests
    {
        private GridMap _grid;
        private ResourceManager _resources;

        [SetUp]
        public void SetUp()
        {
            // Mapa 12x12 com borda de 1 não construível e um "Monumento" 2x2 no centro
            _grid = new GridMap(12, 12);
            _grid.SetBuildableRect(1, 1, 10, 10, true);
            _grid.SetBuildableRect(5, 5, 2, 2, false);
            _resources = new ResourceManager(new ResourceBundle(100f, 100f, 100f), 10);
        }

        private static LandStage[] Stages() => new[]
        {
            new LandStage(4, ResourceBundle.Zero),
            new LandStage(8, new ResourceBundle(60f, 0f, 0f)),
            new LandStage(10, new ResourceBundle(500f, 0f, 0f)),
        };

        [Test]
        public void SemEtapasNaoRestringeNada()
        {
            int before = _grid.BuildableCount;
            var land = new LandManager(_grid, _resources, null);
            Assert.IsFalse(land.HasStages);
            Assert.IsTrue(land.IsMax);
            Assert.IsNull(land.Next);
            Assert.AreEqual(before, _grid.BuildableCount);
            Assert.IsFalse(land.TryExpand(out _));
            Assert.AreEqual((0, 0, 11, 11), land.Bounds);
        }

        [Test]
        public void ComecaNaAreaInicialCentrada()
        {
            var land = new LandManager(_grid, _resources, Stages());
            Assert.AreEqual((4, 4, 7, 7), land.Bounds, "4x4 centrado em 12x12");
            Assert.AreEqual(12, _grid.BuildableCount, "16 células menos as 4 do Monumento");
            Assert.IsTrue(_grid.IsBuildable(4, 4));
            Assert.IsFalse(_grid.IsBuildable(3, 4), "fora da área");
            Assert.IsFalse(_grid.IsBuildable(5, 5), "Monumento continua bloqueado");
            Assert.IsTrue(land.IsLocked(3, 4), "comprável mais tarde");
            Assert.IsFalse(land.IsLocked(0, 0), "a borda do mapa nunca é comprável");
            Assert.IsFalse(land.IsPotential(5, 5));
        }

        [Test]
        public void ExpandirCobraELiberaAArea()
        {
            var land = new LandManager(_grid, _resources, Stages());
            var levels = new List<int>();
            land.OnExpanded += levels.Add;

            Assert.IsTrue(land.TryExpand(out var missing));
            Assert.IsTrue(missing.IsZero);
            Assert.AreEqual(1, land.Level);
            Assert.AreEqual(40f, _resources.Stock.Energy);
            Assert.AreEqual((2, 2, 9, 9), land.Bounds);
            Assert.AreEqual(60, _grid.BuildableCount, "64 menos o Monumento");
            Assert.IsTrue(_grid.IsBuildable(3, 4));
            Assert.AreEqual(new[] { 1 }, levels.ToArray());
        }

        [Test]
        public void SemSaldoNaoExpandeEDizOQueFalta()
        {
            var land = new LandManager(_grid, _resources, Stages());
            land.TryExpand(out _);
            Assert.IsFalse(land.TryExpand(out var missing));
            Assert.AreEqual(460f, missing.Energy, "custa 500, há 40");
            Assert.AreEqual(1, land.Level);
            Assert.AreEqual(40f, _resources.Stock.Energy, "nada foi cobrado");
        }

        [Test]
        public void UltimaEtapaLiberaTudoENaoPassaDisso()
        {
            var land = new LandManager(_grid, _resources, Stages());
            _resources.Add(new ResourceBundle(1000f, 0f, 0f));
            land.TryExpand(out _);
            land.TryExpand(out _);
            Assert.IsTrue(land.IsMax);
            Assert.IsNull(land.Next);
            Assert.AreEqual(96, _grid.BuildableCount, "10x10 menos o Monumento: a área toda do mapa");
            Assert.IsFalse(land.TryExpand(out _));
        }

        [Test]
        public void EstruturaConstruidaContinuaNoLugarAoExpandir()
        {
            var land = new LandManager(_grid, _resources, Stages());
            int id = _grid.Place(4, 4);
            land.TryExpand(out _);
            Assert.AreEqual(id, _grid.OccupantAt(4, 4));
            Assert.IsTrue(_grid.IsBuildable(4, 4));
        }

        [Test]
        public void RestoreAjustaAEtapaENumeroGrandeLiberaTudo()
        {
            var land = new LandManager(_grid, _resources, Stages());
            land.Restore(1);
            Assert.AreEqual(1, land.Level);
            Assert.AreEqual(100f, _resources.Stock.Energy, "restaurar não cobra");
            Assert.AreEqual(60, _grid.BuildableCount);

            land.Restore(int.MaxValue); // save antigo, de antes da compra de terras
            Assert.IsTrue(land.IsMax);
            Assert.AreEqual(96, _grid.BuildableCount);
        }

        [Test]
        public void LadoMaiorQueOMapaEhLimitado()
        {
            Assert.AreEqual((0, 0, 11, 11), LandManager.BoundsFor(40, 12, 12));
            Assert.AreEqual((1, 1, 10, 10), LandManager.BoundsFor(10, 12, 12));
        }
    }
}
