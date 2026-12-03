using Drowned.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Drowned.UI
{
    /// <summary>
    /// Painel do objetivo atual (SCRUM-211), abaixo da população: o que fazer agora, quanto falta e a recompensa.
    /// Ao cumprir, avisa e mostra o próximo.
    /// </summary>
    public sealed class ObjectiveView : MonoBehaviour
    {
        private GameManager _game;
        private Text _header;
        private Text _text;
        private Image _fill;
        private Text _progress;

        /// <summary>O painel inteiro (alvo do tutorial, SCRUM-213).</summary>
        public RectTransform Panel { get; private set; }

        public void Build(Transform canvas, GameManager game, ToastView toast)
        {
            _game = game;
            var panel = UiKit.ColumnPanel(canvas, "Objective", UiTheme.PanelBg, 3f, new RectOffset(16, 16, 8, 8));
            Panel = panel.rectTransform;
            // Logo abaixo do painel de população (que vai de 64 a 150 a partir do topo)
            UiKit.Anchor(panel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -156f), new Vector2(360f, 0f));
            _header = UiKit.Label(panel.transform, "", UiTheme.FontSmall, UiTheme.TextMuted);
            _text = UiKit.Label(panel.transform, "", UiTheme.FontNormal, UiTheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            _fill = UiKit.ProgressBar(panel.transform, 8f, UiTheme.Positive);
            _progress = UiKit.Label(panel.transform, "", UiTheme.FontSmall, UiTheme.Amber);
            HelpHint.CreateAtCorner(panel.transform,
                "Objetivos são sugestões do que fazer a seguir. Cumprir um dá uma recompensa em recursos e mostra o próximo.\n\n" +
                "Não são obrigatórios: a partida só termina com o Monumento restaurado ou com o colapso.");

            if (game.Objectives.All.Count == 0)
            {
                panel.gameObject.SetActive(false);
                return;
            }
            game.Objectives.OnChanged += Refresh;
            game.Objectives.OnCompleted += done =>
                toast?.Show($"Objetivo cumprido: {done.Text}  (+{BuildBarView.CostText(done.Reward)})", UiTheme.Positive, 5f);
            game.Clock.OnTick += _ => RefreshProgress();
            Refresh();
        }

        private void Refresh()
        {
            var objectives = _game.Objectives;
            var current = objectives.Current;
            if (current == null)
            {
                _header.text = "Objetivos";
                _text.text = "Todos os objetivos cumpridos!";
                _fill.transform.parent.gameObject.SetActive(false);
                _progress.gameObject.SetActive(false);
                return;
            }
            _header.text = $"Objetivo {objectives.CompletedCount + 1} de {objectives.All.Count}";
            _text.text = current.Text;
            RefreshProgress();
        }

        private void RefreshProgress()
        {
            var current = _game.Objectives.Current;
            if (current == null) return;
            float value = _game.Objectives.CurrentValue;
            _fill.fillAmount = current.Amount <= 0f ? 1f : Mathf.Clamp01(value / current.Amount);
            _progress.text = $"{Mathf.FloorToInt(Mathf.Max(0f, value))} / {Mathf.CeilToInt(current.Amount)}   Recompensa: {BuildBarView.CostText(current.Reward)}";
        }
    }
}
