using System;
using System.Collections.Generic;
using System.Linq;
using Drowned.Population;
using Drowned.Resources;
using Drowned.World;

namespace Drowned.Research
{
    /// <summary>
    /// Pontos de pesquisa por tick e compra de tecnologias (SCRUM-147), e o que elas liberam (SCRUM-148).
    /// Lógica pura, testável.
    ///
    /// Laboratórios registram <c>ResearchPerDay</c> como fonte (este sistema assina os eventos do
    /// <see cref="StructureManager"/> para isso). A cada tick os pontos vão para a tecnologia em progresso;
    /// sem tecnologia escolhida, ficam guardados em <see cref="StoredPoints"/>.
    ///
    /// Cada tecnologia guarda os pontos já investidos nela (SCRUM-207): trocar de pesquisa ou pausar não perde
    /// nem move o progresso, e voltar continua de onde parou. Só uma avança por vez.
    /// </summary>
    public sealed class ResearchManager : IUnlockRules
    {
        public event Action<TechnologyData> OnResearched;
        public event Action<TechnologyData> OnCurrentChanged;
        /// <summary>Progresso da tecnologia atual mudou (0 a 1).</summary>
        public event Action<float> OnProgressChanged;
        public event Action OnRatesChanged;
        /// <summary><see cref="StoredPoints"/> mudou (pontos guardados sem tecnologia escolhida).</summary>
        public event Action OnStoredPointsChanged;

        public IReadOnlyList<TechnologyData> All { get; }
        public IReadOnlyList<TechnologyData> Researched => _researched;
        public TechnologyData Current { get; private set; }

        /// <summary>Pontos já investidos na tecnologia atual.</summary>
        public float CurrentPoints => PointsIn(Current);

        /// <summary>Pontos já investidos em uma tecnologia ainda não concluída (0 se nunca foi escolhida).</summary>
        public float PointsIn(TechnologyData tech) =>
            tech != null && _invested.TryGetValue(tech.Id, out float points) ? points : 0f;

        /// <summary>Progresso de uma tecnologia, de 0 a 1 (1 se já pesquisada), esteja ela em andamento ou não.</summary>
        public float ProgressOf(TechnologyData tech)
        {
            if (tech == null) return 0f;
            if (IsResearched(tech)) return 1f;
            return tech.Cost <= 0f ? 0f : Math.Min(1f, PointsIn(tech) / tech.Cost);
        }

        /// <summary>Dias que faltam para concluir a tecnologia atual no ritmo de agora. Negativo se não há como estimar.</summary>
        public float DaysToFinishCurrent =>
            Current == null || EffectivePointsPerDay <= 0f ? -1f : Math.Max(0f, Current.Cost - CurrentPoints) / EffectivePointsPerDay;

        /// <summary>Pontos investidos por tecnologia não concluída. Para o save.</summary>
        public IReadOnlyDictionary<string, float> InvestedPoints => _invested;

        /// <summary>Pontos acumulados sem tecnologia em progresso. Entram na próxima escolhida.</summary>
        public float StoredPoints { get; private set; }

        public float Progress => Current == null ? 0f : ProgressOf(Current);

        public int TicksPerDay { get; }

        /// <summary>Soma de ResearchPerDay dos laboratórios, sem bônus.</summary>
        public float PointsPerDay { get; private set; }

        /// <summary>Multiplicador vindo de fora (Cientista, SCRUM-145). Default 1.</summary>
        public float BaseSpeedMultiplier { get; private set; } = 1f;

        /// <summary>Fração somada pelas tecnologias com ResearchBonus.</summary>
        public float TechnologyBonus { get; private set; }

        public float SpeedMultiplier => BaseSpeedMultiplier + TechnologyBonus;
        public float EffectivePointsPerDay => PointsPerDay * SpeedMultiplier;

