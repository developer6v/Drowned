using UnityEngine;
using UnityEngine.Events;

namespace Drowned.Core
{
    /// <summary>
    /// Ponte entre a cena e o <see cref="GameClock"/> (SCRUM-124 / SCRUM-125).
    /// Coloque um único objeto "GameClock" na cena com este componente.
    ///
    /// Outros sistemas pegam a referência por <see cref="Instance"/> e assinam
    /// <c>Clock.OnTick</c> / <c>Clock.OnNewDay</c>. Os UnityEvents abaixo existem para ligar
    /// a HUD pelo inspetor sem escrever código.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameClockBehaviour : MonoBehaviour
    {
        public static GameClockBehaviour Instance { get; private set; }

        [Header("Escala de tempo (SCRUM-119) — valor final vem da planilha")]
        [Tooltip("Segundos reais por dia simulado na velocidade 1x.")]
        [SerializeField, Min(1f)] private float _secondsPerDay = 60f;

        [Tooltip("Ticks de simulação por dia. Recursos e população atualizam a cada tick.")]
        [SerializeField, Min(1)] private int _ticksPerDay = 24;

        [SerializeField] private GameSpeed _initialSpeed = GameSpeed.Normal;

        [Header("Eventos para a HUD")]
        public UnityEvent<int> onNewDay;
        public UnityEvent<GameSpeed> onSpeedChanged;

        public GameClock Clock { get; private set; }

        /// <summary>
        /// Teto de tempo real por quadro (SCRUM-203). Sem isso, um travamento ou arrastar a janela por 30 s virava
        /// meio dia simulado de uma vez (ou dias inteiros em 3x). É limite técnico, não número de balanceamento.
        /// </summary>
        public const float MaxFrameSeconds = 0.25f;

        /// <summary>
        /// Define a escala de tempo por código antes do <c>Awake</c> (objeto ainda inativo), para quem monta
        /// a cena por script com os valores do <c>GameRules</c> da planilha (SCRUM-118). Depois do Awake não tem efeito.
        /// </summary>
        public void Configure(float secondsPerDay, int ticksPerDay)
        {
            if (Clock != null)
            {
                Debug.LogWarning("GameClockBehaviour.Configure chamado depois do Awake; ignorado.", this);
                return;
            }
            _secondsPerDay = Mathf.Max(1f, secondsPerDay);
            _ticksPerDay = Mathf.Max(1, ticksPerDay);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("Já existe um GameClockBehaviour na cena. Destruindo o duplicado.", this);
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Clock = new GameClock(_secondsPerDay, _ticksPerDay);
            Clock.OnNewDay += day => onNewDay?.Invoke(day);
            Clock.OnSpeedChanged += speed => onSpeedChanged?.Invoke(speed);
            Clock.SetSpeed(_initialSpeed);
        }

        private void Update()
        {
            // unscaledDeltaTime: a velocidade é tratada pelo GameClock, não pelo Time.timeScale,
            // para que animações de UI e menus continuem normais quando o jogo está pausado.
            Clock.Advance(Mathf.Min(Time.unscaledDeltaTime, MaxFrameSeconds));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // Atalhos para botões da HUD (OnClick no inspetor)
        public void SetPaused() => Clock.SetSpeed(GameSpeed.Paused);
        public void SetNormal() => Clock.SetSpeed(GameSpeed.Normal);
        public void SetFast() => Clock.SetSpeed(GameSpeed.Fast);
        public void SetFastest() => Clock.SetSpeed(GameSpeed.Fastest);
        public void TogglePause() => Clock.TogglePause();
    }
}
