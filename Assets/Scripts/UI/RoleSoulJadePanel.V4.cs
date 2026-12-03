using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class RoleSoulJadePanel
    {
        private TMP_Text inventoryTitle, selectedSocketLabel;
        private RectTransform socketRing;

        private void BuildQuietInkSoulJadePage()
        {
            design = Q.Page(transform, "SoulJadeArtDirectionPage", null, Close, out page, Q.MistBackground);
            SoulJadeTab(design, "SocketTab", "镶嵌", 55, 22, 277, true, CloseOperationView);
            refineButton = SoulJadeTab(design, "RefineTab", "洗练", 332, 22, 277, false, ShowRefineView);
            refineLabel = refineButton.GetComponentInChildren<TMP_Text>();
            upgradeButton = SoulJadeTab(design, "UpgradeTab", "升级", 609, 22, 277, false, ShowUpgradeView);
            upgradeLabel = upgradeButton.GetComponentInChildren<TMP_Text>();

            socketRing = Q.Rect(design, "SocketPanel", 42, 139, 478, 478);
            BuildJadeRing(socketRing);
            selectedSocketLabel = Q.Text(design, "SelectedSocket", "", 548, 152, 338, 48, 29, Q.Jade, TextAlignmentOptions.MidlineLeft);
            detailName = Q.Text(design, "SelectedJadeName", "", 548, 216, 338, 78, 43, Q.Ink, TextAlignmentOptions.MidlineLeft);
            detailRarity = Q.Text(design, "SelectedJadeRarity", "", 548, 299, 338, 50, 29, Q.Jade, TextAlignmentOptions.MidlineLeft);
            detailEffect = Q.Text(design, "SelectedJadeAffixes", "", 548, 363, 338, 241, 30, Q.Ink, TextAlignmentOptions.TopLeft);

            inventoryTitle = Q.Text(design, "InventoryTitle", "魂玉库", 55, 650, 340, 64, 38, Q.Ink, TextAlignmentOptions.MidlineLeft);
            BuildInventory();
            SetTopRect("OwnedJadeCount", 703, 682, 366, 64);
            ownedCountLabel.fontSize = 29;
            ownedCountLabel.alignment = TextAlignmentOptions.MidlineRight;
            SetTopRect("OwnedJadeViewport", 470.5f, 735, 831, 484);
            Q.StretchHeight(inventoryScroll.viewport, 734, Q.BackFooterHeight + 64);
            ConfigureInventoryGrid();

            serverStatusLabel = Q.Text(design, "ServerState", "", 55, 0, 831, 54, 26, Q.Muted);
            Q.PinBottom(serverStatusLabel.rectTransform, Q.BackFooterHeight);
            removeButton = Q.Button(design, "RemoveJade", "卸下", 232, 0, 280, 88, RemoveSelected, "button_secondary", 34);
            Q.PinBottom((RectTransform)removeButton.transform, 28);
            equipButton = Q.Button(design, "ReplaceJade", "镶嵌", 542, 0, 344, 88, EquipSelected, "button_primary", 36);
            Q.PinBottom((RectTransform)equipButton.transform, 28);
            equipLabel = equipButton.GetComponentInChildren<TMP_Text>();
        }

        private static Button SoulJadeTab(Transform parent, string name, string label, float x, float y,
            float width, bool selected, UnityEngine.Events.UnityAction action)
        {
            var button = Q.Tab(parent, name, label, x, y, width, selected, action);
            var text = button.GetComponentInChildren<TMP_Text>();
            text.enableAutoSizing = false;
            text.fontSize = 39;
            return button;
        }

        private void BuildQuietInkOperation(bool upgrade)
        {
            if (operationView != null) { operationView.SetActive(false); Destroy(operationView); }
            var owned = GetSelectedOwned();
            if (owned == null) return;
            operationIsUpgrade = upgrade;
            operationDesign = Q.ScenicPage(page.transform, upgrade ? "SoulJadeUpgradePage" : "SoulJadeRefinePage",
                upgrade ? "魂玉升级" : "魂玉洗练", CloseOperationView, out operationView,
                "scene-jade", 520, 150, 0, true);
            var summary = CompactInfoCard.Create(operationDesign, "OperationSummary", 55, 174, 831, 154).rectTransform;
            var icon = Q.Icon(summary, "jade_comma", 33, 22, 108, 108);
            SetJadeIcon(icon, OwnedIcon(owned));
            Q.Text(summary, "OperationJadeName", owned.Name, 170, 23, 620, 46, 32, Q.Ink, TextAlignmentOptions.Left);
            Q.Text(summary, "OperationCurrentLevel", "当前等级  " + owned.Level + " / " + owned.MaxLevel,
                170, 84, 620, 34, 25, Q.Jade, TextAlignmentOptions.Left);
            const float actionsHeight = 462f;
            const float actionsBottom = Q.BackFooterHeight + 16f;
            var details = CompactInfoCard.Create(operationDesign, "OperationDetails", 55, 362, 831, 324).rectTransform;
            Q.StretchHeight(details, 362, actionsBottom + actionsHeight + 24);
            Q.Text(details, "OperationHeading", "当前词条", 33, 24, 765, 42, 29, Q.Ink, TextAlignmentOptions.Left);
            Q.Divider(details, 33, 80, 765);
            var affixes = Q.Scroll(details, "OperationAffixViewport", 36, 101, 759, 199, Mathf.Max(199, owned.Affixes.Count * 49));
            Q.StretchHeight((RectTransform)affixes.parent, 101, 24);
            for (int i = 0; i < owned.Affixes.Count; i++)
            {
                Q.Text(affixes, "CurrentAffix" + i, FormatAffix(owned.Affixes[i]), 0, i * 49, 759, 38, 27,
                    Q.Ink, TextAlignmentOptions.Left);
            }
            var actions = Q.Rect(operationDesign, "OperationActions", 0, 0, 941, actionsHeight);
            Q.PinBottom(actions, actionsBottom);
            long essence = soulService != null && soulService.Data != null ? soulService.Data.Essence : 0;
            long cost = upgrade ? owned.UpgradeCost : owned.RefineCost;
            bool atMax = upgrade && owned.Level >= owned.MaxLevel;
            bool ready = soulService != null && soulService.CanMutate;
            Q.Text(actions, "OperationRule", upgrade ? "提升魂玉等级，增强当前词条" : "重新生成词条，替换当前属性",
                110, 0, 721, 40, 25, Q.Muted);
            Q.Icon(actions, "essence", 255, 55, 48, 48);
            Q.Text(actions, "EssenceBalance", "玉髓  " + essence.ToString("N0"), 318, 60, 405, 42, 28, Q.Jade, TextAlignmentOptions.Left);
            Q.Text(actions, "OperationCost", atMax ? "已达最高等级" : "消耗玉髓  " + cost.ToString("N0"),
                110, 114, 721, 38, 24, essence >= cost ? Q.Muted : Q.Cinnabar);
            string actionLabel = soulService != null && soulService.IsBusy ? "处理中…" : atMax ? "已满级" :
                essence < cost ? "玉髓不足" : upgrade ? "确认升级" : "确认洗练";
            var confirm = Q.Button(actions, "ConfirmSoulJadeOperation", actionLabel, 230, 192, 481, 82,
                ConfirmSoulJadeOperation, "button_primary", 29);
            confirm.interactable = ready && !atMax && essence >= cost;
            Q.Text(actions, "OperationStatus", soulService != null ? soulService.Status : "请先同步魂玉",
                100, 302, 741, 78, 24, Q.Muted);
            var refresh = Q.Button(actions, "RefreshOperation", "刷新", 365, 402, 211, 60,
                ReloadSoulJades, "button_secondary", 24);
            refresh.interactable = soulService != null && !soulService.IsBusy;
            operationView.transform.SetAsLastSibling();
        }
    }
}
