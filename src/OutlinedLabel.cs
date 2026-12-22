using TMPro;
using UnityEngine;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// A number with a solid black pixel outline: eight black copies offset around the text, then the text on top. Works
    /// with any font (a material outline depends on the font's shader, and the game's pixel font has none).
    /// </summary>
    internal sealed class OutlinedLabel
    {
        private static readonly Vector2[] Offsets =
        {
            new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, -1f), new Vector2(0f, 1f),
            new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f),
        };

        private readonly RectTransform _root;
        private readonly TextMeshProUGUI[] _outline = new TextMeshProUGUI[Offsets.Length];
        private readonly TextMeshProUGUI _face;
        private readonly float _thickness;
        private string _measured;
        private TMP_FontAsset _measuredFont;
        private Vector2 _size;

        public OutlinedLabel(string name, Transform parent, float size, Color colour, TMP_FontAsset font, float thickness = 2.5f)
        {
            _thickness = thickness;
            _root = UiKit.NewRect(name, parent);
            for (int i = 0; i < Offsets.Length; i++)
            {
                _outline[i] = UiKit.NewText("Outline" + i, _root, size, UiKit.Ink, font);
            }
            _face = UiKit.NewText("Face", _root, size, colour, font);
        }

        public RectTransform Rect => _root;

        public GameObject GameObject => _root.gameObject;

        public Color Colour
        {
            get => _face.color;
            set => _face.color = value;
        }

        public void ApplyFont(TMP_FontAsset font)
        {
            _measured = null;
            UiKit.SetFont(_face, font);
            foreach (TextMeshProUGUI text in _outline)
            {
                UiKit.SetFont(text, font);
            }
        }

        /// <summary>Sets the text and returns its size (outline included).</summary>
        public Vector2 Set(string value)
        {
            // The font is checked too, since another mod (PeglinFonts) can change it on the text directly.
            if (value != null && _measured == value && _measuredFont == _face.font)
            {
                return _size;
            }
            if (_face.text != value)
            {
                _face.text = value;
                foreach (TextMeshProUGUI text in _outline)
                {
                    text.text = value;
                }
            }
            Vector2 size = _face.GetPreferredValues(value);
            Place(_face.rectTransform, Vector2.zero, size);
            for (int i = 0; i < _outline.Length; i++)
            {
                Place(_outline[i].rectTransform, Offsets[i] * _thickness, size);
            }
            Vector2 total = size + new Vector2(_thickness * 2f, _thickness * 2f);
            _root.sizeDelta = total;
            _measured = value;
            _measuredFont = _face.font;
            _size = total;
            return total;
        }

        private static void Place(RectTransform rect, Vector2 offset, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = offset;
        }
    }
}
