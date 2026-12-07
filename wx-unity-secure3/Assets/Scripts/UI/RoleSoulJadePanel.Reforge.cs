using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Config;
using Q = XiuXian.Core.QuietInkUI;
using XiuXian.Network;

namespace XiuXian.Core
{
    public sealed partial class RoleSoulJadePanel
    {
        private string reforgeTarget, reforgeMessage, pendingBefore;
        private int reforgeIndex = -1, autoGoal, autoRemaining;
        private OwnedJade materialTemplate;
        private GameObject reforgeDialog;
        private Coroutine nextReforge;

        private static string AttributeName(int key) =>
            GameConfig.SoulJadeEffectAffixCfg.Find(key)?.Name ?? BuffValues.AttributeName(key);

        private static void DrawJade(Transform parent, OwnedJade item, float x, float y, float size)
        {
            var frame = Q.Icon(parent, "jade-hex-socket", x, y, size, size);
            StyleJadeSocket(frame, item, false);
            float pad = size * .16f;
            SetJadeIcon(Q.Icon(frame.transform, item.IconKey, pad, pad, size - 2 * pad, size - 2 * pad), OwnedIcon(item));
        }

        private IEnumerable<OwnedJade> Materials()
        {
            for (int i = 0; i < ownedJades.Count; i++)
                if (ownedJades[i].InstanceId != reforgeTarget && System.Array.IndexOf(equipped, i) < 0)
                    yield return ownedJades[i];
        }

        // Only interchangeable copies may be consumed by the same auto-recast run.
        private static bool SameMaterial(OwnedJade a, OwnedJade b) =>
            a != null && b != null && a.ConfigId == b.ConfigId && a.Level == b.Level &&
            a.Affixes.Count == b.Affixes.Count &&
            a.Affixes.Select((v, i) => v.Key == b.Affixes[i].Key && v.Value == b.Affixes[i].Value).All(equal => equal);

        private OwnedJade NextMaterial() => Materials().FirstOrDefault(m => SameMaterial(m, materialTemplate));

        private void CancelReforge()
        {
            if (nextReforge != null) StopCoroutine(nextReforge);
            nextReforge = null;
            autoGoal = autoRemaining = 0;
            pendingBefore = null;
        }

        private void ResetReforge()
        {
            CancelReforge();
            materialTemplate = null;
            reforgeIndex = -1;
            reforgeTarget = reforgeMessage = null;
        }

