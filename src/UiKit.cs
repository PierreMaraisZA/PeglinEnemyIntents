using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PeglinEnemyIntents
{
    /// <summary>Small helpers for building the uGUI pieces in code, plus the mod's colours.</summary>
    internal static class UiKit
    {
        public static readonly Color Ink = Hex(0x1A1020);
        public static readonly Color Parchment = Hex(0xF1E2BF);
        public static readonly Color ParchmentText = Hex(0x3A2414);
        public static readonly Color TitleText = Hex(0x8A2A1A);
        public static readonly Color Number = Hex(0xFFF6DC);
        public static readonly Color HotNumber = Hex(0xFFB08A);
        public static readonly Color Suffix = Hex(0xF5C64A);
        public static readonly Color DamageRed = Hex(0xB02428);
        public static readonly Color BlockBrown = Hex(0x6B3C1C);

        public static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 5;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }

        public static Image NewImage(string name, Transform parent, Color colour)
        {
            Image image = NewRect(name, parent).gameObject.AddComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A pixel-art sprite image: point filtered, aspect kept.</summary>
        public static Image NewIcon(string name, Transform parent)
        {
            Image image = NewImage(name, parent, Color.white);
            image.preserveAspect = true;
            return image;
        }

        public static TextMeshProUGUI NewText(string name, Transform parent, float size, Color colour, TMP_FontAsset font)
        {
            TextMeshProUGUI text = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                text.font = font;
            }
            text.fontSize = size;
            text.color = colour;
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = TextAlignmentOptions.Left;
            return text;
        }

        public static void SetFont(TextMeshProUGUI text, TMP_FontAsset font)
        {
            if (font != null && text != null && text.font != font)
            {
                text.font = font;
            }
        }
    }
}
