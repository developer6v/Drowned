using System;
using Drowned.Resources;
using UnityEngine;

namespace Drowned.World
{
    /// <summary>
    /// Uma etapa da área da cidade (SCRUM-212), vinda de <c>docs/balanceamento/Terras.csv</c>: o lado da área
    /// construível, quadrada e centrada no mapa, e quanto custa chegar a ela. A primeira etapa é a área inicial.
    /// </summary>
    [Serializable]
    public sealed class LandStage
    {
        [SerializeField, Min(1)] private int _side = 12;
        [SerializeField] private ResourceBundle _cost;

        /// <summary>Lado da área construível, em células.</summary>
        public int Side => _side;
        public ResourceBundle Cost => _cost;

        public LandStage(int side, ResourceBundle cost)
        {
            _side = Math.Max(1, side);
            _cost = cost.ClampedToZero();
        }
    }
}
