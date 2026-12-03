using System;
using System.Collections.Generic;
using System.Linq;
using Drowned.Resources;

namespace Drowned.World
{
    /// <summary>
    /// Compra de terras (SCRUM-212): a cidade começa numa área menor em volta do centro do mapa e o jogador paga
    /// para ampliá-la, etapa por etapa. Fora da área atual as células deixam de ser construíveis (e, com isso, de
    /// ser andáveis). Sem etapas configuradas, não restringe nada. Lógica pura, testável.
    /// </summary>
    public sealed class LandManager
    {
        /// <summary>A área mudou (compra ou carga de save). O argumento é a etapa atual.</summary>
        public event Action<int> OnExpanded;

        public IReadOnlyList<LandStage> Stages { get; }
        /// <summary>Etapa atual (0 = área inicial).</summary>
        public int Level { get; private set; }
        public bool HasStages => Stages.Count > 0;
        public bool IsMax => Level >= Stages.Count - 1;
        /// <summary>Próxima etapa a comprar; null na última.</summary>
        public LandStage Next => IsMax ? null : Stages[Level + 1];

        private readonly GridMap _grid;
        private readonly ResourceManager _resources;
        // O que o mapa permite construir com a área toda liberada (sem a borda e sem o Monumento)
        private readonly bool[,] _potential;

        public LandManager(GridMap grid, ResourceManager resources, IEnumerable<LandStage> stages)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
            Stages = (stages ?? Enumerable.Empty<LandStage>()).Where(s => s != null).ToList();
            _potential = new bool[grid.Width, grid.Height];
            for (int x = 0; x < grid.Width; x++)
                for (int y = 0; y < grid.Height; y++)
                    _potential[x, y] = grid.IsBuildable(x, y);
            if (HasStages) Apply();
        }

        /// <summary>Retângulo de células [x0, x1] × [y0, y1] de uma área quadrada de lado <paramref name="side"/> centrada no mapa.</summary>
        public static (int x0, int y0, int x1, int y1) BoundsFor(int side, int mapWidth, int mapHeight)
        {
            int w = Math.Max(1, Math.Min(side, mapWidth));
            int h = Math.Max(1, Math.Min(side, mapHeight));
            int x0 = (mapWidth - w) / 2, y0 = (mapHeight - h) / 2;
            return (x0, y0, x0 + w - 1, y0 + h - 1);
        }

        /// <summary>Área da etapa atual; o mapa inteiro quando não há etapas.</summary>
        public (int x0, int y0, int x1, int y1) Bounds =>
            HasStages ? BoundsFor(Stages[Level].Side, _grid.Width, _grid.Height) : (0, 0, _grid.Width - 1, _grid.Height - 1);

        /// <summary>A célula está dentro da área já comprada.</summary>
        public bool IsInside(int x, int y)
        {
            var b = Bounds;
            return x >= b.x0 && x <= b.x1 && y >= b.y0 && y <= b.y1;
        }

        /// <summary>A célula poderá ser construível em alguma etapa (não é borda do mapa nem Monumento).</summary>
        public bool IsPotential(int x, int y) => _grid.InBounds(x, y) && _potential[x, y];

        /// <summary>Ainda não comprada: construível no mapa, mas fora da área atual.</summary>
        public bool IsLocked(int x, int y) => IsPotential(x, y) && !IsInside(x, y);

        /// <summary>Compra a próxima etapa. Falso na última etapa ou sem saldo (<paramref name="missing"/> diz o que falta).</summary>
        public bool TryExpand(out ResourceBundle missing)
        {
            missing = ResourceBundle.Zero;
            if (IsMax) return false;
            if (!_resources.TrySpend(Next.Cost, out missing)) return false;
            Level++;
            Apply();
            OnExpanded?.Invoke(Level);
            return true;
        }

        /// <summary>Restaura de um save. Valores fora da faixa são ajustados (um número grande libera tudo).</summary>
        public void Restore(int level)
        {
            if (!HasStages) return;
            Level = Math.Max(0, Math.Min(level, Stages.Count - 1));
            Apply();
            OnExpanded?.Invoke(Level);
        }

        private void Apply()
        {
            for (int x = 0; x < _grid.Width; x++)
                for (int y = 0; y < _grid.Height; y++)
                    _grid.SetBuildable(x, y, _potential[x, y] && IsInside(x, y));
        }
    }
}
