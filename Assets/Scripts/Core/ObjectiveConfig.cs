using System;
using Drowned.Resources;
using UnityEngine;

namespace Drowned.Core
{
    /// <summary>O que um objetivo mede (SCRUM-211). O valor medido precisa chegar a <see cref="ObjectiveConfig.Amount"/>.</summary>
    public enum ObjectiveType
    {
        /// <summary>Número de habitantes.</summary>
        Population = 0,
        /// <summary>Quantidade de estruturas com o id em <see cref="ObjectiveConfig.Target"/> (vazio = todas).</summary>
        StructureCount = 1,
        /// <summary>Saldo por dia do recurso em <see cref="ObjectiveConfig.Target"/> (Energy, Oxygen ou Food).</summary>
        NetPerDay = 2,
        TechnologiesResearched = 3,
        SpecialistsUnlocked = 4,
        /// <summary>Etapas do Monumento concluídas.</summary>
        MonumentStage = 5,
        CityLevel = 6,
        /// <summary>Etapas de terra compradas (ampliações da cúpula, SCRUM-212).</summary>
        LandLevel = 7,
    }

    /// <summary>
    /// Um objetivo curto com recompensa, vindo de <c>docs/balanceamento/Objetivos.csv</c> (SCRUM-211).
    /// Só dados; quem acompanha é o <see cref="ObjectiveTracker"/>.
    /// </summary>
    [Serializable]
    public sealed class ObjectiveConfig
    {
        [SerializeField] private string _id;
        [SerializeField] private string _text;
        [SerializeField] private ObjectiveType _type;
        [SerializeField] private string _target;
        [SerializeField] private float _amount;
        [SerializeField] private ResourceBundle _reward;

        public string Id => _id;
        /// <summary>Texto mostrado ao jogador, em português.</summary>
        public string Text => _text;
        public ObjectiveType Type => _type;
        public string Target => _target;
        public float Amount => _amount;
        public ResourceBundle Reward => _reward;

        public ObjectiveConfig(string id, string text, ObjectiveType type, string target, float amount, ResourceBundle reward)
        {
            _id = id;
            _text = text;
            _type = type;
            _target = target ?? "";
            _amount = amount;
            _reward = reward.ClampedToZero();
        }
    }
}
