using System;
using HarmonyLib;
using PeglinUI.SettingsMenu;
using PeglinUI.SettingsMenu.Options;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// Adds a "Show Enemy Intents" On/Off row to the game's Options list, right above Delete Save Data. The row is a
    /// copy of the game's own Show Cruciball Completion carousel, so it looks and works like every other option; its
    /// change action is pointed at this mod's Enabled setting (the same one the F10 key flips).
    /// </summary>
    [HarmonyPatch(typeof(OptionsMenu), "OnEnable")]
    internal static class OptionsMenuPatch
    {
        public const string RowName = "PeglinEnemyIntents_IntentsRow";
        private const string Label = "Show Enemy Intents";

        // After the other mods that add rows, so the list is final when ours goes in. Runs before OnEnable so the
        // game's own "select the first option" sees the finished list.
        [HarmonyAfter("PeglinKeybinds", "PeglinFonts")]
        private static void Prefix(OptionsMenu __instance)
        {
            try
            {
                Selectable delete = __instance.deleteButtonSelectable;
                if (delete == null || delete.transform.parent == null)
                {
                    ModLog.Warn("Options menu layout not recognised (no Delete Save Data row); the intents row wasn't added.");
                    return;
                }
                CarouselOptionsBoolean carousel = FindOrAddRow(__instance, delete.transform.parent);
                if (carousel == null)
                {
                    return;
                }
                Place(carousel.transform, delete);
                carousel.ShowOption(Plugin.Enabled.Value);
            }
            catch (Exception e)
            {
                ModLog.Error($"Couldn't add the intents row to the Options menu: {e}");
            }
        }

        private static CarouselOptionsBoolean FindOrAddRow(OptionsMenu menu, Transform contents)
        {
            Transform existing = contents.Find(RowName);
            if (existing != null)
            {
                return existing.GetComponentInChildren<CarouselOptionsBoolean>(true);
            }
            CarouselOptionsBoolean template = menu.ShowCruciballCompletionOnTooltips;
            if (template == null)
            {
                ModLog.Warn("Options menu layout not recognised (no Show Cruciball Completion row); the intents row wasn't added.");
                return null;
            }

            // Copy under an inactive parent so none of the copy's scripts wake up before it's been adjusted.
            var holder = new GameObject("PeglinEnemyIntents_Holder");
            holder.SetActive(false);
            GameObject row = UnityEngine.Object.Instantiate(template.gameObject, holder.transform, false);
            row.name = RowName;
            CarouselOptionsBoolean carousel = row.GetComponentInChildren<CarouselOptionsBoolean>(true);
            if (carousel == null)
            {
                UnityEngine.Object.Destroy(holder);
                ModLog.Warn("Options menu's Show Cruciball Completion row has no carousel; the intents row wasn't added.");
                return null;
            }
            // The label's translation script would put the Cruciball text back.
            TMP_Text optionText = Reflect.Get<TextMeshProUGUI>(carousel, "_optionText");
            foreach (MonoBehaviour behaviour in row.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour != null && behaviour.GetType().Name == "Localize" && behaviour.GetComponent<TMP_Text>() != optionText)
                {
                    UnityEngine.Object.DestroyImmediate(behaviour);
                }
            }
            foreach (TMP_Text text in row.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text != optionText)
                {
                    text.text = Label;
                }
            }
            // The copy has no listeners of its own (delegates aren't copied), so only ours runs.
            carousel.changeSettingAction = value =>
            {
                if (Plugin.Enabled.Value != value)
                {
                    Plugin.Enabled.Value = value;
                    ModLog.Info($"Enemy intents {(value ? "on" : "off")} (Options menu).");
                }
            };

            row.transform.SetParent(contents, false);
            row.SetActive(true);
            UnityEngine.Object.Destroy(holder);
            return carousel;
        }

        /// <summary>Puts the row straight above Delete Save Data and links controller up/down through it.</summary>
        private static void Place(Transform row, Selectable delete)
        {
            int index = delete.transform.GetSiblingIndex();
            if (row.GetSiblingIndex() > index)
            {
                row.SetSiblingIndex(index);
            }
            else if (row.GetSiblingIndex() < index - 1)
            {
                row.SetSiblingIndex(index - 1);
            }

            Selectable ours = row.GetComponent<Selectable>();
            if (ours == null)
            {
                return;
            }
            Transform contents = row.parent;
            Selectable above = Neighbour(contents, row.GetSiblingIndex(), -1);
            ours.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = above,
                selectOnDown = delete,
            };
            if (above != null && above.navigation.mode == Navigation.Mode.Explicit)
            {
                Navigation nav = above.navigation;
                nav.selectOnDown = ours;
                above.navigation = nav;
            }
            if (delete.navigation.mode == Navigation.Mode.Explicit)
            {
                Navigation nav = delete.navigation;
                nav.selectOnUp = ours;
                delete.navigation = nav;
            }
        }

        private static Selectable Neighbour(Transform contents, int index, int direction)
        {
            for (int i = index + direction; i >= 0 && i < contents.childCount; i += direction)
            {
                Selectable candidate = contents.GetChild(i).GetComponent<Selectable>();
                if (candidate != null && candidate.gameObject.activeSelf)
                {
                    return candidate;
                }
            }
            return null;
        }
    }
}
