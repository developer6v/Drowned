using Drowned.World;
using NUnit.Framework;

namespace Drowned.Tests
{
    public class InhabitantMathTests
    {
        [Test]
        public void Direcao_pelos_quatro_quadrantes_da_tela()
        {
            Assert.AreEqual(InhabitantMath.FacingDownLeft, InhabitantMath.DirectionIndex(-1f, -0.5f));
            Assert.AreEqual(InhabitantMath.FacingDownRight, InhabitantMath.DirectionIndex(1f, -0.5f));
            Assert.AreEqual(InhabitantMath.FacingUpRight, InhabitantMath.DirectionIndex(1f, 0.5f));
            Assert.AreEqual(InhabitantMath.FacingUpLeft, InhabitantMath.DirectionIndex(-1f, 0.5f));
        }

        [Test]
        public void Parado_mantem_a_direcao_atual()
        {
            Assert.AreEqual(InhabitantMath.FacingUpLeft, InhabitantMath.DirectionIndex(0f, 0f, InhabitantMath.FacingUpLeft));
        }

        [Test]
        public void Quantidade_limitada_pelo_maximo_e_nunca_negativa()
        {
            Assert.AreEqual(5, InhabitantMath.WalkerCount(5, 24));
            Assert.AreEqual(24, InhabitantMath.WalkerCount(300, 24));
            Assert.AreEqual(0, InhabitantMath.WalkerCount(-3, 24));
            Assert.AreEqual(0, InhabitantMath.WalkerCount(10, 0));
        }

        [Test]
        public void Balanco_do_passo_fica_entre_zero_e_a_altura()
        {
            for (int i = 0; i < 100; i++)
                Assert.That(InhabitantMath.StepBob(i * 0.13f, 0.3f, 2.2f, 0.035f), Is.InRange(0f, 0.035f + 1e-6f));
        }

        [Test]
        public void Primeiros_mergulhadores_viram_os_especialistas_desbloqueados()
        {
            Assert.AreEqual(0, InhabitantMath.SpecialistSlot(0, 2, 10));
            Assert.AreEqual(1, InhabitantMath.SpecialistSlot(1, 2, 10));
            Assert.AreEqual(-1, InhabitantMath.SpecialistSlot(2, 2, 10), "terceiro é habitante comum");
            Assert.AreEqual(-1, InhabitantMath.SpecialistSlot(0, 0, 10), "sem especialista desbloqueado");
            Assert.AreEqual(-1, InhabitantMath.SpecialistSlot(3, 4, 3), "fora da quantidade desenhada");
            Assert.AreEqual(-1, InhabitantMath.SpecialistSlot(-1, 4, 10));
        }

        // ------------------------------------------------------------------ rota em grade (SCRUM-199)

        private static GridMap OpenGrid(int w, int h)
        {
            var g = new GridMap(w, h);
            g.SetBuildableRect(0, 0, w, h, true);
            return g;
        }

        [Test]
        public void Caminho_contorna_estrutura_no_meio()
        {
            var g = OpenGrid(5, 5);
            g.Place(1, 1, 3, 3); // bloco 3x3 no meio
            var path = InhabitantMath.FindPath(g, 0, 2, 4, 2);
            Assert.IsNotNull(path);
            Assert.AreEqual((4, 2), path[path.Count - 1]);
            foreach (var c in path) Assert.IsFalse(g.IsOccupied(c.x, c.y), $"passou por cima da estrutura em {c}");
            // Cada passo é vizinho do anterior (4 direções)
            var prev = (x: 0, y: 2);
            foreach (var c in path)
            {
                Assert.AreEqual(1, System.Math.Abs(c.x - prev.x) + System.Math.Abs(c.y - prev.y));
                prev = c;
            }
            Assert.AreEqual(8, path.Count, "contorno mais curto: sobe 2, anda 4, desce 2");
        }

        [Test]
        public void Caminho_vazio_quando_ja_esta_no_destino_e_null_se_bloqueado()
        {
            var g = OpenGrid(3, 3);
            Assert.AreEqual(0, InhabitantMath.FindPath(g, 1, 1, 1, 1).Count);
            g.Place(2, 2);
            Assert.IsNull(InhabitantMath.FindPath(g, 0, 0, 2, 2), "destino ocupado");
            Assert.IsNull(InhabitantMath.FindPath(g, 0, 0, 5, 5), "fora do mapa");
        }

        [Test]
        public void Caminho_null_quando_isolado()
        {
            var g = OpenGrid(5, 1);
            g.Place(2, 0); // parede no meio de um corredor
            Assert.IsNull(InhabitantMath.FindPath(g, 0, 0, 4, 0));
        }

