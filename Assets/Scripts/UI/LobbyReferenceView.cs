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

        private const string SelectedAvatarKey = "Lobby.SelectedAvatar";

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
            var page = Q.Design(root, MarkerName, fullHeight: true);
            var hero = RealmArt.Art(page, "lobby-hero-seated", 115, 640, 475, 420);
            hero.name = "LobbyHero";
            hero.rectTransform.anchorMin = hero.rectTransform.anchorMax = new Vector2(0, .5f);
            hero.rectTransform.anchoredPosition = new Vector2(115, Q.Height * .5f - 640);

            var profile = Q.Rect(page, "ProfileArtwork", 0, 0, 720, 200);
            var portraitClip = Q.Rect(profile, "PortraitClip", 46, 46, 142, 142);
            var mask = portraitClip.gameObject.AddComponent<LobbyPortraitMask>();
            mask.raycastTarget = false;
            mask.color = Q.Paper;
            portraitClip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var portrait = Q.Rect(portraitClip, "portrait", 0, 0, 142, 142).gameObject.AddComponent<RawImage>();
            portrait.name = "portrait";
            portrait.raycastTarget = false;
            RealmArt.Art(profile, "avatar_frame", 40, 36, 154, 154);
            Q.Text(profile, "PlayerName", "清风道人", 224, 62, 430, 64, 42, Q.Ink, TextAlignmentOptions.Left);
            Q.Text(profile, "RealmValue", "境界待同步", 226, 128, 400, 44, 28, Q.Muted, TextAlignmentOptions.Left);
            Q.Divider(profile, 226, 122, 320);
            ButtonAt(page, "AvatarGroup", 32, 32, 640, 165);
            var more = ButtonAt(page, "More", 799, 49, 100, 100);
            for (int i = 0; i < 3; i++)
            {
                var line = Q.Divider(more.transform, 27, 29 + i * 15, 46);
                line.color = Q.Ink;
                line.rectTransform.sizeDelta = new Vector2(46, 3);
            }

            string[] sideIcons = { "activity", "welfare" };
            string[] sideNames = { "ActivitySide", "WelfareSide" };
            string[] sideLabels = { "活动", "福利" };
            for (int i = 0; i < sideNames.Length; i++)
            {
                float y = 240 + i * 158;
                var button = ButtonAt(page, sideNames[i], 772, y, 140, 145);
                RealmArt.Art(button.transform, sideIcons[i], 41, 0, 72, 72);
                Q.Text(button.transform, "Label", sideLabels[i], 10, 85, 130, 47, 29);
            }

            var questCard = RealmArt.Art(page, "info_card", 50, 1403, 841, 104, false);
            questCard.name = "QuestCard";
            questCard.color = new Color(1, 1, 1, .92f);
            Q.PinBottom(questCard.rectTransform, 165);
            Q.PinBottom(Q.Text(page, "QuestTitle", "仙途指引  ›", 77, 1410, 450, 48, 32, Q.Ink, TextAlignmentOptions.Left).rectTransform, 214);
            Q.PinBottom(Q.Text(page, "QuestHint", "踏入秘境，寻访修行机缘", 77, 1460, 750, 34, 25, Q.Muted, TextAlignmentOptions.Left).rectTransform, 178);
            Q.PinBottom((RectTransform)ButtonAt(page, "QuestGuide", 50, 1403, 841, 104).transform, 165);

            string[] icons = { "nav_character", "nav_cultivation", "nav_realm", "nav_sect", "nav_inventory", "nav_souljade" };
            string[] names = { "CharacterSide", "Cultivation", "Secret", "Sect", "Inventory", "MagicArtifact" };
            string[] labels = { "角色", "修炼", "秘境", "宗门", "背包", "魂玉" };
            for (int i = 0; i < names.Length; i++)
            {
                var button = ButtonAt(page, names[i], i * 941f / 6, 1511, 941f / 6, 161);
                Q.PinBottom((RectTransform)button.transform, 0);
                const float iconHeight = 78;
                var icon = RealmArt.Art(button.transform, icons[i], 0, 16, iconHeight, iconHeight);
                var sprite = icon.sprite;
                float width = sprite == null ? iconHeight : iconHeight * sprite.rect.width / sprite.rect.height;
                icon.rectTransform.sizeDelta = new Vector2(width, iconHeight);
                icon.rectTransform.anchoredPosition = new Vector2((941f / 6 - width) / 2, -16);
                Q.Text(button.transform, "Label", labels[i], 4, 101, 941f / 6 - 8, 44, 31, Q.Ink);
            }

            RefreshCharacterSelection(page);
            return GetBindings(page);
        }

        public static Bindings GetBindings(RectTransform page)
        {
            // 编辑器中已打开的旧场景可能仍保存着整条导航底板。
            page.Find("NavigationBackground")?.gameObject.SetActive(false);
            page.Find("NavigationDivider")?.gameObject.SetActive(false);
            return new Bindings
            {
                Cultivation = NavigationButton(page, "Cultivation", "nav_cultivation"), Inventory = NavigationButton(page, "Inventory", "nav_inventory"),
                MagicArtifact = NavigationButton(page, "MagicArtifact", "nav_souljade"), CharacterSide = NavigationButton(page, "CharacterSide", "nav_character"),
                SectSide = Find(page, "SectSide"), ActivitySide = Find(page, "ActivitySide"),
                WelfareSide = Find(page, "WelfareSide"), QuestGuide = Find(page, "QuestGuide"),
                Equipment = Find(page, "Equipment"),
                Secret = NavigationButton(page, "Secret", "nav_realm"), Sect = NavigationButton(page, "Sect", "nav_sect"),
                More = Find(page, "More")
            };
        }

        private static Button NavigationButton(RectTransform page, string name, string iconName)
        {
            var button = Find(page, name);
            var icon = button?.transform.Find(iconName)?.GetComponent<Image>();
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
            bool female = PlayerPrefs.GetInt(CharacterPanel.SelectedCharacterKey, 0) == 1;
            var displayName = root.Find("ProfileArtwork/PlayerName")?.GetComponent<TMP_Text>();
            if (displayName != null) displayName.text = female ? "云梦仙子" : "清风道人";

            var hero = root.Find("LobbyHero")?.GetComponent<Image>();
            if (hero != null)
            {
                hero.sprite = RealmArt.Sprite(female ? "lobby-hero-female" : "lobby-hero-seated");
                hero.preserveAspect = true;
            }

            var avatar = RealmArt.Sprite(PlayerPrefs.GetString(SelectedAvatarKey, female ? "lobby-avatar-female" : "lobby-avatar-male"));
            ApplyAvatar(root, avatar);
        }

        public static bool SetAvatar(RectTransform root, string resourceName)
        {
            if (root == null || string.IsNullOrEmpty(resourceName)) return false;
            if (!ApplyAvatar(root, RealmArt.Sprite(resourceName))) return false;
            PlayerPrefs.SetString(SelectedAvatarKey, resourceName);
            PlayerPrefs.Save();
            return true;
        }

        private static bool ApplyAvatar(RectTransform root, Sprite avatar)
        {
            var clip = root.Find("ProfileArtwork/PortraitClip");
            var portrait = clip?.Find("portrait")?.GetComponent<RawImage>();
            if (portrait == null || avatar == null) return false;

            // 已保存的大厅场景也要显示独立的圆形底色。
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

