using XiuXian.Config;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Q = XiuXian.Core.QuietInkUI;
using RealmArt = XiuXian.RealmMap.RealmMapArt;

namespace XiuXian.Core
{
    // Positions share the approved 941 x 1672 portrait composition.
    public static class LobbyReferenceView
    {
        public const string MarkerName = "LobbyRealmMapV1";
        public const float TopPadding = 150f;

        private const string SelectedAvatarKey = "Lobby.SelectedAvatar";
        private static readonly Color Ivory = new Color32(255, 245, 218, 255);

        public sealed class Bindings
        {
            public Button Cultivation, Battle, Inventory, MagicArtifact, More, CharacterSide,
                InventorySide, TaskSide, SectSide, ActivitySide, WelfareSide, QuestGuide,
                QuestBanner, Secret, Sect, Partner, SideTask, SideRank, SoulJade, Equipment;
        }

        public static Bindings Build(RectTransform root)
        {
            var controller = root.GetComponent<LobbyBuildingController>();
            if (controller != null) controller.enabled = false;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i).gameObject;
                child.SetActive(false);
                child.name += "-Retired";
                if (Application.isPlaying) Object.Destroy(child);
                else Object.DestroyImmediate(child);
            }

            var background = root.GetComponent<Image>();
            if (background != null)
            {
                background.sprite = null;
                background.color = Q.Paper;
            }

            Q.CoverBackground(RealmArt.Art(root, "lobby-background", 0, 0, 941, 1672, false));
            var page = Q.Design(root, MarkerName, fullHeight: true, topPadding: TopPadding);
            var shade = RealmArt.Art(page, "gate-navigation-shade", 0, 1459, 941, 213, false);
            Q.PinBottom(shade.rectTransform, 0);
            var profile = Q.Rect(page, "ProfileArtwork", 0, 0, 270, 110);
            RealmArt.Art(profile, "gate-profile", 20, 24, 247, 84, false);
            RealmArt.Art(profile, "gate-seal", 40, 37, 63, 64);
            var portraitClip = Q.Rect(profile, "PortraitClip", 43, 40, 56, 56);
            var mask = portraitClip.gameObject.AddComponent<LobbyPortraitMask>();
            mask.raycastTarget = false;
            mask.color = Q.Paper;
            portraitClip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var portrait = Q.Rect(portraitClip, "portrait", 0, 0, 56, 56).gameObject.AddComponent<RawImage>();
            portrait.name = "portrait";
            portrait.raycastTarget = false;
            Q.Text(profile, "PlayerName", "", 118, 34, 129, 41, 26, Ivory, TextAlignmentOptions.Left);
            Q.Text(profile, "RealmValue", "", 119, 70, 119, 25, 16,
                new Color32(171, 208, 195, 255), TextAlignmentOptions.Left);
            ButtonAt(page, "AvatarGroup", 20, 24, 247, 84);
            var more = ButtonAt(page, "More", 835, 10, 105, 84);
            RealmArt.Art(more.transform, "gate-menu-base", 15, 8, 79, 54, false);
            more.targetGraphic = RealmArt.Art(more.transform, "gate-menu", 37, 24, 37, 28);
            more.transition = Selectable.Transition.ColorTint;

            string[] sideNames = { "ActivitySide", "WelfareSide" };
            var sideFeatures = new[] { LobbyFeaturePanel.Feature.Activity, LobbyFeaturePanel.Feature.Welfare };
            for (int i = 0; i < sideNames.Length; i++)
            {
                var button = ButtonAt(page, sideNames[i], 830, 125 + i * 120, 97, 106);
                RealmArt.Art(button.transform, "gate-side", 0, 0, 97, 106, false);
                button.targetGraphic = RealmArt.Art(button.transform, "gate-" + GameConfig.FeatureMenuCfg.Get((int)sideFeatures[i]).Art, 19, 8, 58, 52);
                button.transition = Selectable.Transition.ColorTint;
                Q.Text(button.transform, "Caption", GameConfig.FeatureMenuCfg.Get((int)sideFeatures[i]).Name, 5, 58, 90, 40, 26, Ivory);
            }

