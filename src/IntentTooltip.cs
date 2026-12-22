using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PeglinEnemyIntents
{
    /// <summary>A parchment box with a dark pixel border and a hard drop shadow: a title line and a few lines of text.</summary>
    internal sealed class IntentTooltip
    {
        private const float Border = 3f;
        private const float Padding = 10f;
        private const float MaxTextWidth = 300f;
        private const float Gap = 14f;

        private readonly RectTransform _root;
        private readonly RectTransform _shadow;
        private readonly RectTransform _frame;
        private readonly RectTransform _paper;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _body;
        private string _lastTitle;
        private string _lastBody;

        public IntentTooltip(Transform parent, TMP_FontAsset font)
        {
            _root = UiKit.NewRect("IntentTooltip", parent);
            _root.pivot = new Vector2(0.5f, 1f);
            _shadow = UiKit.NewImage("Shadow", _root, UiKit.Ink).rectTransform;
            _frame = UiKit.NewImage("Frame", _root, UiKit.Ink).rectTransform;
            _paper = UiKit.NewImage("Paper", _root, UiKit.Parchment).rectTransform;
            _title = UiKit.NewText("Title", _root, 22f, UiKit.TitleText, font);
            _body = UiKit.NewText("Body", _root, 19f, UiKit.ParchmentText, font);
            _body.enableWordWrapping = true;
            _body.lineSpacing = 6f;
            _root.gameObject.SetActive(false);
        }

        public void ApplyFont(TMP_FontAsset font)
        {
            UiKit.SetFont(_title, font);
            UiKit.SetFont(_body, font);
        }

        public void Hide()
        {
            if (_root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(false);
            }
        }

        /// <summary>Shows the tooltip under <paramref name="anchor"/> (a canvas point), kept inside the canvas.</summary>
        public void Show(string title, string body, Vector2 anchor, Rect canvas)
        {
            if (!_root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(true);
            }
            _root.SetAsLastSibling();
            if (title != _lastTitle || body != _lastBody)
            {
                _lastTitle = title;
                _lastBody = body;
                Layout(title ?? "", body ?? "");
            }
            Vector2 size = _root.sizeDelta;
            // Below the icon by default; above it when there isn't room.
            float x = Mathf.Clamp(anchor.x, canvas.xMin + size.x * 0.5f + 4f, canvas.xMax - size.x * 0.5f - 4f);
            float top = anchor.y - Gap;
            if (top - size.y < canvas.yMin + 4f)
            {
                top = anchor.y + Gap + size.y + 60f;
            }
            top = Mathf.Min(top, canvas.yMax - 4f);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.anchoredPosition = new Vector2(x, top);
        }

        private void Layout(string title, string body)
        {
            _title.text = title;
            _body.text = body;
            Vector2 titleSize = title.Length > 0 ? _title.GetPreferredValues(title, MaxTextWidth, 0f) : Vector2.zero;
            float bodyWidth = Mathf.Min(MaxTextWidth, _body.GetPreferredValues(body).x);
            bodyWidth = Mathf.Max(bodyWidth, Mathf.Min(MaxTextWidth, titleSize.x));
            Vector2 bodySize = body.Length > 0 ? _body.GetPreferredValues(body, bodyWidth, 0f) : Vector2.zero;
            float innerWidth = Mathf.Max(titleSize.x, bodySize.x);
            float spacing = title.Length > 0 && body.Length > 0 ? 4f : 0f;
            float innerHeight = titleSize.y + spacing + bodySize.y;
            float width = innerWidth + (Padding + Border) * 2f;
            float height = innerHeight + (Padding + Border) * 2f;
            _root.sizeDelta = new Vector2(width, height);

            Stretch(_shadow, 0f, -4f, width, height);
            Stretch(_frame, 0f, 0f, width, height);
            Stretch(_paper, Border, -Border, width - Border * 2f, height - Border * 2f);
            PlaceText(_title, Border + Padding, -(Border + Padding), innerWidth, titleSize.y, title.Length > 0);
            PlaceText(_body, Border + Padding, -(Border + Padding + titleSize.y + spacing), innerWidth, bodySize.y, body.Length > 0);
        }

        private static void Stretch(RectTransform rect, float left, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, top);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void PlaceText(TextMeshProUGUI text, float left, float top, float width, float height, bool visible)
        {
            text.gameObject.SetActive(visible);
            Stretch(text.rectTransform, left, top, width, height);
        }
    }
}
