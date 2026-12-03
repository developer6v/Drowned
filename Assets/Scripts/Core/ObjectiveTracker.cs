using System;
using System.Collections.Generic;
using System.Linq;
using Drowned.Resources;

namespace Drowned.Core
{
    /// <summary>
    /// Objetivos curtos, um por vez e em ordem (SCRUM-211): dão sempre uma próxima coisa a fazer nos trechos em que
    /// o jogador só esperava o tempo passar. Ao cumprir o atual, a recompensa entra no estoque e vem o próximo.
    /// Lógica pura, testável: quem mede o mundo é a função passada no construtor (o <see cref="GameManager"/>).
    /// </summary>
    public sealed class ObjectiveTracker
    {
        /// <summary>Um objetivo foi cumprido (a recompensa já entrou no estoque).</summary>
        public event Action<ObjectiveConfig> OnCompleted;
        /// <summary>O objetivo atual mudou (inclusive acabou a lista).</summary>
        public event Action OnChanged;

        public IReadOnlyList<ObjectiveConfig> All { get; }
        public int CompletedCount { get; private set; }
        public ObjectiveConfig Current => CompletedCount < All.Count ? All[CompletedCount] : null;
        public bool AllDone => CompletedCount >= All.Count;

        /// <summary>Quanto o objetivo atual já mede agora (0 se não há objetivo).</summary>
        public float CurrentValue => Current == null ? 0f : _measure(Current);

        private readonly Func<ObjectiveConfig, float> _measure;
        private readonly ResourceManager _resources;

        public ObjectiveTracker(IEnumerable<ObjectiveConfig> objectives, Func<ObjectiveConfig, float> measure, ResourceManager resources)
        {
            All = (objectives ?? Enumerable.Empty<ObjectiveConfig>()).Where(o => o != null).ToList();
            _measure = measure ?? throw new ArgumentNullException(nameof(measure));
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        }

        /// <summary>Confere o objetivo atual; cumpre em cadeia os que já estiverem atendidos. Chamar a cada tick.</summary>
        public void Evaluate()
        {
            bool changed = false;
            while (Current != null && _measure(Current) >= Current.Amount)
            {
                var done = Current;
                CompletedCount++;
                _resources.Add(done.Reward);
                changed = true;
                OnCompleted?.Invoke(done);
            }
            if (changed) OnChanged?.Invoke();
        }

        /// <summary>Restaura de um save: quantos já foram cumpridos. Não paga recompensa de novo.</summary>
        public void Restore(int completedCount)
        {
            CompletedCount = Math.Max(0, Math.Min(completedCount, All.Count));
            OnChanged?.Invoke();
        }
    }
}