            var questCard = RealmArt.Art(page, "gate-quest", 33, 1395, 872, 88, false);
            questCard.name = "QuestCard";
            Q.PinBottom(questCard.rectTransform, 189);
            Q.PinBottom(Q.Text(page, "QuestTitle", "", 103, 0, 166, 48, 32, Ivory, TextAlignmentOptions.Left).rectTransform, 211);
            Q.PinBottom(RealmArt.Art(page, "gate-quest-rule", 287, 0, 320, 14, false).rectTransform, 228);
            Q.PinBottom(Q.Text(page, "QuestHint", "", 669, 0, 146, 48, 29, new Color32(16, 46, 49, 255),
                TextAlignmentOptions.Left).rectTransform, 211);
            Q.PinBottom(RealmArt.Art(page, "gate-arrow", 820, 0, 17, 21).rectTransform, 224);
            var guide = ButtonAt(page, "QuestGuide", 33, 0, 597, 88);
            var go = ButtonAt(page, "QuestBanner", 630, 0, 275, 88);
            foreach (var control in new[] { guide, go })
            {
                Q.PinBottom((RectTransform)control.transform, 189);
                control.targetGraphic = questCard;
                control.transition = Selectable.Transition.SpriteSwap;
                control.spriteState = new SpriteState { pressedSprite = RealmArt.Sprite("gate-quest-down"),
                    disabledSprite = RealmArt.Sprite("gate-quest-disabled") };
            }

            var entries = GameConfig.LobbyNavigationCfg.Rows;
            for (int i = 0; i < entries.Count; i++)
            {
                var button = ButtonAt(page, entries[i].Control, i * 941f / entries.Count, 1511, 941f / entries.Count, 161);
                Q.PinBottom((RectTransform)button.transform, 0);
                float cx = 941f / (2 * entries.Count) + entries[i].Offset;
                var icon = RealmArt.Art(button.transform, "gate-" + entries[i].Icon, cx - entries[i].Size / 2,
                    46 - entries[i].Size / 2, entries[i].Size, entries[i].Size);
                icon.name = entries[i].Icon;
                Q.Text(button.transform, "Caption", entries[i].Name, cx - 61, 81, 122, 46, 30, Ivory);
                var focus = RealmArt.Art(button.transform, "gate-nav-focus", cx - 52, 129, 104, 12, false);
                var colors = button.colors;
                colors.normalColor = colors.disabledColor = Color.clear;
                colors.highlightedColor = colors.pressedColor = colors.selectedColor = Color.white;
                button.colors = colors;
                button.targetGraphic = focus;
                button.transition = Selectable.Transition.ColorTint;
            }