        private void BuildReforge(OwnedJade target)
        {
            if (reforgeTarget != target.InstanceId)
            {
                ResetReforge();
                reforgeTarget = target.InstanceId;
            }
            bool busy = soulService != null && soulService.IsBusy;
            bool running = autoGoal != 0;
            if (reforgeIndex >= target.Affixes.Count) reforgeIndex = -1;
            var list = Q.Scroll(operationDesign, "ReforgeAffixList", 144, 615, 653, 428, target.Affixes.Count * 102);
            for (int i = 0; i < target.Affixes.Count; i++)
            {
                var affix = target.Affixes[i];
                int index = i;
                bool selected = i == reforgeIndex;
                var row = Q.Button(list, "ReforgeAffix" + i, "", 0, i * 102, 653, 90, () =>
                {
                    reforgeIndex = index;
                    reforgeMessage = null;
                    BuildQuietInkOperation(false);
                }, null);
                row.image.color = selected ? new Color32(42, 88, 73, 251) : DeepJade;
                row.interactable = !busy && !running;
                Q.Panel(row.transform, "SelectionBar", 0, 0, selected ? 6 : 2, 90, selected ? CaptionGold : Q.LineColor);
                Q.Text(row.transform, "Attribute", AttributeName(affix.Key), 28, 4, 350, 82, 32, WorkPaper, TextAlignmentOptions.MidlineLeft);
                string value = GameConfig.SoulJadeEffectAffixCfg.Find(affix.Key) == null ? $"+{affix.Value:0.#}%" : "生效中";
                Q.Text(row.transform, "Value", value, 375, 4, 190, 82, 34, CaptionGold, TextAlignmentOptions.MidlineRight);
                var mark = Q.Panel(row.transform, "SelectionMark", 597, 36, 18, 18, selected ? CaptionGold : WorkMuted);
                mark.rectTransform.Rotate(0, 0, 45);
                if (!selected) Q.Panel(mark.transform, "Hollow", 2, 2, 14, 14, DeepJade);
            }

            var footer = Q.Panel(operationDesign, "ReforgeFooter", 44, 0, 853, 300, DeepJade).rectTransform;
            Q.PinBottom(footer, 134);
            var material = NextMaterial();
            var picker = Q.Button(footer, "ChooseMaterial", "", 20, 15, 813, 85, OpenMaterialPicker, null);
            picker.interactable = !busy && !running;
            picker.image.color = new Color32(226, 235, 218, 255);
            Q.Text(picker.transform, "Caption", "消耗魂玉", 20, 3, 175, 79, 27, Q.Jade, TextAlignmentOptions.MidlineLeft);
            if (material != null) DrawJade(picker.transform, material, 410, 8, 69);
            Q.Text(picker.transform, "Material", material == null ? "选择材料魂玉  ›" : material.Name + " × 1  ›", 477, 3, 311, 79, 30, Q.Ink, TextAlignmentOptions.MidlineRight);
            string hint = reforgeIndex < 0 ? "请选择一条要重铸的属性" : $"仅替换「{AttributeName(target.Affixes[reforgeIndex].Key)}」，其余词条保留";
            if (target.RefineAttributes.Count == 0) hint = "当前服务器未开放单条重铸";
            Q.Text(footer, "ReforgeHint", busy ? soulService.Status : reforgeMessage ?? hint, 21, 108, 811, 64, 24, WorkPaper);
            bool ready = soulService != null && soulService.CanMutate && material != null && reforgeIndex >= 0 && target.RefineAttributes.Count > 0;
            var manual = Q.Button(footer, "ManualReforge", "重铸属性", 20, 181, 397, 96, SendReforge, null, 34);
            manual.image.color = CaptionGold;
            manual.interactable = ready && !running;
            var auto = Q.Button(footer, "AutoReforge", running ? "停止重铸" : "自动重铸", 436, 181, 397, 96, () =>
            {
                if (autoGoal == 0) { OpenGoalPicker(); return; }
                CancelReforge();
                reforgeMessage = "已停止自动重铸";
                BuildQuietInkOperation(false);
            }, null, 34);
            auto.image.color = new Color32(207, 221, 202, 255);
            auto.interactable = ready || running;
        }

        private RectTransform OpenReforgeDialog(string name, string heading, string hint)
        {
            CloseReforgeDialog();
            var shade = Q.Panel(operationView.transform, name, 0, 0, 0, 0, new Color32(8, 36, 34, 175));
            Stretch(shade.rectTransform);
            reforgeDialog = shade.gameObject;
            Bind(shade, CloseReforgeDialog);
            var safe = Q.Design(shade.transform, "SafeArea");
            var card = Q.Panel(safe, "Dialog", 80, 446, 781, 756, new Color32(236, 241, 226, 255));
            // Consume taps on the card separately from the dismissible backdrop.
            Bind(card, () => {});
            Q.Panel(card.transform, "Rule", 0, 0, 781, 4, Q.Gold);
            Q.Text(card.transform, "Title", heading, 34, 20, 562, 70, 39, Q.Ink, TextAlignmentOptions.MidlineLeft);
            Q.Text(card.transform, "Hint", hint, 34, 95, 715, 78, 24, Q.Jade, TextAlignmentOptions.MidlineLeft);
            Q.Button(card.transform, "CloseDialog", "关闭", 623, 22, 128, 66, CloseReforgeDialog, "button_secondary", 26);
            return card.rectTransform;
        }

        private void CloseReforgeDialog()
        {
            if (reforgeDialog == null) return;
            reforgeDialog.SetActive(false);
            Destroy(reforgeDialog);
            reforgeDialog = null;
        }

