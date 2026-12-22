using Battle.StatusEffects;
using PeglinUI;
using UnityEngine;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// Shows text in the game's own tooltip, the one used for status effects such as Ballwark, so intents look and read
    /// like the rest of the game. The tooltip is opened the way a status icon opens it, then its text is replaced.
    /// </summary>
    internal sealed class GameTooltip
    {
        private object _key;
        private string _text;
        private Tooltip _tooltip;

        private Tooltip Find()
        {
            TooltipManager manager = TooltipManager.Instance;
            if (manager == null)
            {
                return null;
            }
            if (_tooltip == null)
            {
                _tooltip = Reflect.Get<Tooltip>(manager, "_tooltipStatusEffects");
            }
            return _tooltip != null && _tooltip.descriptionText != null ? _tooltip : null;
        }

        /// <summary>
        /// Shows <paramref name="body"/> (with <paramref name="title"/> as its first line) beside <paramref name="anchor"/>.
        /// <paramref name="key"/> identifies what is hovered, so moving to another icon re-places the tooltip.
        /// Returns false when the game's tooltip isn't available.
        /// </summary>
        public bool Show(object key, string title, string body, RectTransform anchor)
        {
            Tooltip tooltip = Find();
            if (tooltip == null || anchor == null)
            {
                return false;
            }
            Canvas canvas = TooltipManager.Instance.GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera == null)
            {
                canvas.worldCamera = Camera.main;
            }
            string text = string.IsNullOrEmpty(title) ? body : $"<u>{title}</u>\n{body}";
            bool showing = _key != null && tooltip.gameObject.activeSelf && tooltip.descriptionText.text == _text;
            if (!showing || !Equals(key, _key))
            {
                var corners = new Vector3[4];
                anchor.GetWorldCorners(corners);
                // Top right of the icon, offset the way the game offsets a status icon's tooltip.
                TooltipManager.Instance.ShowTooltipStatusEffect(StatusEffectType.Strength, corners[2], new Vector3(0.3f, -0.3f), false);
            }
            if (tooltip.descriptionText.text != text)
            {
                tooltip.descriptionText.text = text;
            }
            _key = key;
            _text = text;
            return true;
        }

        /// <summary>Hides the tooltip if it is still showing this mod's text (never one the game opened since).</summary>
        public void Hide()
        {
            if (_key == null)
            {
                return;
            }
            Tooltip tooltip = Find();
            if (tooltip != null && tooltip.gameObject.activeSelf && tooltip.descriptionText.text == _text)
            {
                TooltipManager.Instance.HideTooltip();
            }
            _key = null;
            _text = null;
        }
    }
}