            RefreshCharacterSelection(page);
            return GetBindings(page);
        }

        public static Bindings GetBindings(RectTransform page)
        {
            foreach (var entry in GameConfig.LobbyNavigationCfg.Rows)
            {
                var button = Find(page, entry.Control);
                if (button == null) continue;
                var caption = button.transform.Find("Caption")?.GetComponent<TMP_Text>();
                if (caption != null) caption.text = entry.Name;
                foreach (var picture in button.GetComponentsInChildren<Image>(true))
                    if (picture.name.StartsWith("nav_", System.StringComparison.Ordinal))
                        picture.sprite = RealmArt.Sprite("gate-" + entry.Icon);
            }
            // 编辑器中已打开的旧场景可能仍保存着整条导航底板。
            page.Find("NavigationBackground")?.gameObject.SetActive(false);
            page.Find("NavigationDivider")?.gameObject.SetActive(false);
            return new Bindings
            {
                Cultivation = NavigationButton(page, "Cultivation", "nav_cultivation"), Inventory = NavigationButton(page, "Inventory", "nav_inventory"),
                MagicArtifact = NavigationButton(page, "MagicArtifact", "nav_souljade"), CharacterSide = NavigationButton(page, "CharacterSide", "nav_character"),
                SectSide = Find(page, "SectSide"), ActivitySide = Find(page, "ActivitySide"),
                WelfareSide = Find(page, "WelfareSide"), QuestGuide = Find(page, "QuestGuide"), QuestBanner = Find(page, "QuestBanner"),
                Equipment = Find(page, "Equipment"),
                Secret = NavigationButton(page, "Secret", "nav_realm"), Sect = NavigationButton(page, "Sect", "nav_sect"),
                More = Find(page, "More")
            };
        }

        private static Button NavigationButton(RectTransform page, string name, string iconName)
        {
            var button = Find(page, name);
            var icon = button?.transform.Find("gate-nav-focus")?.GetComponent<Image>()
                ?? button?.transform.Find(iconName)?.GetComponent<Image>();
            if (icon != null)
            {
                button.targetGraphic = icon;
                button.transition = Selectable.Transition.ColorTint;
            }
            return button;
        }

        private static Button Find(Transform root, string name) => root?.Find(name)?.GetComponent<Button>();
        public static Button EnsureSoulJadeShortcut(RectTransform root) => Find(root, "MagicArtifact");

        public static void RefreshCharacterSelection(RectTransform root)
        {
            if (root == null) return;
            var appearance = GameConfig.CharacterAppearanceCfg.Get(PlayerPrefs.GetInt(CharacterPanel.SelectedCharacterKey, 0));
            var displayName = root.Find("ProfileArtwork/PlayerName")?.GetComponent<TMP_Text>();
            if (displayName != null) displayName.text = appearance.Name;

            var clip = root.Find("ProfileArtwork/PortraitClip");
            string selected = PlayerPrefs.GetString(SelectedAvatarKey, "");
            if (string.IsNullOrEmpty(selected) && PlayerPrefs.HasKey(CharacterPanel.SelectedCharacterKey))
                selected = appearance.Avatar;
            var avatar = ResolveAvatar(selected);
            if (clip != null) clip.gameObject.SetActive(avatar != null);
            if (avatar != null) ApplyAvatar(root, avatar);
        }

        private static Sprite ResolveAvatar(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var appearance in GameConfig.CharacterAppearanceCfg.Rows)
                if (name == appearance.Avatar) return Q.Sprite(appearance.Portrait);
            return RealmArt.Sprite(name);
        }

        internal static void SetAppearanceAvatar(int appearanceId) =>
            PlayerPrefs.SetString(SelectedAvatarKey, GameConfig.CharacterAppearanceCfg.Get(appearanceId).Avatar);

        public static bool SetAvatar(RectTransform root, string resourceName)
        {
            if (root == null || string.IsNullOrEmpty(resourceName)) return false;
            if (!ApplyAvatar(root, ResolveAvatar(resourceName))) return false;
            PlayerPrefs.SetString(SelectedAvatarKey, resourceName);
            PlayerPrefs.Save();
            return true;
        }

        private static bool ApplyAvatar(RectTransform root, Sprite avatar)
        {
            var clip = root.Find("ProfileArtwork/PortraitClip");
            var portrait = clip?.Find("portrait")?.GetComponent<RawImage>();
            if (portrait == null || avatar == null) return false;

            clip.gameObject.SetActive(true);
            clip.GetComponent<LobbyPortraitMask>().color = Q.Paper;
            clip.GetComponent<Mask>().showMaskGraphic = true;
            portrait.texture = avatar.texture;
            var rect = avatar.rect;
            portrait.uvRect = new Rect(rect.x / avatar.texture.width, rect.y / avatar.texture.height,
                rect.width / avatar.texture.width, rect.height / avatar.texture.height);
            return true;
        }

        private static Button ButtonAt(Transform parent, string name, float x, float y, float w, float h)
        {
            var button = Q.Button(parent, name, "", x, y, w, h, null, null);
            button.interactable = true;
            button.transition = Selectable.Transition.None;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            return button;
        }
    }
}

