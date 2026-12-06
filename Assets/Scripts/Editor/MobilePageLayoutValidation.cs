using System;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.EditorTools
{
    /// <summary>Hidden layout fixtures only; never opens live pages or sends account/game requests.</summary>
    public static class MobilePageLayoutValidation
    {
        private const float Tolerance = .2f;

        public static string Run()
        {
            Check(Screen.width > 0 && Screen.height > 0, "A nonempty Game view is required for safe-area coordinates.");
            var root = new GameObject("MobilePageLayoutValidation", typeof(RectTransform), typeof(Canvas));
            root.hideFlags = HideFlags.HideAndDontSave;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.enabled = false;
            try
            {
                Canvas.ForceUpdateCanvases();
                var canvasRect = (RectTransform)root.transform;
                canvasRect.sizeDelta = new Vector2(Screen.width, Screen.height);
                canvasRect.position = new Vector3(Screen.width * .5f, Screen.height * .5f, 0);
                var host = Q.Rect(root.transform, "SimulatedDevice", 0, 0, 900, 1600);
                host.anchorMin = host.anchorMax = host.pivot = new Vector2(.5f, .5f);
                host.anchoredPosition = Vector2.zero;
                ResizeHost(host, canvasRect, new Vector2(900, 1600));

                int pageReturns = 0, dialogReturns = 0;
                var pageDesign = Q.Page(host, "IsolatedPage", "布局验证", () => pageReturns++, out var page);
                var dialog = Q.Design(host, "IsolatedDialog");
                var dialogBack = Q.BackButton(dialog, "DialogBack", 390, 1093, () => dialogReturns++);
                var pageBack = pageDesign.Find("Back").GetComponent<Button>();

                var lobbyHost = Fill(host, "IsolatedLobby");
                var lobbyBindings = LobbyReferenceView.Build(lobbyHost);
                var lobby = (RectTransform)lobbyHost.Find(LobbyReferenceView.MarkerName);
                Check(lobbyBindings.QuestGuide != null && lobbyBindings.Cultivation != null,
                    "Lobby bindings must still resolve after docking controls.");
                var seal = lobby.Find("ProfileArtwork/gate-seal").GetComponent<Image>();
                var resolveAvatar = typeof(LobbyReferenceView).GetMethod("ResolveAvatar",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Check(resolveAvatar != null && resolveAvatar.Invoke(null, new object[] { "" }) == null,
                    "A new profile shows the mountain seal until an appearance is selected.");
                foreach (var pair in new[] { ("lobby-avatar-male", "portrait-sage"), ("lobby-avatar-female", "portrait-fairy") })
                {
                    var art = Q.Sprite(pair.Item2);
                    Check(art != null && (Sprite)resolveAvatar.Invoke(null, new object[] { pair.Item1 }) == art,
                        "Saved lobby avatars must resolve to the current character portraits.");
                }
                var lobbyLabel = lobby.Find("ProfileArtwork/PlayerName").GetComponent<TMP_Text>();
                float originalFontSize = lobbyLabel.fontSize;

                var pickerHost = Fill(host, "IsolatedServerPicker");
                pickerHost.gameObject.SetActive(false);
                var picker = pickerHost.gameObject.AddComponent<ServerPickerPopup>();
                var servers = new ServerInfo[8];
                for (int i = 0; i < servers.Length; i++) servers[i] = new ServerInfo(i + 1, "布局验证区 " + (i + 1));
                picker.SetServers(servers);
                // Build is pure presentation. Calling Show would consult the live UIManager selection.
                var build = typeof(ServerPickerPopup).GetMethod("Build", BindingFlags.Instance | BindingFlags.NonPublic);
                Check(build != null, "Server picker presentation builder was not found.");
                build.Invoke(picker, null);
                // Its Awake only hides a new popup; activating twice also works when Awake was deferred.
                pickerHost.gameObject.SetActive(true);
                if (!pickerHost.gameObject.activeSelf) pickerHost.gameObject.SetActive(true);
                var pickerDesign = (RectTransform)pickerHost.Find("ServerPickerQuietInkV2");
                var serverScroll = pickerDesign.Find("panel/Servers").GetComponent<ScrollRect>();
                var confirm = pickerDesign.Find("panel/Confirm").GetComponent<Button>();
                Check(serverScroll.content.childCount == servers.Length, "The list must contain all isolated server cards.");
                Check(!confirm.interactable, "The fixture must not implicitly select a live account's server.");

                var sizes = new[]
                {
                    new Vector2(900, 1600), new Vector2(1080, 2340), new Vector2(1080, 2400),
                    new Vector2(1600, 900), new Vector2(900, 1600)
                };
                float originalListHeight = 0, originalDesignHeight = 0;
                for (int i = 0; i < sizes.Length; i++)
                {
                    ResizeHost(host, canvasRect, sizes[i]);
                    foreach (var layout in host.GetComponentsInChildren<LobbyPortraitLayout>(true)) layout.ApplyLayout();
                    foreach (var back in host.GetComponentsInChildren<MobileBackButtonLayout>(true)) back.ApplyLayout();

                    VerifyFullHeight(pageDesign, (RectTransform)page.transform, Q.PageTopPadding);
                    VerifyFullHeight(lobby, lobbyHost, 150f);
                    VerifyFullHeight(pickerDesign, pickerHost);
                    Near(dialog.rect.height, Q.Height, "Default dialogs must keep the authored height.");
                    var dialogBounds = Bounds(dialog, host);
                    var safe = SafeBounds(host);
                    Check(dialogBounds.yMin >= safe.yMin - Tolerance && dialogBounds.yMax <= safe.yMax + Tolerance,
                        "A fixed dialog must fit inside the safe area.");
                    Near(dialogBounds.center.y, safe.center.y, "A fixed dialog must remain vertically centered.");
                    VerifyCover(page.transform.Find("bg-paper").GetComponent<Image>(), (RectTransform)page.transform);
                    VerifyCover(lobbyHost.Find("lobby-background").GetComponent<Image>(), lobbyHost);
                    VerifyBack(pageBack, (RectTransform)page.transform, pageDesign.localScale.x);
                    VerifyBack(dialogBack, host, dialog.localScale.x);
                    VerifyLobby(lobby, lobbyHost);
                    VerifyServerList(pickerDesign, serverScroll, (RectTransform)confirm.transform);
                    Near(seal.rectTransform.rect.width, 63, "The mountain seal must keep its authored width.");
                    Check(seal.preserveAspect && seal.sprite != null, "The mountain seal must remain legible.");
                    Near(lobbyLabel.fontSize, originalFontSize, "Adapting height must not resize text.");

                    if (i == 0)
                    {
                        originalListHeight = serverScroll.viewport.rect.height;
                        originalDesignHeight = pageDesign.rect.height;
                    }
                    else if (i == 2)
                    {
                        Near(serverScroll.viewport.rect.height, originalListHeight, "A taller screen must keep the picker compact.");
                    }
                    else if (i == sizes.Length - 1)
                    {
                        Near(serverScroll.viewport.rect.height, originalListHeight, "Rotating back must restore the list bounds.");
                        Near(pageDesign.rect.height, originalDesignHeight, "Repeated resizing must not accumulate height offsets.");
                    }
                }

                // Reapplying visual style must not duplicate or erase the caller's navigation callback.
                Q.StyleBackButton(pageBack);
                Q.StyleBackButton(dialogBack);
                pageBack.onClick.Invoke();
                dialogBack.onClick.Invoke();
                Check(pageReturns == 1 && dialogReturns == 1, "Navigation callbacks must survive layout/style updates exactly once.");
                pickerDesign.Find("panel/Close").GetComponent<Button>().onClick.Invoke();
                Check(!pickerHost.gameObject.activeSelf, "The isolated picker return button must still close its own popup.");
                VerifyLegacyLobbyMigration(host);
                Check(!canvas.enabled, "Layout validation must never expose its fixture canvas.");
                return "PASS: 16:9, 19.5:9, 20:9 and landscape round-trip; safe-height pages, centered dialogs, full backgrounds, lower-left callbacks, lobby docking, expanding server lists and saved-lobby migration.";
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static RectTransform Fill(Transform parent, string name)
        {
            var rect = Q.Rect(parent, name, 0, 0, 0, 0);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void VerifyLegacyLobbyMigration(RectTransform host)
        {
            var ensure = typeof(MainPanel).GetMethod("EnsureReferenceLobby", BindingFlags.Instance | BindingFlags.NonPublic);
            var binding = typeof(MainPanel).GetField("characterSideButton", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(ensure != null && binding != null, "The lobby migration entry point and binding must be available.");
            foreach (bool oldFullHeight in new[] { false, true })
            {
                var oldPage = Fill(host, "SavedLobbyFixture");
                oldPage.gameObject.SetActive(false);
                try
                {
                    var main = oldPage.gameObject.AddComponent<MainPanel>();
                    main.enabled = false; // Never run OnEnable: it binds real features and attaches the battle bubble.
                    var oldDesign = Q.Design(oldPage, LobbyReferenceView.MarkerName, fullHeight: oldFullHeight);
                    Q.Art(oldDesign, "lobby-background", 0, 0, Q.Width, Q.Height);
                    ensure.Invoke(main, null);
                    var current = oldPage.Find(LobbyReferenceView.MarkerName) as RectTransform;
                    Check(current != null && current != oldDesign && current.GetComponent<LobbyPortraitLayout>().FullHeight,
                        "Saved fixed-height or missing-background lobbies must be rebuilt before reuse.");
                    Check(oldPage.Find("lobby-background")?.GetComponent<Image>() != null,
                        "Migrated lobby background must belong to the full-screen page.");
                    var character = current.Find("CharacterSide").GetComponent<Button>();
                    Check(binding.GetValue(main) == character,
                        "Migration must immediately replace serialized button references with the rebuilt controls.");
                    Check(oldDesign == null || !oldDesign.gameObject.activeSelf,
                        "The retired saved composition must be hidden while its deferred destruction is pending.");
                    ensure.Invoke(main, null);
                    Check(oldPage.Find(LobbyReferenceView.MarkerName) == current && binding.GetValue(main) == character,
                        "A current full-height lobby must be reused without replacing controls on every activation.");
                    Check(oldPage.GetComponent<LobbyBattleBubble>() == null && oldPage.GetComponent<LobbyFeaturePanel>() == null,
                        "The migration fixture must not run MainPanel's live OnEnable flow.");
                }
                finally { UnityEngine.Object.DestroyImmediate(oldPage.gameObject); }
            }
        }

        private static void ResizeHost(RectTransform host, RectTransform canvas, Vector2 size)
        {
            host.sizeDelta = size;
            // This hidden mapping lets screen-space safe-area conversion operate on each logical
            // device size without changing the Game view or the player's actual screen settings.
            host.localScale = new Vector3(canvas.rect.width / size.x, canvas.rect.height / size.y, 1);
            host.ForceUpdateRectTransforms();
        }

        private static Rect SafeBounds(RectTransform parent)
        {
            Rect screen = Screen.safeArea, rect = parent.rect;
            return Rect.MinMaxRect(rect.xMin + rect.width * screen.xMin / Screen.width,
                rect.yMin + rect.height * screen.yMin / Screen.height,
                rect.xMin + rect.width * screen.xMax / Screen.width,
                rect.yMin + rect.height * screen.yMax / Screen.height);
        }

        private static Rect Bounds(RectTransform child, RectTransform parent)
        {
            var corners = new Vector3[4];
            child.GetWorldCorners(corners);
            Vector3 min = parent.InverseTransformPoint(corners[0]);
            Vector3 max = parent.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void VerifyFullHeight(RectTransform design, RectTransform parent, float topPadding = 0f)
        {
            Check(design.GetComponent<LobbyPortraitLayout>().FullHeight, "Full pages must opt into height adaptation.");
            Rect bounds = Bounds(design, parent), safe = SafeBounds(parent);
            Near(bounds.yMin, safe.yMin, "Full pages must meet the bottom safe edge.");
            Near(bounds.yMax, safe.yMax - topPadding * design.localScale.y, "Page content must respect its safe-area top padding.");
            Check(bounds.xMin >= safe.xMin - Tolerance && bounds.xMax <= safe.xMax + Tolerance,
                "Full pages must fit inside horizontal safe edges.");
            Near(design.localScale.x, design.localScale.y, "Design scaling must remain uniform.", .0001f);
        }

        private static void VerifyCover(Image image, RectTransform parent)
        {
            Check(image != null && image.sprite != null, "Background resources must be available.");
            var fit = image.GetComponent<AspectRatioFitter>();
            Check(fit != null && fit.aspectMode == AspectRatioFitter.AspectMode.EnvelopeParent,
                "Backgrounds must cover the full page using their original aspect ratio.");
            Rect bounds = Bounds(image.rectTransform, parent), page = parent.rect;
            Check(bounds.xMin <= page.xMin + Tolerance && bounds.xMax >= page.xMax - Tolerance &&
                bounds.yMin <= page.yMin + Tolerance && bounds.yMax >= page.yMax - Tolerance,
                "Background coverage must leave no blank edge after resizing.");
            Near(image.rectTransform.rect.width / image.rectTransform.rect.height,
                image.sprite.rect.width / image.sprite.rect.height, "Background images must not be stretched out of proportion.", .001f);
            Check(!image.raycastTarget, "Decorative backgrounds must not intercept page controls.");
        }

        private static void VerifyBack(Button button, RectTransform page, float scale, string spritePath = "UI/JadeBack")
        {
            var rect = (RectTransform)button.transform;
            Rect bounds = Bounds(rect, page), safe = SafeBounds(page);
            Near(bounds.xMin, safe.xMin + 24 * scale, "Return must stay at the safe area's left inset.");
            Near(bounds.yMin, safe.yMin + 20 * scale, "Return must stay at the safe area's bottom inset.");
            Near(rect.rect.width, 160, "Return must retain its touch target width.");
            Near(rect.rect.height, 104, "Return must retain its touch target height.");
            Check(button.GetComponent<MobileBackButtonLayout>() != null && button.GetComponent<Image>().raycastTarget,
                "The docked return control must remain clickable.");
            var plate = button.targetGraphic as Image;
            Check(plate != null && plate.transform.parent == rect && !plate.raycastTarget,
                "The visible return art must sit inside the touch target.");
            Near(plate.rectTransform.rect.width, 112, "Compact return art width.");
            Near(plate.rectTransform.rect.height, 72, "Compact return art height.");
            var colors = button.colors;
            Check(button.targetGraphic == plate && plate.sprite != null && plate.color.a == 1f &&
                plate.sprite == Resources.Load<Sprite>(spritePath) && plate.preserveAspect &&
                colors.normalColor.a == 1f && colors.highlightedColor.a == 1f && colors.pressedColor.a == 1f &&
                colors.selectedColor.a == 1f && colors.disabledColor.a == 1f,
                "The return button must keep a solid center in every interaction state.");
        }

        private static void VerifyLobby(RectTransform design, RectTransform page)
        {
            Check(design.Find("NavigationBackground") == null && design.Find("NavigationDivider") == null &&
                design.Find("gate-navigation-shade") == null,
                "Lobby navigation should overlay the scenery.");
            var quest = Bounds((RectTransform)design.Find("QuestCard"), design);
            Check(design.Find("MagicArtifact") == null, "Soul jade belongs on the character page.");
            string[] names = { "CharacterSide", "Cultivation", "Secret", "Sect", "Inventory" };
            float previousRight = design.rect.xMin;
            foreach (string name in names)
            {
                var bounds = Bounds((RectTransform)design.Find(name), design);
                Near(bounds.yMin, design.rect.yMin, "Navigation must meet the bottom safe edge.");
                Check(bounds.yMax <= quest.yMin + Tolerance && bounds.xMin >= previousRight - Tolerance,
                    "Lobby navigation hit targets must not overlap each other or the quest card.");
                previousRight = bounds.xMax;
            }
            var hit = Bounds((RectTransform)design.Find("QuestGuide"), design);
            var gateHit = Bounds((RectTransform)design.Find("QuestBanner"), design);
            Near(hit.xMax, gateHit.xMin, "The guide and realm entry must have adjacent hit targets.");
            Near(gateHit.xMax, quest.xMax, "The gate hit target must reach the end of its banner.");
            Near(hit.yMin, quest.yMin, "Quest hit target must move with its card.");
            Near(hit.yMax, quest.yMax, "Quest hit target must retain the card height.");
            foreach (string name in new[] { "QuestTitle", "QuestHint" })
            {
                Rect text = Bounds((RectTransform)design.Find(name), design);
                Check(text.yMin >= quest.yMin && text.yMax <= quest.yMax,
                    "Quest labels must remain inside their docked card.");
            }
            Near(Bounds((RectTransform)design.Find("ProfileArtwork"), page).yMax,
                SafeBounds(page).yMax - 150f * design.localScale.y, "The profile must sit 150 units below the safe top edge.");
        }

        private static void VerifyServerList(RectTransform design, ScrollRect scroll, RectTransform confirm)
        {
            Rect viewport = Bounds(scroll.viewport, design), action = Bounds(confirm, design);
            Rect panel = Bounds((RectTransform)confirm.parent, design);
            Near(panel.center.y, design.rect.center.y, "Server picker must stay centered.");
            Near(panel.yMax - viewport.yMax, 174, "Server list must start below the filters.");
            Near(viewport.yMin - action.yMax, 12, "Server list must stop above the confirmation button.");
            Check(viewport.height <= 6 * ServerListItem.RowStride + Tolerance, "Server picker must cap visible rows.");
            Check(viewport.height > 0 && scroll.viewport.GetComponent<RectMask2D>() != null &&
                scroll.vertical && !scroll.horizontal, "The expanded list must retain clipping and vertical scrolling.");
        }

        private static void Near(float actual, float expected, string message, float tolerance = Tolerance)
        {
            Check(Math.Abs(actual - expected) <= tolerance, message + " Expected " + expected + ", got " + actual + ".");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
