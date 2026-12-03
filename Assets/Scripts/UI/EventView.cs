using Drowned.Core;
using Drowned.Resources;
using UnityEngine;
using UnityEngine.UI;

namespace Drowned.UI
{
    /// <summary>
    /// Painel dos eventos aleatórios (SCRUM-211), no alto da tela: mostra o que aconteceu ou, quando o evento tem
    /// custo, a oferta com "Aceitar" e "Recusar". Avisos somem sozinhos; ofertas ficam até a resposta.
    /// </summary>
    public sealed class EventView : MonoBehaviour
    {
        /// <summary>Segundos reais que um aviso (evento sem escolha) fica na tela.</summary>
        private const float NoticeSeconds = 12f;

        private GameManager _game;
        private ToastView _toast;
        private GameObject _root;
        private Text _title;
        private Text _text;
        private Text _effect;
        private Button _accept;
        private Button _decline;
        private Button _dismiss;
        private float _hideAt = -1f;

        /// <summary>O painel no canvas (para a HUD acertar a ordem de desenho).</summary>
        public Transform Panel => _root != null ? _root.transform : null;

        public void Build(Transform canvas, GameManager game, ToastView toast)
        {
            _game = game;
            _toast = toast;
            var panel = UiKit.ColumnPanel(canvas, "Event", UiTheme.PanelBgSolid, 4f, new RectOffset(16, 16, 10, 10));
            _root = panel.gameObject;
            // Abaixo da faixa de alerta de crise (que termina em 140 a partir do topo)
            UiKit.Anchor(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -148f), new Vector2(560f, 0f));
            _title = UiKit.Label(panel.transform, "", UiTheme.FontNormal, UiTheme.Amber, TextAnchor.MiddleLeft, FontStyle.Bold);
            _text = UiKit.Label(panel.transform, "", UiTheme.FontSmall, UiTheme.Text);
            _effect = UiKit.Label(panel.transform, "", UiTheme.FontSmall, UiTheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            var buttons = UiKit.Horizontal(panel.transform, "Buttons", 8f, new RectOffset(0, 0, 4, 0));
            _accept = UiKit.Button(buttons.transform, "Aceitar", () =>
            {
                if (!_game.Events.AcceptOffer()) _toast?.Show("Recursos insuficientes para aceitar.", UiTheme.Danger);
            }, UiTheme.FontSmall);
            UiKit.Size(_accept, width: 250f, height: 38f);
            _decline = UiKit.Button(buttons.transform, "Recusar", () => _game.Events.DeclineOffer(), UiTheme.FontSmall);
            UiKit.Size(_decline, width: 120f, height: 38f);
            _dismiss = UiKit.Button(buttons.transform, "Entendi", Hide, UiTheme.FontSmall);
            UiKit.Size(_dismiss, width: 120f, height: 38f);

            game.Events.OnOfferChanged += ShowOffer;
            game.Events.OnEventApplied += ShowApplied;
            game.Events.OnModifierEnded += ended => _toast?.Show($"{ended.Title}: o efeito terminou.", UiTheme.TextMuted, 4f);
            game.Resources.OnStockChanged += _ => RefreshAffordable();
            game.OnStateChanged += _ => Hide();
            ShowOffer(game.Events.PendingOffer); // oferta que veio de um save
        }

        /// <summary>O efeito de um evento em uma frase, para o painel e para os avisos.</summary>
        public static string Describe(GameEventConfig config)
        {
            string resource = config.Resource.Label().ToLowerInvariant();
            switch (config.Type)
            {
                case GameEventType.ResourceChange:
                    return $"{UiKit.Signed(config.Amount)} de {resource}";
                case GameEventType.ProductionModifier:
                    return $"Produção de {resource} {UiKit.Signed(config.Amount * 100f, "%")} por {config.DurationDays} dia(s)";
                case GameEventType.Survivors:
                    return $"+{Mathf.RoundToInt(config.Amount)} habitantes (se houver vaga de moradia)";
                default:
                    return "";
            }
        }

        private static bool IsGood(GameEventConfig config) => config.Amount >= 0f;

        private void ShowOffer(GameEventConfig offer)
        {
            if (offer == null)
            {
                // A oferta saiu (aceita ou recusada). Se foi aceita, ShowApplied já avisou por toast.
                if (_accept.gameObject.activeSelf) Hide();
                return;
            }
            Fill(offer);
            _accept.gameObject.SetActive(true);
            _decline.gameObject.SetActive(true);
            _dismiss.gameObject.SetActive(false);
            UiKit.ButtonText(_accept).text = $"Aceitar ({BuildBarView.CostText(offer.Cost)})";
            _hideAt = -1f;
            _root.SetActive(true);
            RefreshAffordable();
            AudioManager.PlayIfAvailable(GameSound.Unlock);
        }

        private void ShowApplied(GameEventConfig config)
        {
            if (config.IsOffer)
            {
                _toast?.Show($"{config.Title}: {Describe(config)}", UiTheme.Positive, 4f);
                return;
            }
            Fill(config);
            _accept.gameObject.SetActive(false);
            _decline.gameObject.SetActive(false);
            _dismiss.gameObject.SetActive(true);
            _hideAt = Time.unscaledTime + NoticeSeconds;
            _root.SetActive(true);
            AudioManager.PlayIfAvailable(IsGood(config) ? GameSound.Unlock : GameSound.Error);
        }

        private void Fill(GameEventConfig config)
        {
            _title.text = config.Title;
            _text.text = config.Text;
            _effect.text = Describe(config);
            _effect.color = IsGood(config) ? UiTheme.Positive : UiTheme.Danger;
        }

        private void RefreshAffordable()
        {
            var offer = _game.Events.PendingOffer;
            if (offer == null || _accept == null) return;
            _accept.interactable = _game.Resources.CanAfford(offer.Cost);
        }

        private void Hide()
        {
            _hideAt = -1f;
            if (_root != null) _root.SetActive(false);
        }

        private void Update()
        {
            if (_hideAt > 0f && Time.unscaledTime >= _hideAt) Hide();
        }
    }
}
