using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Drowned.UI
{
    /// <summary>
    /// Ícone "?" de ajuda (SCRUM-204): passar o mouse mostra um balão com uma explicação curta do que é aquela
    /// parte da tela e o que fazer. Um único balão é compartilhado por todos os ícones do mesmo canvas; ele abre
    /// para baixo ou para cima conforme o espaço, nunca sai da tela e não bloqueia cliques.
    /// Use <see cref="Create"/> dentro de um layout ou <see cref="CreateAtCorner"/> no canto de um painel.
    /// </summary>
    public sealed class HelpHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        // Medidas em pixels da resolução de referência
        public const float IconSize = 26f;
        private const float BubbleWidth = 380f;
        private const float Gap = 8f;
        private const float ScreenMargin = 8f;

        private static RectTransform _bubble;
        private static Text _bubbleText;
        private static HelpHint _owner;

        private Image _background;

        /// <summary>Texto do balão. Pode ser trocado depois de criado.</summary>
        public string Message { get; set; }

        /// <summary>Ícone para pôr dentro de um layout horizontal ou vertical (ocupa <see cref="IconSize"/>).</summary>
        public static HelpHint Create(Transform parent, string text)
        {
            var go = new GameObject("Help", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = UiKit.RoundedSprite;
            img.type = Image.Type.Sliced;
            img.color = UiTheme.Button;
            var le = go.GetComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = IconSize;
            le.minHeight = le.preferredHeight = IconSize;
            le.flexibleWidth = 0f;
            le.flexibleHeight = 0f;

            var mark = UiKit.Label(go.transform, "?", UiTheme.FontSmall, UiTheme.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(mark.rectTransform);

            var hint = go.AddComponent<HelpHint>();
            hint._background = img;
            hint.Message = text;
            return hint;
        }

        /// <summary>Ícone fixo no canto superior direito de um painel, fora do layout dele.</summary>
        public static HelpHint CreateAtCorner(Transform panel, string text, float inset = 8f)
        {
            var hint = Create(panel, text);
            hint.GetComponent<LayoutElement>().ignoreLayout = true;
            UiKit.Anchor((RectTransform)hint.transform, Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-inset, -inset), new Vector2(IconSize, IconSize));
            return hint;
        }

        public void OnPointerEnter(PointerEventData eventData) => Show();
        public void OnPointerExit(PointerEventData eventData) => Hide();

        /// <summary>Mostra o balão deste ícone (também usado pelos prints de revisão).</summary>
        public void Show()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null || string.IsNullOrEmpty(Message)) return;
            canvas = canvas.rootCanvas;
            EnsureBubble(canvas.transform);
            _owner = this;
            if (_background != null) _background.color = UiTheme.ButtonHover;

            _bubbleText.text = Message;
            _bubble.gameObject.SetActive(true);
            _bubble.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_bubble);

            // Cantos do ícone em coordenadas do canvas (origem no centro)
            var canvasRect = (RectTransform)canvas.transform;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4];
            ((RectTransform)transform).GetWorldCorners(corners);
            Vector2 bottomLeft = ToCanvas(canvasRect, cam, corners[0]);
            Vector2 topRight = ToCanvas(canvasRect, cam, corners[2]);

            Vector2 half = canvasRect.rect.size * 0.5f;
            float height = _bubble.rect.height;
            float limitX = Mathf.Max(0f, half.x - BubbleWidth * 0.5f - ScreenMargin);
            float x = Mathf.Clamp((bottomLeft.x + topRight.x) * 0.5f, -limitX, limitX);
            bool below = bottomLeft.y - Gap - height >= -half.y + ScreenMargin;
            _bubble.pivot = new Vector2(0.5f, below ? 1f : 0f);
            _bubble.anchoredPosition = new Vector2(x, below ? bottomLeft.y - Gap : topRight.y + Gap);
        }

        public void Hide()
        {
            if (_background != null) _background.color = UiTheme.Button;
            if (_owner != this) return;
            _owner = null;
            if (_bubble != null) _bubble.gameObject.SetActive(false);
        }

        private void OnDisable() => Hide();

        private static Vector2 ToCanvas(RectTransform canvasRect, Camera cam, Vector3 world)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, cam, out var local);
            return local;
        }

        private static void EnsureBubble(Transform canvas)
        {
            if (_bubble != null)
            {
                if (_bubble.parent != canvas) _bubble.SetParent(canvas, false);
                return;
            }
            var panel = UiKit.ColumnPanel(canvas, "HelpBubble", UiTheme.PanelBgSolid, 4f, new RectOffset(14, 14, 10, 10));
            panel.raycastTarget = false;
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            _bubble = panel.rectTransform;
            _bubble.anchorMin = _bubble.anchorMax = new Vector2(0.5f, 0.5f);
            _bubble.sizeDelta = new Vector2(BubbleWidth, 0f);
            _bubbleText = UiKit.Label(panel.transform, "", UiTheme.FontSmall, UiTheme.Text, TextAnchor.UpperLeft);
            panel.gameObject.SetActive(false);
        }
    }
}
