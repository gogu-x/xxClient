using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    /// <summary>Isolated result UI regression check; does not send requests or change player data.</summary>
    public static class BattleResultPageValidation
    {
        public static string Run()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("Enter Play Mode before validating the battle result page.");

            var root = new GameObject("BattleResultValidation", typeof(RectTransform), typeof(Canvas));
            root.hideFlags = HideFlags.HideAndDontSave;
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            root.GetComponent<Canvas>().enabled = false;
            try
            {
                VerifyResult(root.transform, BattleOutcome.AttackerWin, "试炼胜利", 2, 0);
                VerifyResult(root.transform, BattleOutcome.DefenderWin, "试炼未成", 0, 1);
                VerifyResult(root.transform, BattleOutcome.Draw, "势均力敌", 1, 1);
                VerifyDefaultPage(root.transform);
                VerifyRealmMapLayout(root.transform);
                return "PASS: result titles, survivors and callbacks; lower-left navigation, full-height map and independent detail close.";
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void VerifyResult(Transform parent, BattleOutcome outcome, string title,
            int ownSurvivors, int enemySurvivors)
        {
            var result = new BattleFinishedNtf { Outcome = outcome };
            AddUnits(result, BattleTeam.Attacker, ownSurvivors);
            AddUnits(result, BattleTeam.Defender, enemySurvivors);

            int retries = 0, returns = 0;
            var page = BattleResultPage.Show(parent, result, () => retries++, () => returns++);
            RequireText(page, "ResultTitle", title);
            RequireText(page, "OwnLabel", "我方存活");
            RequireText(page, "OwnValue", ownSurvivors.ToString());
            RequireText(page, "EnemyLabel", "敌方存活");
            RequireText(page, "EnemyValue", enemySurvivors.ToString());
            var retry = RequireButton(page, "Retry", "再次挑战");
            var back = RequireButton(page, "BackToLobby", null);
            var backRect = (RectTransform)back.transform;
            Check(backRect.parent != retry.transform.parent && back.GetComponent<MobileBackButtonLayout>() != null &&
                backRect.anchorMin == Vector2.zero && backRect.pivot == Vector2.zero,
                "Result return must use the screen's lower-left navigation area rather than the result card.");
            Check(((RectTransform)retry.transform).anchoredPosition == new Vector2(354f, -322f),
                "The retry action must retain its result-card position.");
            retry.onClick.Invoke();
            Check(retries == 1 && returns == 0, outcome + ": retry must invoke only its own callback.");
            page.SetActive(false);

            var returnPage = BattleResultPage.Show(parent, result, () => retries++, () => returns++);
            RequireButton(returnPage, "BackToLobby", null).onClick.Invoke();
            Check(retries == 1 && returns == 1, outcome + ": return must invoke only its own callback.");
            returnPage.SetActive(false);
        }

        private static void AddUnits(BattleFinishedNtf result, BattleTeam team, int survivors)
        {
            for (int i = 0; i < 2; i++)
                result.Units.Add(new BattleUnitResult
                {
                    InstanceId = "result-validation-" + team + "-" + i,
                    Team = team,
                    Hp = i < survivors ? 50 : 0,
                    MaxHp = 100,
                    Alive = i < survivors,
                });
        }

        private static void VerifyDefaultPage(Transform parent)
        {
            int returns = 0;
            var design = ImmortalV4PageKit.Page(parent, "DefaultPageValidation", "角色", () => returns++, out var page);
            RequireText(page, "Title", "角色");
            var backplate = design.Find("Back").GetComponent<Button>().targetGraphic as Image;
            Check(backplate != null && backplate.sprite != null && backplate.sprite == Resources.Load<Sprite>("UI/JadeBack") &&
                backplate.gameObject.activeInHierarchy, "Default page must use the shared visible back button.");
            RequireButton(page, "Back", null).onClick.Invoke();
            Check(returns == 1, "Default page back callback must remain usable.");
        }

        private static void VerifyRealmMapLayout(Transform parent)
        {
            // The optional map package is referenced by the game runtime; this
            // editor assembly intentionally keeps no direct package dependency.
            var mapType = typeof(RealmMapScreen).GetProperty("Panel").PropertyType;
            var map = (Component)mapType.GetMethod("Show").Invoke(null, new object[] { parent });
            try
            {
                var page = (RectTransform)map.transform;
                var design = (RectTransform)page.Find("RealmMapDesign");
                var fit = design.GetComponent("RealmMapPortraitFit");
                var viewport = (RectTransform)design.Find("MapViewport");
                var back = design.Find("Back").GetComponent<Button>();
                var detail = (RectTransform)design.Find("EntranceDetails");
                var caption = (RectTransform)design.Find("GestureCaption");
                Check(viewport != null && detail != null, "The map layout fixture needs the imported map resources.");
                Check(map.GetComponent<Image>() != null, "Map paper must cover the entire host screen, including outside the safe area.");
                foreach (var size in new[] { new Vector2(900, 1600), new Vector2(1080, 2400), new Vector2(1600, 900) })
                {
                    page.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
                    page.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
                    fit.SendMessage("ApplyLayout", SendMessageOptions.RequireReceiver);
                    map.SendMessage("LateUpdate", SendMessageOptions.RequireReceiver);
                    float safeHeight = page.rect.height * Screen.safeArea.height / Mathf.Max(1, Screen.height);
                    Check(Math.Abs(design.rect.height * design.localScale.y - safeHeight) < .1f,
                        "The map design must fill the current safe height on normal, tall and landscape screens.");
                    Check(viewport.anchorMin == Vector2.zero && viewport.anchorMax == Vector2.one &&
                        Math.Abs(viewport.offsetMin.y - QuietInkUI.BackFooterHeight) < .1f,
                        "The map viewport must stretch with the phone while reserving the navigation footer.");
                    var backRect = (RectTransform)back.transform;
                    Check(backRect.anchorMin == Vector2.zero && backRect.pivot == Vector2.zero &&
                        backRect.anchoredPosition == new Vector2(24f, 20f),
                        "The standalone map's return control must remain in its lower-left footer.");
                    Check(detail.anchorMin.y == 0f && caption.anchorMin.y == 0f &&
                        detail.anchoredPosition.y >= QuietInkUI.BackFooterHeight &&
                        caption.anchoredPosition.y >= QuietInkUI.BackFooterHeight,
                        "Map details and gesture guidance must stay above the return area.");
                }
                int closes = 0;
                mapType.GetEvent("Closed").AddEventHandler(map, (Action)(() => closes++));
                var layout = mapType.GetField("layout", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).GetValue(map);
                var nodes = (Array)layout.GetType().GetField("nodes").GetValue(layout);
                Check(nodes != null && nodes.Length > 0, "The map fixture needs an entrance to test its detail close.");
                mapType.GetMethod("SelectNode").Invoke(map, new[] { nodes.GetValue(0) });
                Check(detail.gameObject.activeSelf, "Selecting a map entrance must open its details.");
                detail.Find("CloseDetails").GetComponent<Button>().onClick.Invoke();
                Check(!detail.gameObject.activeSelf && map.gameObject.activeSelf && closes == 0,
                    "The details cross must close only the details and keep the map open.");
                back.onClick.Invoke();
                Check(!map.gameObject.activeSelf && closes == 1, "The map return button must close the map exactly once.");
            }
            finally { UnityEngine.Object.DestroyImmediate(map.gameObject); }
        }

        private static void RequireText(GameObject page, string name, string expected)
        {
            foreach (var text in page.GetComponentsInChildren<TMP_Text>(true))
                if (text.name == name)
                {
                    Check(text.gameObject.activeInHierarchy && text.text == expected,
                        name + ": expected visible text '" + expected + "', got '" + text.text + "'.");
                    return;
                }
            throw new InvalidOperationException("Missing result text: " + name);
        }

        private static Button RequireButton(GameObject page, string name, string expectedLabel)
        {
            foreach (var button in page.GetComponentsInChildren<Button>(true))
                if (button.name == name)
                {
                    Check(button.gameObject.activeInHierarchy && button.interactable, name + " must be available.");
                    if (expectedLabel != null)
                    {
                        var label = button.GetComponentInChildren<TMP_Text>();
                        Check(label != null && label.text == expectedLabel, name + " has an incorrect label.");
                    }
                    return button;
                }
            throw new InvalidOperationException("Missing result button: " + name);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