        private readonly List<TechnologyData> _researched = new List<TechnologyData>();
        private readonly HashSet<string> _researchedIds = new HashSet<string>();
        private readonly Dictionary<string, float> _invested = new Dictionary<string, float>();
        private readonly HashSet<string> _unlockedStructures = new HashSet<string>();
        private readonly Dictionary<string, int> _unlockedLevels = new Dictionary<string, int>();
        private readonly Dictionary<string, float> _sources = new Dictionary<string, float>();
        private readonly ResourceManager _resources;
        private readonly PopulationManager _population;
        private readonly StructureManager _structures;

        public ResearchManager(IEnumerable<TechnologyData> technologies, int ticksPerDay, ResourceManager resources, PopulationManager population, StructureManager structures)
        {
            if (technologies == null) throw new ArgumentNullException(nameof(technologies));
            if (ticksPerDay <= 0) throw new ArgumentOutOfRangeException(nameof(ticksPerDay));
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
            _population = population ?? throw new ArgumentNullException(nameof(population));
            _structures = structures ?? throw new ArgumentNullException(nameof(structures));
            TicksPerDay = ticksPerDay;
            All = technologies.Where(t => t != null).ToList();

            _structures.OnStructureBuilt += HandleStructureChanged;
            _structures.OnStructureChanged += HandleStructureChanged;
            _structures.OnStructureRemoved += HandleStructureRemoved;
        }

        // ------------------------------------------------------------------ fontes

        public void SetSource(string id, float pointsPerDay)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Id da fonte não pode ser vazio.", nameof(id));
            _sources[id] = Math.Max(0f, pointsPerDay);
            RecomputeRates();
        }

        public bool RemoveSource(string id)
        {
            if (!_sources.Remove(id)) return false;
            RecomputeRates();
            return true;
        }

        public void SetBaseSpeedMultiplier(float multiplier)
        {
            BaseSpeedMultiplier = Math.Max(0f, multiplier);
            OnRatesChanged?.Invoke();
        }

        private void HandleStructureChanged(StructureInstance instance)
        {
            float perDay = instance.CurrentLevel.ResearchPerDay;
            if (perDay > 0f) SetSource(instance.ResourceSourceId, perDay);
            else RemoveSource(instance.ResourceSourceId);
        }

        private void HandleStructureRemoved(StructureInstance instance) => RemoveSource(instance.ResourceSourceId);

        private void RecomputeRates()
        {
            float sum = 0f;
            foreach (var v in _sources.Values) sum += v;
            PointsPerDay = sum;
            OnRatesChanged?.Invoke();
        }

        // ------------------------------------------------------------------ pesquisa

        public bool IsResearched(string id) => _researchedIds.Contains(id);
        public bool IsResearched(TechnologyData tech) => tech != null && _researchedIds.Contains(tech.Id);

        /// <summary>Verdadeiro se pode ser escolhida agora: não pesquisada, não é a atual e pré-requisitos prontos.</summary>
        public bool CanResearch(TechnologyData tech)
        {
            if (tech == null || IsResearched(tech) || tech == Current) return false;
            foreach (var p in tech.Prerequisites)
                if (p != null && !IsResearched(p)) return false;
            return true;
        }

        /// <summary>Tecnologias que podem ser escolhidas agora, na ordem da lista.</summary>
        public IEnumerable<TechnologyData> Available => All.Where(CanResearch);

        /// <summary>
        /// Escolhe a tecnologia em progresso; continua de onde ela parou, se já tinha pontos. A que estava em
        /// andamento fica pausada com o progresso dela. Pontos guardados entram na hora. Falso se não pode.
        /// </summary>
        public bool StartResearch(TechnologyData tech)
        {
            if (!CanResearch(tech)) return false;

            Current = tech;
            OnCurrentChanged?.Invoke(Current);
            if (StoredPoints > 0f)
            {
                float stored = StoredPoints;
                StoredPoints = 0f;
                AddPoints(stored);
            }
            else OnProgressChanged?.Invoke(Progress);
            return true;
        }

        /// <summary>Pausa a tecnologia atual; os pontos investidos ficam nela para quando for retomada.</summary>
        public void Cancel()
        {
            if (Current == null) return;
            Current = null;
            OnCurrentChanged?.Invoke(null);
            OnProgressChanged?.Invoke(0f);
        }