        [Test]
        public void Habitante_em_cima_de_estrutura_nova_consegue_sair()
        {
            var g = OpenGrid(4, 4);
            g.Place(1, 1, 2, 2); // construíram em cima dele, em (1,1)
            var path = InhabitantMath.FindPath(g, 1, 1, 3, 3);
            Assert.IsNotNull(path);
            foreach (var c in path) Assert.IsTrue(InhabitantMath.IsWalkable(g, c.x, c.y));
        }

        [Test]
        public void Habitante_desenha_entre_as_fileiras_de_estrutura()
        {
            // Estrutura com âncora na fileira 10 (x + y)
            int building = StructureManagerBehaviour.SortingOrderFor(4, 6);
            Assert.Greater(StructureManagerBehaviour.WalkerSortingOrderFor(5, 5), building, "mesma fileira: na frente");
            Assert.Greater(StructureManagerBehaviour.WalkerSortingOrderFor(3, 6), building, "fileira da frente: na frente");
            Assert.Less(StructureManagerBehaviour.WalkerSortingOrderFor(5, 6), building, "fileira de trás: atrás");
            Assert.AreNotEqual(StructureManagerBehaviour.WalkerSortingOrderFor(5, 6), building, "sem empate");
        }

        [Test]
        public void Trabalhadores_da_obra_sao_um_terco_com_piso_e_teto()
        {
            Assert.AreEqual(0, InhabitantMath.WorkerCount(12, siteActive: false, max: 6), "obra parada");
            Assert.AreEqual(0, InhabitantMath.WorkerCount(0, true, 6), "ninguém na cidade");
            Assert.AreEqual(1, InhabitantMath.WorkerCount(2, true, 6), "pelo menos um");
            Assert.AreEqual(4, InhabitantMath.WorkerCount(12, true, 6));
            Assert.AreEqual(6, InhabitantMath.WorkerCount(24, true, 6), "teto");
        }

        [Test]
        public void Postos_da_obra_sao_as_celulas_livres_em_volta_da_pegada()
        {
            var g = new GridMap(8, 8);
            g.SetBuildableRect(0, 0, 8, 8, true);
            g.SetBuildableRect(3, 3, 2, 2, false);        // Monumento 2x2 em (3,3): não é andável
            var ring = InhabitantMath.RingCells(g, 3, 3, 2, 2);
            Assert.AreEqual(12, ring.Count, "4x4 menos o miolo 2x2");
            Assert.IsFalse(ring.Contains((3, 3)));
            Assert.IsTrue(ring.Contains((2, 2)));
            Assert.IsTrue(ring.Contains((5, 5)));

            g.Place(2, 2);                                // construíram num dos postos
            Assert.AreEqual(11, InhabitantMath.RingCells(g, 3, 3, 2, 2).Count);
        }

        [Test]
        public void Pegada_grande_fica_atras_de_quem_esta_colado_na_frente()
        {
            // Monumento 4x4 com âncora em (10,10) ocupa x e y de 10 a 13 (SCRUM-203)
            int monument = StructureManagerBehaviour.SortingOrderFor(10, 10, 4, 4);
            Assert.Greater(StructureManagerBehaviour.SortingOrderFor(13, 9), monument, "colada na frente, lado y");
            Assert.Greater(StructureManagerBehaviour.SortingOrderFor(9, 13), monument, "colada na frente, lado x");
            Assert.Greater(StructureManagerBehaviour.WalkerSortingOrderFor(12, 9), monument, "habitante na frente");
            Assert.Less(StructureManagerBehaviour.SortingOrderFor(14, 10), monument, "colada atrás, lado x");
            Assert.Less(StructureManagerBehaviour.SortingOrderFor(10, 14), monument, "colada atrás, lado y");
            Assert.Less(StructureManagerBehaviour.WalkerSortingOrderFor(14, 10), monument, "habitante atrás");

            // 2x2 em (4,4): a vizinha da diagonal da frente não empata mais
            int farm = StructureManagerBehaviour.SortingOrderFor(4, 4, 2, 2);
            Assert.Greater(StructureManagerBehaviour.SortingOrderFor(5, 3), farm);
            Assert.Greater(StructureManagerBehaviour.SortingOrderFor(3, 5), farm);
            Assert.AreEqual(StructureManagerBehaviour.SortingOrderFor(7, 2), StructureManagerBehaviour.SortingOrderFor(7, 2, 1, 1), "1x1 não muda");
        }
    }
}
