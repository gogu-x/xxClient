using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed class BattleResultPage : MonoBehaviour
    {
        private RectTransform _card;

        public static GameObject Show(Transform parent, global::BattleFinishedNtf result, UnityAction retry, UnityAction back,
            string actionLabel = "再次挑战")
        {
            var overlay = Q.Rect(parent, "BattleResult", 0, 0, 0, 0);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color = new Color32(10, 19, 22, 170);
            var page = overlay.gameObject.AddComponent<BattleResultPage>();
            var card = Q.Rect(overlay, "ResultPanel", 0, 0, 720, 430);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
            page._card = card;
            card.gameObject.AddComponent<Image>().color = new Color32(23, 37, 37, 248);
            var gold = new Color32(218, 183, 115, 255);
            var pale = new Color32(238, 233, 212, 255);
            var muted = new Color32(173, 189, 177, 255);
            string title = result?.Outcome switch
            {
                global::BattleOutcome.AttackerWin => "试炼胜利",
                global::BattleOutcome.DefenderWin => "试炼未成",
                global::BattleOutcome.Draw => "势均力敌",
                _ => "战斗结束"
            };
            var accent = result?.Outcome == global::BattleOutcome.DefenderWin ? new Color32(229, 145, 115, 255) : gold;
            var edge = Q.Divider(card, 0, 0, 720);
            edge.color = accent;
            edge.rectTransform.sizeDelta = new Vector2(720, 5);
            Q.Text(card, "ResultTitle", title, 44, 34, 632, 90, 62, accent, TextAlignmentOptions.Left);
            Q.Divider(card, 44, 139, 632).color = new Color32(88, 101, 91, 255);

            int own = 0, enemy = 0;
            if (result != null)
                foreach (var unit in result.Units)
                    if (unit.Hp > 0)
                    {
                        if (unit.Team == global::BattleTeam.Attacker) own++;
                        else if (unit.Team == global::BattleTeam.Defender) enemy++;
                    }
            Q.Text(card, "OwnLabel", "我方存活", 45, 167, 265, 42, 28, muted, TextAlignmentOptions.Left);
            Q.Text(card, "EnemyLabel", "敌方存活", 369, 167, 265, 42, 28, muted, TextAlignmentOptions.Left);
            Q.Text(card, "OwnValue", result == null ? "—" : own.ToString(), 45, 211, 264, 68, 54, pale, TextAlignmentOptions.Left);
            Q.Text(card, "EnemyValue", result == null ? "—" : enemy.ToString(), 369, 211, 264, 68, 54, pale, TextAlignmentOptions.Left);

            void Close(UnityAction next)
            {
                if (!page.gameObject.activeSelf) return;
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
                next?.Invoke();
            }
            var navigation = Q.Design(overlay, "ResultNavigation", fullHeight: true);
            var leave = Q.Button(navigation, "BackToLobby", "返回大厅", 0, 0, 160, 104, () => Close(back), null, 30);
            Q.StyleBackButton(leave);
            var challenge = Q.Button(card, "Retry", actionLabel, 354, 322, 322, 70, () => Close(retry), null, 30);
            challenge.image.color = gold;
            challenge.GetComponentInChildren<TMP_Text>().color = new Color32(23, 37, 37, 255);
            page.LateUpdate();
            return overlay.gameObject;
        }

        private void LateUpdate()
        {
            if (_card == null || Screen.width == 0 || Screen.height == 0) return;
            var host = (RectTransform)transform;
            Rect safe = Screen.safeArea;
            float w = host.rect.width * safe.width / Screen.width;
            float h = host.rect.height * safe.height / Screen.height;
            _card.localScale = Vector3.one * Mathf.Max(.01f, Mathf.Min(w * .88f / 720f, h * .74f / 430f));
            _card.anchoredPosition = new Vector2(
                (safe.center.x / Screen.width - .5f) * host.rect.width,
                (safe.center.y / Screen.height - .5f) * host.rect.height);
        }
    }
}
