using System;
using System.Linq;
using Drowned.Monument;
using Drowned.Population;
using Drowned.Research;
using Drowned.Resources;
using Drowned.World;

namespace Drowned.Core
{
    /// <summary>
    /// Raiz de composição da simulação (SCRUM-175). Cria e liga os sistemas puros a partir de <see cref="GameRules"/>,
    /// do <see cref="GameClock"/> e do <see cref="GridMap"/>, e controla o estado da partida.
    /// Os Behaviours de cada sistema só pegam as referências daqui e fazem a ponte com a cena.
    ///
    /// Ordem por dia (OnNewDay): colapso avalia o dia que fechou, depois a população cresce ou encolhe.
    /// </summary>
    public sealed class GameManager : IDisposable
    {
        public event Action<GameState> OnStateChanged;

        public GameState State { get; private set; } = GameState.Playing;
        public bool IsOver => State != GameState.Playing;

        public GameRules Rules { get; }
        public GameClock Clock { get; }
        public GridMap Grid { get; }
        public ResourceManager Resources { get; }
        public PopulationManager Population { get; }
        public StructureManager Structures { get; }
        public SpecialistManager Specialists { get; }
        public ResearchManager Research { get; }
        public MonumentManager Monument { get; }
        public CityLevel City { get; }
        public CollapseMonitor Collapse { get; }
        public GameStats Stats { get; }
        public LandManager Land { get; }
        public ObjectiveTracker Objectives { get; }
        public EventDirector Events { get; }

        public GameManager(GameRules rules, GameClock clock, GridMap grid)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));

            Resources = new ResourceManager(rules.InitialStock, clock.TicksPerDay);
            // Antes de tudo que olha o grid: restringe a área construível à etapa inicial das terras (SCRUM-212)
            Land = new LandManager(Grid, Resources, rules.LandStages);
            Population = new PopulationManager(rules.Population, Resources);
            Structures = new StructureManager(Grid, Resources, Population);
            Specialists = new SpecialistManager(rules.Specialists, Population, Resources, Structures);
            Research = new ResearchManager(rules.Technologies, clock.TicksPerDay, Resources, Population, Structures);
            Structures.SetUnlockRules(Research);
            Research.SetBaseSpeedMultiplier(Specialists.ResearchSpeedMultiplier);
            Specialists.OnResearchSpeedChanged += Research.SetBaseSpeedMultiplier;
            Monument = new MonumentManager(rules.Monument, clock.TicksPerDay, Resources, Population, Specialists, Research, rules.MonumentReserveDays);
            City = new CityLevel(rules.CityLevel, Population, Structures, Research);
            Collapse = new CollapseMonitor(rules.DaysToCollapse, Resources);
            Stats = new GameStats(Clock, Population, Structures);
            Objectives = new ObjectiveTracker(rules.Objectives, Measure, Resources);
            Events = new EventDirector(rules.Events, rules.EventFirstDay, rules.EventMinDays, rules.EventMaxDays,
                Resources, Population, new Random());
            Research.OnResearched += HandleResearched;
            Monument.OnStageCompleted += HandleStageCompleted;
            Monument.OnCompleted += ReportVictory;

            Clock.OnTick += HandleTick;
            Clock.OnNewDay += HandleNewDay;
            Collapse.OnCollapse += HandleCollapse;
        }

        /// <summary>
        /// Coloca as estruturas iniciais das regras sem cobrar. Chame depois de os Behaviours terem assinado
        /// <c>Structures.OnStructureBuilt</c>, para os sprites aparecerem. Devolve quantas foram colocadas.
        /// </summary>
        public int PlaceInitialStructures()
        {
            int placed = 0;
            foreach (var s in Rules.InitialStructures)
            {
                if (s.data == null) continue;
                if (Structures.PlaceFree(s.data, s.x, s.y, s.level) != null) placed++;
            }
            Stats.ExcludeFromBuilt(placed);
            return placed;
        }

        /// <summary>Chamado pelo MonumentManager quando a última etapa é concluída (SCRUM-175).</summary>
        public void ReportVictory() => End(GameState.Victory);

        private void HandleTick(int tickOfDay)
        {
            if (IsOver) return;
            Resources.Tick();
            Research.Tick();
            Monument.Tick();
            Objectives.Evaluate();
        }

        /// <summary>Quanto o mundo mede agora para um objetivo (SCRUM-211).</summary>
        private float Measure(ObjectiveConfig objective)
        {
            switch (objective.Type)
            {
                case ObjectiveType.Population: return Population.Population;
                case ObjectiveType.StructureCount:
                    return Structures.Instances.Count(i => string.IsNullOrEmpty(objective.Target) || i.Data.Id == objective.Target);
                case ObjectiveType.NetPerDay:
                    return Enum.TryParse(objective.Target, true, out ResourceType type) ? Resources.NetPerDay[type] : 0f;
                case ObjectiveType.TechnologiesResearched: return Research.Researched.Count;
                case ObjectiveType.SpecialistsUnlocked: return Specialists.UnlockedCount;
                case ObjectiveType.MonumentStage: return Monument.CurrentStageIndex;
                case ObjectiveType.CityLevel: return City.Level;
                case ObjectiveType.LandLevel: return Land.Level;
                default: return 0f;
            }
        }

        private void HandleResearched(TechnologyData tech) => Stats.RegisterTechnology();
        private void HandleStageCompleted(int index) => Stats.RegisterMonumentStage();

        private void HandleNewDay(int day)
        {
            if (IsOver) return;
            Collapse.EvaluateDay();
            if (IsOver) return;
            Population.AdvanceDay();
            Events.AdvanceDay(day);
        }

        private void HandleCollapse() => End(GameState.Defeat);

        private void End(GameState state)
        {
            if (IsOver) return;
            State = state;
            Clock.SetSpeed(GameSpeed.Paused);
            OnStateChanged?.Invoke(State);
        }

        public void Dispose()
        {
            Clock.OnTick -= HandleTick;
            Clock.OnNewDay -= HandleNewDay;
            Collapse.OnCollapse -= HandleCollapse;
            Research.OnResearched -= HandleResearched;
            Specialists.OnResearchSpeedChanged -= Research.SetBaseSpeedMultiplier;
            Monument.OnStageCompleted -= HandleStageCompleted;
            Monument.OnCompleted -= ReportVictory;
        }
    }
}
