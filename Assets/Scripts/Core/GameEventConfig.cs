using System;
using Drowned.Resources;
using UnityEngine;

namespace Drowned.Core
{
    /// <summary>O que um evento faz (SCRUM-211).</summary>
    public enum GameEventType
    {
        /// <summary>Soma <see cref="GameEventConfig.Amount"/> (pode ser negativo) ao estoque do recurso, uma vez.</summary>
        ResourceChange = 0,
        /// <summary>Soma <see cref="GameEventConfig.Amount"/> ao multiplicador de produção do recurso por alguns dias.</summary>
        ProductionModifier = 1,
        /// <summary>Chegam <see cref="GameEventConfig.Amount"/> habitantes, limitados pelas vagas de moradia.</summary>
        Survivors = 2,
    }

    /// <summary>
    /// Um evento aleatório, vindo de <c>docs/balanceamento/Eventos.csv</c> (SCRUM-211). Com <see cref="Cost"/> é uma
    /// oferta: o jogador aceita (paga e recebe o efeito) ou recusa. Sem custo, simplesmente acontece.
    /// </summary>
    [Serializable]
    public sealed class GameEventConfig
    {
        [SerializeField] private string _id;
        [SerializeField] private string _title;
        [SerializeField] private string _text;
        [SerializeField] private GameEventType _type;
        [SerializeField] private ResourceType _resource;
        [SerializeField] private float _amount;
        [SerializeField] private int _durationDays;
        [SerializeField] private ResourceBundle _cost;
        [SerializeField] private int _weight = 1;

        public string Id => _id;
        public string Title => _title;
        public string Text => _text;
        public GameEventType Type => _type;
        public ResourceType Resource => _resource;
        public float Amount => _amount;
        /// <summary>Dias que um <see cref="GameEventType.ProductionModifier"/> dura.</summary>
        public int DurationDays => _durationDays;
        public ResourceBundle Cost => _cost;
        /// <summary>Peso no sorteio: maior = mais frequente.</summary>
        public int Weight => _weight;
        public bool IsOffer => !_cost.IsZero;

        public GameEventConfig(string id, string title, string text, GameEventType type, ResourceType resource, float amount,
            int durationDays, ResourceBundle cost, int weight)
        {
            _id = id;
            _title = title;
            _text = text;
            _type = type;
            _resource = resource;
            _amount = amount;
            _durationDays = Math.Max(0, durationDays);
            _cost = cost.ClampedToZero();
            _weight = Math.Max(0, weight);
        }
    }
}