        private void OpenMaterialPicker()
        {
            var card = OpenReforgeDialog("MaterialDialog", "选择材料魂玉", "每次消耗 1 枚。列表只显示未镶嵌的材料。");
            var groups = new List<List<OwnedJade>>();
            foreach (var jade in Materials())
            {
                var group = groups.Find(g => SameMaterial(g[0], jade));
                if (group == null) groups.Add(new List<OwnedJade> { jade });
                else group.Add(jade);
            }
            if (groups.Count == 0) Q.Text(card, "EmptyMaterials", "暂无可消耗的魂玉", 25, 275, 731, 120, 32, Q.Jade);
            var list = Q.Scroll(card, "Materials", 28, 178, 725, 546, groups.Count * 126);
            for (int i = 0; i < groups.Count; i++)
            {
                var material = groups[i][0];
                var row = Q.Button(list, "Material" + i, "", 0, i * 126, 725, 116, () =>
                {
                    materialTemplate = material;
                    reforgeMessage = null;
                    BuildQuietInkOperation(false);
                }, null);
                row.image.color = SameMaterial(material, materialTemplate) ? new Color32(192, 213, 188, 255) : new Color32(215, 226, 207, 255);
                DrawJade(row.transform, material, 14, 9, 98);
                Q.Text(row.transform, "Name", $"{material.Name}  ·  {material.Level} 级", 128, 5, 448, 54, 30, Q.Ink, TextAlignmentOptions.MidlineLeft);
                Q.Text(row.transform, "Affixes", string.Join("　", material.Affixes.Select(FormatAffix)), 128, 58, 505, 54, 22, Q.Jade, TextAlignmentOptions.MidlineLeft);
                Q.Text(row.transform, "Count", $"× {groups[i].Count}", 574, 6, 126, 51, 26, Q.Jade, TextAlignmentOptions.MidlineRight);
            }
        }

        private void OpenGoalPicker()
        {
            var target = GetSelectedOwned();
            int limit = Mathf.Min(10, Materials().Count(m => SameMaterial(m, materialTemplate)));
            var card = OpenReforgeDialog("AutoSettings", "自动重铸", $"选择目标属性。最多消耗 {limit} 枚{materialTemplate.Name}，命中即停。");
            var retained = new HashSet<int>(target.Affixes.Where((a, i) => i != reforgeIndex).Select(a => a.Key));
            var goals = target.RefineAttributes.Where(key => !retained.Contains(key)).Distinct().ToList();
            var list = Q.Scroll(card, "Goals", 28, 178, 725, 420, goals.Count * 88);
            int selected = 0;
            var start = Q.Button(card, "StartAutoReforge", "开始重铸", 28, 628, 725, 88, () =>
            {
                autoGoal = selected;
                autoRemaining = limit;
                CloseReforgeDialog();
                SendReforge();
            }, "button_primary", 32);
            start.interactable = false;
            Button previous = null;
            for (int i = 0; i < goals.Count; i++)
            {
                int key = goals[i];
                Button choice = null;
                choice = Q.Button(list, "Goal" + key, AttributeName(key), 0, i * 88, 725, 78, () =>
                {
                    if (previous != null) previous.image.color = WorkPaper;
                    selected = key;
                    choice.image.color = CaptionGold;
                    previous = choice;
                    start.interactable = true;
                }, null, 30);
                choice.image.color = WorkPaper;
            }
        }

        private void SendReforge()
        {
            var target = GetSelectedOwned();
            var material = NextMaterial();
            if (target == null || target.InstanceId != reforgeTarget || material == null ||
                reforgeIndex < 0 || reforgeIndex >= target.Affixes.Count || !soulService.CanMutate)
            {
                CancelReforge();
                BuildQuietInkOperation(false);
                return;
            }
            var affix = target.Affixes[reforgeIndex];
            pendingBefore = FormatAffix(affix);
            if (autoGoal != 0) autoRemaining--;
            if (!soulService.Refine(target.InstanceId, affix.Key, material.InstanceId))
            {
                CancelReforge();
                reforgeMessage = soulService.Status;
                BuildQuietInkOperation(false);
            }
        }

        private bool FinishReforge(bool success, string message)
        {
            if (pendingBefore == null) return false;
            var target = GetSelectedOwned();
            var before = pendingBefore;
            pendingBefore = null;
            if (!success || target == null || target.InstanceId != reforgeTarget ||
                reforgeIndex < 0 || reforgeIndex >= target.Affixes.Count)
            {
                CancelReforge();
                reforgeMessage = message;
            }
            else
            {
                var after = target.Affixes[reforgeIndex];
                reforgeMessage = $"{before}  →  {FormatAffix(after)}";
                if (autoGoal != 0 && after.Key == autoGoal) reforgeMessage = "已命中目标　" + reforgeMessage;
                else if (autoGoal != 0 && autoRemaining > 0 && NextMaterial() != null)
                {
                    nextReforge = StartCoroutine(ContinueReforge());
                    BuildQuietInkOperation(false);
                    return true;
                }
                CancelReforge();
            }
            BuildQuietInkOperation(false);
            return true;
        }

        private IEnumerator ContinueReforge()
        {
            yield return new WaitForSecondsRealtime(.55f);
            nextReforge = null;
            SendReforge();
        }
    }
}
