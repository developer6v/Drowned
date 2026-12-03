using System;
using System.Collections.Generic;
using System.Linq;
using Drowned.Population;
using Drowned.Resources;

namespace Drowned.Core
{
    /// <summary>
    /// Sorteia eventos a cada poucos dias (SCRUM-211): um ganho ou uma perda, uma mudança temporária de produção,
    /// sobreviventes pedindo abrigo, uma troca. Evento com custo vira oferta pendente até o jogador aceitar ou
    /// recusar. Lógica pura, testável: o sorteio usa o <see cref="Random"/> recebido (semente fixa nos testes).
    /// Chamar <see cref="AdvanceDay"/> a cada virada de dia.
    /// </summary>
    public sealed class EventDirector
    {
        /// <summary>Um evento aconteceu e o efeito já foi aplicado (inclusive oferta aceita).</summary>
        public event Action<GameEventConfig> OnEventApplied;
        /// <summary>A oferta pendente mudou (null = nenhuma).</summary>
        public event Action<GameEventConfig> OnOfferChanged;
        /// <summary>Um modificador temporário de produção terminou.</summary>
        public event Action<GameEventConfig> OnModifierEnded;

        public IReadOnlyList<GameEventConfig> All { get; }
        public GameEventConfig PendingOffer { get; private set; }
        /// <summary>Dia em que o próximo evento acontece.</summary>
        public int NextEventDay { get; private set; }
        public int MinDays { get; }
        public int MaxDays { get; }

        /// <summary>Modificadores de produção em vigor, com os dias que ainda duram.</summary>
        public IReadOnlyList<(GameEventConfig config, int daysLeft)> ActiveModifiers => _modifiers;

        private readonly List<(GameEventConfig config, int daysLeft)> _modifiers = new List<(GameEventConfig, int)>();
        private readonly ResourceManager _resources;
        private readonly PopulationManager _population;
        private readonly Random _rng;

        /// <param name="firstDay">Dia do primeiro evento.</param>
        /// <param name="minDays">Menor intervalo entre eventos, em dias.</param>
        /// <param name="maxDays">Maior intervalo entre eventos, em dias.</param>
        public EventDirector(IEnumerable<GameEventConfig> events, int firstDay, int minDays, int maxDays,
            ResourceManager resources, PopulationManager population, Random rng)
        {
            All = (events ?? Enumerable.Empty<GameEventConfig>()).Where(e => e != null && e.Weight > 0).ToList();
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
            _population = population ?? throw new ArgumentNullException(nameof(population));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            MinDays = Math.Max(1, minDays);
            MaxDays = Math.Max(MinDays, maxDays);
            NextEventDay = Math.Max(1, firstDay);
        }

        /// <summary>Virou o dia: envelhece os modificadores e, se chegou a hora, sorteia um evento.</summary>
        public void AdvanceDay(int day)
        {
            for (int i = _modifiers.Count - 1; i >= 0; i--)
            {
                var (config, daysLeft) = _modifiers[i];
                daysLeft--;
                if (daysLeft > 0)
                {
                    _modifiers[i] = (config, daysLeft);
                    continue;
                }
                _modifiers.RemoveAt(i);
                AddToMultiplier(config.Resource, -config.Amount);
                OnModifierEnded?.Invoke(config);
            }

            if (All.Count == 0 || day < NextEventDay) return;
            NextEventDay = day + _rng.Next(MinDays, MaxDays + 1);
            Trigger(Pick());
        }

        /// <summary>Dispara um evento agora: aplica na hora ou, se tiver custo, deixa como oferta.</summary>
        public void Trigger(GameEventConfig config)
        {
            if (config == null) return;
            if (config.IsOffer)
            {
                PendingOffer = config; // uma oferta nova substitui a que ficou sem resposta
                OnOfferChanged?.Invoke(PendingOffer);
                return;
            }
            Apply(config);
        }

        /// <summary>Aceita a oferta pendente: paga o custo e recebe o efeito. Falso se não há oferta ou falta recurso.</summary>
        public bool AcceptOffer()
        {
            if (PendingOffer == null) return false;
            if (!_resources.TrySpend(PendingOffer.Cost, out _)) return false;
            var offer = PendingOffer;
            PendingOffer = null;
            OnOfferChanged?.Invoke(null);
            Apply(offer);
            return true;
        }

        public void DeclineOffer()
        {
            if (PendingOffer == null) return;
            PendingOffer = null;
            OnOfferChanged?.Invoke(null);
        }

        private GameEventConfig Pick()
        {
            int total = All.Sum(e => e.Weight);
            int roll = _rng.Next(total);
            foreach (var e in All)
            {
                if (roll < e.Weight) return e;
                roll -= e.Weight;
            }
            return All[All.Count - 1];
        }

        private void Apply(GameEventConfig config)
        {
            switch (config.Type)
            {
                case GameEventType.ResourceChange:
                    _resources.Add(ResourceBundle.Zero.With(config.Resource, config.Amount)); // o estoque nunca fica negativo
                    break;
                case GameEventType.ProductionModifier:
                    AddToMultiplier(config.Resource, config.Amount);
                    _modifiers.Add((config, Math.Max(1, config.DurationDays)));
                    break;
                case GameEventType.Survivors:
                    int arriving = Math.Min((int)Math.Round(config.Amount), _population.FreeHousing);
                    if (arriving > 0) _population.SetPopulation(_population.Population + arriving);
                    break;
            }
            OnEventApplied?.Invoke(config);
        }

        // Soma no multiplicador, como os especialistas e as tecnologias fazem: as somas não dependem da ordem
        private void AddToMultiplier(ResourceType type, float delta)
        {
            var m = _resources.ProductionMultiplier;
            _resources.SetProductionMultiplier(m.With(type, m[type] + delta));
        }

        /// <summary>Restaura de um save, reaplicando os modificadores que estavam em vigor.</summary>
        public void Restore(int nextEventDay, string pendingOfferId, IEnumerable<(string id, int daysLeft)> modifiers)
        {
            NextEventDay = Math.Max(1, nextEventDay);
            PendingOffer = string.IsNullOrEmpty(pendingOfferId) ? null : All.FirstOrDefault(e => e.Id == pendingOfferId && e.IsOffer);
            _modifiers.Clear();
            if (modifiers != null)
                foreach (var (id, daysLeft) in modifiers)
                {
                    var config = All.FirstOrDefault(e => e.Id == id && e.Type == GameEventType.ProductionModifier);
                    if (config == null || daysLeft <= 0) continue;
                    AddToMultiplier(config.Resource, config.Amount);
                    _modifiers.Add((config, daysLeft));
                }
            OnOfferChanged?.Invoke(PendingOffer);
        }
    }
}
