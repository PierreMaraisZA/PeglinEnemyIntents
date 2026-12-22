using PeglinEnemyIntents.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PeglinEnemyIntents
{
    /// <summary>The parchment badge over Peglin: total incoming damage, and how much Ballwark blocks.</summary>
    internal sealed class IncomingBadge
    {
        private const float Border = 4f;
        private const float IconSize = 46f;
        private const float Pad = 8f;

        private readonly RectTransform _root;
        private readonly RectTransform _shadow;
        private readonly RectTransform _frame;
        private readonly RectTransform _paper;
        private readonly Image _damageIcon;
        private readonly TextMeshProUGUI _damage;
        private readonly Image _blockIcon;
        private readonly TextMeshProUGUI _blocked;

        public IncomingBadge(Transform parent, TMP_FontAsset font)
        {
            _root = UiKit.NewRect("IncomingBadge", parent);
            _root.pivot = new Vector2(0.5f, 0f);
            _shadow = UiKit.NewImage("Shadow", _root, UiKit.Ink).rectTransform;
            _frame = UiKit.NewImage("Frame", _root, UiKit.Ink).rectTransform;
            _paper = UiKit.NewImage("Paper", _root, UiKit.Parchment).rectTransform;
            _damageIcon = UiKit.NewIcon("DamageIcon", _root);
            _damage = UiKit.NewText("Damage", _root, 36f, UiKit.DamageRed, font);
            _blockIcon = UiKit.NewIcon("BlockIcon", _root);
            _blocked = UiKit.NewText("Blocked", _root, 36f, UiKit.BlockBrown, font);
            _root.gameObject.SetActive(false);
        }

        public RectTransform Rect => _root;

        public IncomingSummary Summary { get; private set; }

        public bool Visible => _root.gameObject.activeSelf;

        public void ApplyFont(TMP_FontAsset font)
        {
            UiKit.SetFont(_damage, font);
            UiKit.SetFont(_blocked, font);
        }

        public void Hide()
        {
            if (_root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(false);
            }
        }

        public void Show(IncomingSummary summary, OrbIcons icons, float scale)
        {
            Summary = summary;
            if (!summary.Any)
            {
                Hide();
                return;
            }
            if (!_root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(true);
            }
            _root.localScale = new Vector3(scale, scale, 1f);

            float x = Border + Pad;
            int tier = IntentText.AttackTier(summary.Total, 1);
            x = PlaceIcon(_damageIcon, icons.Get("melee" + tier), x);
            x = PlaceText(_damage, summary.Total.ToString(), x) + Pad;
            bool blocks = summary.Blocked > 0;
            _blockIcon.gameObject.SetActive(blocks);
            _blocked.gameObject.SetActive(blocks);
            if (blocks)
            {
                x = PlaceIcon(_blockIcon, icons.Get("ballwark"), x + 2f);
                x = PlaceText(_blocked, summary.Blocked.ToString(), x) + Pad;
            }
            float width = x + Border;
            float height = IconSize + (Border + 3f) * 2f;
            _root.sizeDelta = new Vector2(width, height);
            Frame(_shadow, 0f, -4f, width, height);
            Frame(_frame, 0f, 0f, width, height);
            Frame(_paper, Border, -Border, width - Border * 2f, height - Border * 2f);
        }

        private float PlaceIcon(Image image, Sprite sprite, float left)
        {
            image.sprite = sprite;
            image.enabled = sprite != null;
            if (sprite == null)
            {
                return left;
            }
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            rect.anchoredPosition = new Vector2(left, 0f);
            return left + IconSize + 3f;
        }

        private static float PlaceText(TextMeshProUGUI text, string value, float left)
        {
            text.text = value;
            Vector2 size = text.GetPreferredValues(value);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(left, 0f);
            return left + size.x;
        }

        private static void Frame(RectTransform rect, float left, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, top);
            rect.sizeDelta = new Vector2(width, height);
        }

        public void MoveTo(Vector2 canvasPoint)
        {
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.anchoredPosition = canvasPoint;
        }
    }
}
