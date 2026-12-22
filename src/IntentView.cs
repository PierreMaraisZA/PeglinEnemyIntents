using System.Collections.Generic;
using PeglinEnemyIntents.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// The intent over one enemy: the main icon, its number, and smaller icons for anything else it does that turn
    /// (a buff after its hit, a free action). Laid out left to right and centred over the enemy.
    /// </summary>
    internal sealed class IntentView
    {
        private const float IconSize = 46f;
        private const float ExtraSize = 28f;
        private const float NumberSize = 44f;
        private const float SuffixSize = 28f;
        private const int MaxExtras = 3;

        private readonly RectTransform _root;
        private readonly Image _icon;
        private readonly OutlinedLabel _number;
        private readonly OutlinedLabel _suffix;
        private readonly List<Image> _extras = new List<Image>();
        private readonly CanvasGroup _group;
        private float _width;

        public IntentView(Transform parent, TMP_FontAsset font)
        {
            _root = UiKit.NewRect("Intent", parent);
            _root.pivot = new Vector2(0.5f, 0f);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _icon = UiKit.NewIcon("Icon", _root);
            _number = new OutlinedLabel("Number", _root, NumberSize, UiKit.Number, font, 3f);
            _suffix = new OutlinedLabel("Suffix", _root, SuffixSize, UiKit.Suffix, font, 2.5f);
            for (int i = 0; i < MaxExtras; i++)
            {
                _extras.Add(UiKit.NewIcon("Extra" + i, _root));
            }
            ApplyFont(font);
        }

        public Intent Intent { get; private set; }

        public int EnemyId { get; set; }

        public RectTransform Rect => _root;

        public bool Visible => _root.gameObject.activeSelf;

        public void ApplyFont(TMP_FontAsset font)
        {
            _number.ApplyFont(font);
            _suffix.ApplyFont(font);
        }

        public void SetVisible(bool visible)
        {
            if (_root.gameObject.activeSelf != visible)
            {
                _root.gameObject.SetActive(visible);
            }
        }

        /// <summary>Shows an intent, or hides when it has nothing to show.</summary>
        public void Show(Intent intent, OrbIcons icons, float scale, bool showMoves)
        {
            Intent = intent;
            IntentPart main = intent?.Main;
            if (main == null || main.Kind == IntentKind.None || (main.Kind == IntentKind.Move && !showMoves && !HasShownExtras(intent, showMoves)))
            {
                SetVisible(false);
                return;
            }
            SetVisible(true);
            _root.localScale = new Vector3(scale, scale, 1f);

            Sprite sprite = icons.Get(IntentText.IconKey(main));
            float iconSize = IconSize;
            if (main.Kind == IntentKind.Melee)
            {
                // The sword grows a little with each damage tier, as in Slay the Spire.
                iconSize *= 0.9f + 0.1f * IntentText.AttackTier(main.Amount, main.Hits);
            }
            _icon.sprite = sprite;
            _icon.enabled = sprite != null;
            Place(_icon.rectTransform, 0f, iconSize);
            float x = sprite != null ? iconSize + 2f : 0f;

            IntentNumber number = IntentText.Number(main);
            bool hot = main.IsAttack && IntentText.AttackTier(main.Amount, main.Hits) >= 3;
            _number.Colour = hot ? UiKit.HotNumber : UiKit.Number;
            x = PlaceText(_number, number.Main, x, iconSize);
            x = PlaceText(_suffix, number.Suffix, x, iconSize);

            int shown = 0;
            foreach (IntentPart extra in intent.Extras)
            {
                if (shown >= MaxExtras)
                {
                    break;
                }
                if (extra.Kind == IntentKind.None || (extra.Kind == IntentKind.Move && !showMoves))
                {
                    continue;
                }
                Sprite extraSprite = icons.Get(IntentText.IconKey(extra));
                if (extraSprite == null)
                {
                    continue;
                }
                Image image = _extras[shown++];
                image.sprite = extraSprite;
                image.enabled = true;
                image.gameObject.SetActive(true);
                Place(image.rectTransform, x + 2f, ExtraSize, (iconSize - ExtraSize) * 0.5f);
                x += ExtraSize + 2f;
            }
            for (int i = shown; i < _extras.Count; i++)
            {
                _extras[i].gameObject.SetActive(false);
            }

            _width = Mathf.Max(1f, x);
            _root.sizeDelta = new Vector2(_width, iconSize);
            // Shift the children so the whole row is centred on the root's pivot.
            float offset = -_width * 0.5f;
            foreach (RectTransform child in _root)
            {
                if (!child.gameObject.activeSelf)
                {
                    continue;
                }
                Vector2 p = child.anchoredPosition;
                child.anchoredPosition = new Vector2(p.x + offset, p.y);
            }
            // Moving forward isn't a threat yet: dim it, as the mockup does.
            _group.alpha = main.Kind == IntentKind.Move ? 0.65f : 1f;
        }

        private static bool HasShownExtras(Intent intent, bool showMoves)
        {
            foreach (IntentPart extra in intent.Extras)
            {
                if (extra.Kind != IntentKind.None && (extra.Kind != IntentKind.Move || showMoves))
                {
                    return true;
                }
            }
            return false;
        }

        private static void Place(RectTransform rect, float left, float size, float bottom = 0f)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(left, bottom);
        }

        private static float PlaceText(OutlinedLabel text, string value, float left, float rowHeight)
        {
            if (string.IsNullOrEmpty(value))
            {
                text.GameObject.SetActive(false);
                return left;
            }
            text.GameObject.SetActive(true);
            Vector2 size = text.Set(value);
            RectTransform rect = text.Rect;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(size.x, size.y);
            rect.anchoredPosition = new Vector2(left, rowHeight * 0.5f);
            return left + size.x;
        }

        /// <summary>Places the row so its bottom centre sits at the given canvas point, bobbing gently.</summary>
        public void MoveTo(Vector2 canvasPoint, float bob)
        {
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.anchoredPosition = canvasPoint + new Vector2(0f, bob);
        }

        public void Destroy()
        {
            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
            }
        }
    }
}