        /// <summary>Aplica um tick. Ligar em <c>GameClock.OnTick</c>.</summary>
        public void Tick() => AddPoints(EffectivePointsPerDay / TicksPerDay);

        private void AddPoints(float points)
        {
            if (points <= 0f) return;
            if (Current == null)
            {
                StoredPoints += points;
                OnStoredPointsChanged?.Invoke();
                return;
            }

            float invested = CurrentPoints + points;
            if (invested < Current.Cost)
            {
                _invested[Current.Id] = invested;
                OnProgressChanged?.Invoke(Progress);
                return;
            }

            float excess = invested - Current.Cost;
            var done = Current;
            Current = null;
            _invested.Remove(done.Id);
            StoredPoints += excess;
            Complete(done, raiseEvents: true);
            OnCurrentChanged?.Invoke(null);
            OnProgressChanged?.Invoke(0f);
        }

        private void Complete(TechnologyData tech, bool raiseEvents)
        {
            _researched.Add(tech);
            _researchedIds.Add(tech.Id);
            foreach (var e in tech.Effects) Apply(e);
            if (raiseEvents) OnResearched?.Invoke(tech);
        }

        private void Apply(TechnologyEffect e)
        {
            switch (e.Type)
            {
                case TechnologyEffectType.UnlockStructure:
                    if (!string.IsNullOrEmpty(e.StructureId)) _unlockedStructures.Add(e.StructureId);
                    break;
                case TechnologyEffectType.UnlockLevel:
                    if (string.IsNullOrEmpty(e.StructureId)) break;
                    _unlockedLevels.TryGetValue(e.StructureId, out int current);
                    _unlockedLevels[e.StructureId] = Math.Max(current, e.Level);
                    break;
                case TechnologyEffectType.ProductionBonus:
                    var m = _resources.ProductionMultiplier;
                    _resources.SetProductionMultiplier(m.With(e.Resource, m[e.Resource] + e.Value));
                    break;
                case TechnologyEffectType.ResearchBonus:
                    TechnologyBonus += e.Value;
                    OnRatesChanged?.Invoke();
                    break;
                case TechnologyEffectType.HousingBonus:
                    _population.SetHousingMultiplier(_population.HousingMultiplier + e.Value);
                    break;
            }
        }

        // ------------------------------------------------------------------ IUnlockRules

        public bool IsStructureUnlocked(StructureData data) =>
            data != null && (!data.RequiresTechnology || _unlockedStructures.Contains(data.Id));

        public bool IsLevelUnlocked(StructureData data, int level)
        {
            if (data == null) return false;
            _unlockedLevels.TryGetValue(data.Id, out int unlocked);
            return level <= Math.Max(data.BaseMaxLevel, unlocked);
        }

        // ------------------------------------------------------------------ save

        /// <summary>Restaura de um save, aplicando efeitos sem disparar eventos de conclusão.</summary>
        /// <param name="invested">Pontos por tecnologia não concluída. Null em saves antigos, que só guardavam a atual.</param>
        public void Restore(IEnumerable<string> researchedIds, string currentId, float currentPoints, float storedPoints,
            IEnumerable<KeyValuePair<string, float>> invested = null)
        {
            if (researchedIds == null) throw new ArgumentNullException(nameof(researchedIds));
            _invested.Clear();
            foreach (var id in researchedIds)
            {
                var tech = All.FirstOrDefault(t => t.Id == id);
                if (tech != null && !IsResearched(tech)) Complete(tech, raiseEvents: false);
            }
            if (invested != null)
                foreach (var pair in invested)
                    if (pair.Value > 0f && All.Any(t => t.Id == pair.Key) && !IsResearched(pair.Key)) _invested[pair.Key] = pair.Value;
            Current = string.IsNullOrEmpty(currentId) ? null : All.FirstOrDefault(t => t.Id == currentId && !IsResearched(t));
            if (Current != null && currentPoints > 0f) _invested[Current.Id] = currentPoints;
            StoredPoints = Math.Max(0f, storedPoints);
            OnCurrentChanged?.Invoke(Current);
            OnProgressChanged?.Invoke(Progress);
        }
    }
}
