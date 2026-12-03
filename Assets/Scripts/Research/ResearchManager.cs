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
    /// nem move o progresso, e voltar continua de onde parou. Cada Laboratório abre uma vaga (SCRUM-209): as
    /// pesquisas em andamento dividem os pontos igualmente.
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
        /// <summary>A pesquisa em andamento há mais tempo (a única, quando há uma vaga só). Null se nenhuma.</summary>
        public TechnologyData Current => _active.Count > 0 ? _active[0] : null;

        /// <summary>Pesquisas em andamento, da mais antiga para a mais recente (SCRUM-209).</summary>
        public IReadOnlyList<TechnologyData> Active => _active;

        /// <summary>
        /// Quantas pesquisas podem andar ao mesmo tempo: uma por Laboratório (fonte de pontos), no mínimo 1 para os
        /// pontos guardados poderem ser usados sem laboratório.
        /// </summary>
        public int Slots => Math.Max(1, _sources.Count);

        public bool IsActive(TechnologyData tech) => tech != null && _active.Contains(tech);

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
        public float DaysToFinishCurrent => DaysToFinish(Current);

        /// <summary>
        /// Dias que faltam para uma pesquisa em andamento, no ritmo de agora e com a divisão de agora.
        /// Negativo se ela não está em andamento ou não há pontos entrando.
        /// </summary>
        public float DaysToFinish(TechnologyData tech)
        {
            if (!IsActive(tech) || EffectivePointsPerDay <= 0f) return -1f;
            return Math.Max(0f, tech.Cost - PointsIn(tech)) / (EffectivePointsPerDay / _active.Count);
        }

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
        private readonly List<TechnologyData> _active = new List<TechnologyData>();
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
            TrimToSlots();
            OnRatesChanged?.Invoke();
        }

        // ------------------------------------------------------------------ pesquisa

        public bool IsResearched(string id) => _researchedIds.Contains(id);
        public bool IsResearched(TechnologyData tech) => tech != null && _researchedIds.Contains(tech.Id);

        /// <summary>Verdadeiro se pode ser escolhida agora: não pesquisada, não está em andamento e pré-requisitos prontos.</summary>
        public bool CanResearch(TechnologyData tech)
        {
            if (tech == null || IsResearched(tech) || IsActive(tech)) return false;
            foreach (var p in tech.Prerequisites)
                if (p != null && !IsResearched(p)) return false;
            return true;
        }

        /// <summary>Tecnologias que podem ser escolhidas agora, na ordem da lista.</summary>
        public IEnumerable<TechnologyData> Available => All.Where(CanResearch);

        /// <summary>
        /// Põe a tecnologia em andamento; continua de onde ela parou, se já tinha pontos. Com as vagas cheias, a que
        /// está em andamento há mais tempo é pausada com o progresso dela (com uma vaga só, é uma troca).
        /// Pontos guardados entram na hora. Falso se não pode.
        /// </summary>
        public bool StartResearch(TechnologyData tech)
        {
            if (!CanResearch(tech)) return false;

            while (_active.Count >= Slots) _active.RemoveAt(0);
            _active.Add(tech);
            OnCurrentChanged?.Invoke(Current);
            Distribute(0f);
            OnProgressChanged?.Invoke(Progress);
            return true;
        }

        /// <summary>Pausa uma tecnologia em andamento; os pontos investidos ficam nela para quando for retomada.</summary>
        public bool Pause(TechnologyData tech)
        {
            if (tech == null || !_active.Remove(tech)) return false;
            OnCurrentChanged?.Invoke(Current);
            OnProgressChanged?.Invoke(Progress);
            return true;
        }

        /// <summary>Pausa a tecnologia em andamento há mais tempo (a única, quando há uma vaga só).</summary>
        public void Cancel() => Pause(Current);

        /// <summary>Aplica um tick. Ligar em <c>GameClock.OnTick</c>.</summary>
        public void Tick() => AddPoints(EffectivePointsPerDay / TicksPerDay);

        private void AddPoints(float points)
        {
            if (points <= 0f) return;
            Distribute(points);
        }

        /// <summary>
        /// Divide os pontos novos e os guardados igualmente entre as pesquisas em andamento. O que sobra de uma que
        /// concluiu volta para a divisão; sem nenhuma em andamento, fica guardado.
        /// </summary>
        private void Distribute(float points)
        {
            if (_active.Count == 0)
            {
                if (points <= 0f) return;
                StoredPoints += points;
                OnStoredPointsChanged?.Invoke();
                return;
            }

            float pool = points + StoredPoints;
            bool hadStored = StoredPoints > 0f;
            StoredPoints = 0f;
            if (pool <= 0f) return;

            var completed = new List<TechnologyData>();
            while (pool > 0f && _active.Count > 0)
            {
                float share = pool / _active.Count;
                pool = 0f;
                foreach (var tech in _active.ToArray())
                {
                    float invested = PointsIn(tech) + share;
                    if (invested < tech.Cost)
                    {
                        _invested[tech.Id] = invested;
                        continue;
                    }
                    pool += invested - tech.Cost;
                    _invested.Remove(tech.Id);
                    _active.Remove(tech);
                    completed.Add(tech);
                }
            }
            StoredPoints = pool;
            if (hadStored || pool > 0f) OnStoredPointsChanged?.Invoke();

            foreach (var tech in completed) Complete(tech, raiseEvents: true);
            if (completed.Count > 0) OnCurrentChanged?.Invoke(Current);
            OnProgressChanged?.Invoke(Progress);
        }

        /// <summary>Fecha vagas quando um Laboratório some: as pesquisas mais recentes são pausadas, com o progresso guardado.</summary>
        private void TrimToSlots()
        {
            if (_active.Count <= Slots) return;
            while (_active.Count > Slots) _active.RemoveAt(_active.Count - 1);
            OnCurrentChanged?.Invoke(Current);
            OnProgressChanged?.Invoke(Progress);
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

        /// <summary>
        /// Recoloca as pesquisas em andamento, em ordem, até o limite de vagas. O save chama depois de recolocar as
        /// estruturas: as vagas vêm dos Laboratórios, que ainda não existem quando <see cref="Restore"/> roda.
        /// </summary>
        public void RestoreActive(IEnumerable<string> activeIds)
        {
            if (activeIds == null) return;
            var wanted = new List<TechnologyData>();
            foreach (var id in activeIds)
            {
                var tech = All.FirstOrDefault(t => t.Id == id && !IsResearched(t));
                if (tech != null && !wanted.Contains(tech) && wanted.Count < Slots) wanted.Add(tech);
            }
            if (wanted.Count == 0) return;
            _active.Clear();
            _active.AddRange(wanted);
            OnCurrentChanged?.Invoke(Current);
            OnProgressChanged?.Invoke(Progress);
        }

        /// <summary>Restaura de um save, aplicando efeitos sem disparar eventos de conclusão.</summary>
        /// <param name="invested">Pontos por tecnologia não concluída. Null em saves antigos, que só guardavam a atual.</param>
        /// <param name="activeIds">Pesquisas em andamento, em ordem. Null em saves antigos: vale só <paramref name="currentId"/>.</param>
        public void Restore(IEnumerable<string> researchedIds, string currentId, float currentPoints, float storedPoints,
            IEnumerable<KeyValuePair<string, float>> invested = null, IEnumerable<string> activeIds = null)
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
            _active.Clear();
            var ids = activeIds != null ? activeIds.ToList() : new List<string>();
            if (ids.Count == 0 && !string.IsNullOrEmpty(currentId)) ids.Add(currentId);
            foreach (var id in ids)
            {
                var tech = All.FirstOrDefault(t => t.Id == id && !IsResearched(t));
                if (tech != null && !_active.Contains(tech) && _active.Count < Slots) _active.Add(tech);
            }
            if (Current != null && Current.Id == currentId && currentPoints > 0f) _invested[Current.Id] = currentPoints;
            StoredPoints = Math.Max(0f, storedPoints);
            OnCurrentChanged?.Invoke(Current);
            OnProgressChanged?.Invoke(Progress);
        }
    }
}
