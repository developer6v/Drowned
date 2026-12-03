using Drowned.Core;
using UnityEngine;

namespace Drowned.World
{
    /// <summary>
    /// Ponte entre a cena e o <see cref="LandManager"/> (SCRUM-212): escurece o chão das terras ainda não compradas,
    /// mantém a grade do modo construção igual à área construível e redesenha a cúpula quando a cidade cresce.
    /// </summary>
    public sealed class LandBehaviour : MonoBehaviour
    {
        [Tooltip("Cor multiplicada no chão das terras ainda não compradas.")]
        [SerializeField] private Color _lockedShade = new Color(0.5f, 0.56f, 0.68f, 1f);

        private TilemapMapBehaviour _map;
        private ProtectionDome _dome;
        private LandManager _land;

        /// <summary>Define o mapa e a cúpula por código (bootstrap da demo). Chame antes do Start.</summary>
        public void Configure(TilemapMapBehaviour map, ProtectionDome dome)
        {
            _map = map;
            _dome = dome;
        }

        private void Start()
        {
            var gm = GameManagerBehaviour.Instance;
            if (gm == null || gm.Game == null || _map == null) { enabled = false; return; }
            _land = gm.Game.Land;
            _land.OnExpanded += HandleExpanded;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_land != null) _land.OnExpanded -= HandleExpanded;
        }

        private void HandleExpanded(int _) => Refresh();

        private void Refresh()
        {
            if (_land == null || !_land.HasStages) return;
            _map.RefreshBuildableTiles();
            var grid = _map.Map;
            for (int x = 0; x < grid.Width; x++)
                for (int y = 0; y < grid.Height; y++)
                    _map.SetGroundShade(x, y, _land.IsLocked(x, y) ? _lockedShade : Color.white);
            if (_dome != null)
            {
                var b = _land.Bounds;
                _dome.Build(_map, b.x0, b.y0, b.x1, b.y1);
            }
        }
    }
}
