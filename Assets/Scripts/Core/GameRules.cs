using System;
using System.Collections.Generic;
using Drowned.Monument;
using Drowned.Population;
using Drowned.Research;
using Drowned.Resources;
using Drowned.World;
using UnityEngine;

namespace Drowned.Core
{
    /// <summary>
    /// Regras e valores de começo de partida (SCRUM-120 / SCRUM-121). Um único asset em <c>Assets/Data/GameRules.asset</c>,
    /// gerado a partir das abas <c>Tempo</c>, <c>Inicial</c> e <c>População</c> da planilha.
    /// Os defaults são a proposta da IA registrada no Jira, só para a cena rodar antes de a planilha existir.
    /// </summary>
    [CreateAssetMenu(fileName = "GameRules", menuName = "Drowned/Game Rules", order = 1)]
    public sealed class GameRules : ScriptableObject
    {
        /// <summary>Uma estrutura já construída no início da partida.</summary>
        [Serializable]
        public class InitialStructure
        {
            public StructureData data;
            public int x;
            public int y;
            [Min(1)] public int level = 1;

            public InitialStructure() { }

            public InitialStructure(StructureData data, int x, int y, int level = 1)
            {
                this.data = data;
                this.x = x;
                this.y = y;
                this.level = level;
            }
        }

        [Header("Escala de tempo (SCRUM-119, aba Tempo)")]
        [Tooltip("Segundos reais por dia simulado na velocidade 1x.")]
        [SerializeField, Min(1f)] private float _secondsPerDay = 60f;
        [Tooltip("Ticks de simulação por dia.")]
        [SerializeField, Min(1)] private int _ticksPerDay = 24;

        [Header("Colapso (SCRUM-121, aba Tempo)")]
        [Tooltip("Dias consecutivos com energia OU oxigênio zerados até a derrota.")]
        [SerializeField, Min(1)] private int _daysToCollapse = 3;

        [Header("Reserva da obra do Monumento (SCRUM-203, aba Tempo)")]
        [Tooltip("A obra só usa o estoque que passa de N dias de consumo da cidade. 0 = pode zerar o estoque.")]
        [SerializeField, Min(0f)] private float _monumentReserveDays = 1f;

        [Header("Catálogo de estruturas (barra de construção e save)")]
        [Tooltip("Todas as estruturas construíveis, na ordem da barra inferior.")]
        [SerializeField] private List<StructureData> _structures = new List<StructureData>();

        [Header("Começo de partida (SCRUM-120, aba Inicial)")]
        [SerializeField] private ResourceBundle _initialStock = new ResourceBundle(100f, 100f, 80f);
        [SerializeField] private List<InitialStructure> _initialStructures = new List<InitialStructure>();

        [Header("População (SCRUM-132, aba População)")]
        [SerializeField] private PopulationConfig _population = new PopulationConfig();

        [Header("Especialistas (SCRUM-144 / SCRUM-150)")]
        [SerializeField] private List<SpecialistData> _specialists = new List<SpecialistData>();

        [Header("Tecnologias (SCRUM-146 / SCRUM-149)")]
        [SerializeField] private List<TechnologyData> _technologies = new List<TechnologyData>();

        [Header("Monumento (SCRUM-160 / SCRUM-163)")]
        [SerializeField] private MonumentData _monument;

        [Header("Nível de desenvolvimento (SCRUM-162)")]
        [SerializeField] private CityLevelConfig _cityLevel = new CityLevelConfig();

        [Header("Objetivos (SCRUM-211, aba Objetivos)")]
        [SerializeField] private List<ObjectiveConfig> _objectives = new List<ObjectiveConfig>();

        [Header("Eventos (SCRUM-211, abas Eventos e Tempo)")]
        [SerializeField] private List<GameEventConfig> _events = new List<GameEventConfig>();
        [Tooltip("Dia do primeiro evento.")]
        [SerializeField, Min(1)] private int _eventFirstDay = 3;
        [Tooltip("Intervalo mínimo e máximo entre eventos, em dias.")]
        [SerializeField, Min(1)] private int _eventMinDays = 3;
        [SerializeField, Min(1)] private int _eventMaxDays = 5;

        [Header("Compra de terras (SCRUM-212, aba Terras)")]
        [Tooltip("Etapas da área da cidade; a primeira é a área inicial. Vazio = sem restrição.")]
        [SerializeField] private List<LandStage> _landStages = new List<LandStage>();

        public IReadOnlyList<LandStage> LandStages => _landStages;

        /// <summary>Define as etapas de terra em memória. Para testes e para o gerador da planilha.</summary>
        public void SetLandStages(IEnumerable<LandStage> stages) =>
            _landStages = stages != null ? new List<LandStage>(stages) : new List<LandStage>();

