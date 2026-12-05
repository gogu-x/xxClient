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

        public sealed class Bindings
        {
            public Button Cultivation, Battle, Inventory, MagicArtifact, More, CharacterSide,
                InventorySide, TaskSide, SectSide, ActivitySide, WelfareSide, QuestGuide,
                QuestBanner, SecretPortal, Secret, Sect, Partner, SideTask, SideRank, SoulJade, Equipment;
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
            portraitClip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var portrait = Q.Rect(portraitClip, "portrait", 0, 0, 142, 142).gameObject.AddComponent<RawImage>();
            portrait.name = "portrait";
            portrait.raycastTarget = false;
            RealmArt.Art(profile, "avatar_frame", 40, 36, 154, 154);
            Q.Text(profile, "PlayerName", "", 224, 62, 430, 64, 42, Q.Ink, TextAlignmentOptions.Left);
            Q.Text(profile, "RealmValue", "", 226, 128, 400, 44, 28, Q.Muted, TextAlignmentOptions.Left);
            Q.Divider(profile, 226, 122, 320);
            ButtonAt(page, "AvatarGroup", 32, 32, 640, 165);
            var more = ButtonAt(page, "More", 799, 49, 100, 100);
            for (int i = 0; i < 3; i++)
            {
                var line = Q.Divider(more.transform, 27, 29 + i * 15, 46);
                line.color = Q.Ink;
                line.rectTransform.sizeDelta = new Vector2(46, 3);
            }

            string[] sideNames = { "ActivitySide", "WelfareSide" };
            var sideFeatures = new[] { LobbyFeaturePanel.Feature.Activity, LobbyFeaturePanel.Feature.Welfare };
            for (int i = 0; i < sideNames.Length; i++)
            {
                float y = 240 + i * 158;
                var button = ButtonAt(page, sideNames[i], 772, y, 140, 145);
                RealmArt.Art(button.transform, GameConfig.FeatureMenuCfg.Get((int)sideFeatures[i]).Art, 41, 0, 72, 72);
                Q.Text(button.transform, "Label", GameConfig.FeatureMenuCfg.Get((int)sideFeatures[i]).Name, 10, 85, 130, 47, 29);
            }

            var questCard = RealmArt.Art(page, "info_card", 50, 1403, 841, 104, false);
            questCard.name = "QuestCard";
            questCard.color = new Color(1, 1, 1, .92f);
            Q.PinBottom(questCard.rectTransform, 165);
            Q.PinBottom(Q.Text(page, "QuestTitle", "", 77, 1410, 450, 48, 32, Q.Ink, TextAlignmentOptions.Left).rectTransform, 214);
            Q.PinBottom(Q.Text(page, "QuestHint", "", 77, 1460, 750, 34, 25, Q.Muted, TextAlignmentOptions.Left).rectTransform, 178);
            Q.PinBottom((RectTransform)ButtonAt(page, "QuestGuide", 50, 1403, 841, 104).transform, 165);

            var footer = Q.Rect(page, "NavigationBackground", 0, 1510, 941, 162).gameObject.AddComponent<Image>();
            footer.color = new Color(Q.Paper.r, Q.Paper.g, Q.Paper.b, .94f);
            footer.raycastTarget = false;
            Q.PinBottom(footer.rectTransform, 0);
            var navigationDivider = Q.Divider(page, 0, 1510, 941);
            navigationDivider.name = "NavigationDivider";
            Q.PinBottom(navigationDivider.rectTransform, 162 - navigationDivider.rectTransform.rect.height);
            var entries = GameConfig.LobbyNavigationCfg.Rows;
            for (int i = 0; i < entries.Count; i++)
            {
                var button = ButtonAt(page, entries[i].Control, i * 941f / entries.Count, 1511, 941f / entries.Count, 161);
                Q.PinBottom((RectTransform)button.transform, 0);
                RealmArt.Art(button.transform, entries[i].Icon, 44, 29, 68, 68);
                Q.Text(button.transform, "Label", entries[i].Name, 4, 99, 941f / entries.Count - 8, 48, 28, Q.Ink);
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
                var caption = button.transform.Find("Label")?.GetComponent<TMP_Text>();
                if (caption != null) caption.text = entry.Name;
                foreach (var picture in button.GetComponentsInChildren<Image>(true))
                    if (picture.name.StartsWith("nav_", System.StringComparison.Ordinal))
                        picture.sprite = RealmArt.Sprite(entry.Icon);
            }
            return new Bindings
            {
                Cultivation = Find(page, "Cultivation"), Inventory = Find(page, "Inventory"),
                MagicArtifact = Find(page, "MagicArtifact"), CharacterSide = Find(page, "CharacterSide"),
                SectSide = Find(page, "SectSide"), ActivitySide = Find(page, "ActivitySide"),
                WelfareSide = Find(page, "WelfareSide"), QuestGuide = Find(page, "QuestGuide"),
                SecretPortal = Find(page, "SecretPortal"), Equipment = Find(page, "Equipment"),
                Secret = Find(page, "Secret"), Sect = Find(page, "Sect"),
                More = Find(page, "More")
            };
        }

        private static Button Find(Transform root, string name) => root?.Find(name)?.GetComponent<Button>();
        public static Button EnsureSoulJadeShortcut(RectTransform root) => Find(root, "MagicArtifact");

        public static void RefreshCharacterSelection(RectTransform root)
        {
            if (root == null) return;
            var appearance = GameConfig.CharacterAppearanceCfg.Get(PlayerPrefs.GetInt(CharacterPanel.SelectedCharacterKey, 0));
            var displayName = root.Find("ProfileArtwork/PlayerName")?.GetComponent<TMP_Text>();
            if (displayName != null) displayName.text = appearance.Name;

            var hero = root.Find("LobbyHero")?.GetComponent<Image>();
            if (hero != null)
            {
                hero.sprite = RealmArt.Sprite(appearance.LobbyFigure);
                hero.preserveAspect = true;
            }

            var portrait = root.Find("ProfileArtwork/PortraitClip/portrait")?.GetComponent<RawImage>();
            if (portrait == null) return;
            var avatar = RealmArt.Sprite(appearance.LobbyAvatar);
            if (avatar != null)
            {
                portrait.texture = avatar.texture;
                var rect = avatar.rect;
                portrait.uvRect = new Rect(rect.x / avatar.texture.width, rect.y / avatar.texture.height,
                    rect.width / avatar.texture.width, rect.height / avatar.texture.height);
            }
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