        public IReadOnlyList<ObjectiveConfig> Objectives => _objectives;
        public IReadOnlyList<GameEventConfig> Events => _events;
        public int EventFirstDay => _eventFirstDay;
        public int EventMinDays => _eventMinDays;
        public int EventMaxDays => _eventMaxDays;

        /// <summary>Define os objetivos em memória. Para testes e para o gerador da planilha.</summary>
        public void SetObjectives(IEnumerable<ObjectiveConfig> objectives) =>
            _objectives = objectives != null ? new List<ObjectiveConfig>(objectives) : new List<ObjectiveConfig>();

        /// <summary>Define os eventos e o intervalo entre eles em memória. Para testes e para o gerador da planilha.</summary>
        public void SetEvents(IEnumerable<GameEventConfig> events, int firstDay, int minDays, int maxDays)
        {
            _events = events != null ? new List<GameEventConfig>(events) : new List<GameEventConfig>();
            _eventFirstDay = Math.Max(1, firstDay);
            _eventMinDays = Math.Max(1, minDays);
            _eventMaxDays = Math.Max(_eventMinDays, maxDays);
        }

        public float SecondsPerDay => _secondsPerDay;
        public int TicksPerDay => _ticksPerDay;
        public int DaysToCollapse => _daysToCollapse;
        public float MonumentReserveDays => _monumentReserveDays;

        /// <summary>Define a reserva da obra em memória. Para testes e para o gerador da planilha.</summary>
        public void SetMonumentReserveDays(float days) => _monumentReserveDays = Math.Max(0f, days);

        /// <summary>Define a escala de tempo em memória. Para testes e para o gerador da planilha.</summary>
        public void SetTime(float secondsPerDay, int ticksPerDay)
        {
            if (secondsPerDay < 1f) throw new ArgumentOutOfRangeException(nameof(secondsPerDay));
            if (ticksPerDay < 1) throw new ArgumentOutOfRangeException(nameof(ticksPerDay));
            _secondsPerDay = secondsPerDay;
            _ticksPerDay = ticksPerDay;
        }
        public IReadOnlyList<StructureData> Structures => _structures;
        public ResourceBundle InitialStock => _initialStock;

        /// <summary>Procura uma estrutura pelo id no catálogo e nas iniciais. Null se não existe.</summary>
        public StructureData FindStructure(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var s in _structures) if (s != null && s.Id == id) return s;
            foreach (var i in _initialStructures) if (i.data != null && i.data.Id == id) return i.data;
            return null;
        }

        /// <summary>Define o catálogo em memória. Para testes e para o gerador da planilha.</summary>
        public void SetStructureCatalog(IEnumerable<StructureData> structures)
        {
            _structures = structures != null ? new List<StructureData>(structures) : new List<StructureData>();
        }
        public IReadOnlyList<InitialStructure> InitialStructures => _initialStructures;
        public PopulationConfig Population => _population;
        public IReadOnlyList<SpecialistData> Specialists => _specialists;
        public IReadOnlyList<TechnologyData> Technologies => _technologies;
        public MonumentData Monument => _monument;
        public CityLevelConfig CityLevel => _cityLevel;

        /// <summary>Define o Monumento em memória. Para testes e para o gerador da planilha.</summary>
        public void SetMonument(MonumentData monument) => _monument = monument;

        /// <summary>Define os pesos do nível da cidade em memória. Para testes e para o gerador da planilha.</summary>
        public void SetCityLevel(CityLevelConfig config) => _cityLevel = config ?? new CityLevelConfig();

        /// <summary>Define os especialistas em memória. Para testes e para o gerador da planilha.</summary>
        public void SetSpecialists(IEnumerable<SpecialistData> specialists)
        {
            _specialists = specialists != null ? new List<SpecialistData>(specialists) : new List<SpecialistData>();
        }

        /// <summary>Define as tecnologias em memória. Para testes e para o gerador da planilha.</summary>
        public void SetTechnologies(IEnumerable<TechnologyData> technologies)
        {
            _technologies = technologies != null ? new List<TechnologyData>(technologies) : new List<TechnologyData>();
        }

        /// <summary>Cria regras em memória sem asset. Para testes e para o gerador da planilha.</summary>
        public static GameRules Create(int daysToCollapse, ResourceBundle initialStock, PopulationConfig population, params InitialStructure[] initialStructures)
        {
            if (daysToCollapse < 1) throw new ArgumentOutOfRangeException(nameof(daysToCollapse));
            var rules = CreateInstance<GameRules>();
            rules._daysToCollapse = daysToCollapse;
            rules._initialStock = initialStock;
            rules._population = population ?? throw new ArgumentNullException(nameof(population));
            rules._initialStructures = new List<InitialStructure>(initialStructures);
            return rules;
        }
    }
}
