using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class RoleSoulJadePanel
    {
        private readonly TMP_Text[] emptySlotLabels = new TMP_Text[6];

        private void BuildQuietInkSoulJadePage()
        {
            design = Q.Page(transform, "SoulJadeArtDirectionPage", "魂玉", Close, out page);
            serverStatusLabel = Q.Text(design, "ServerState", "登录后同步魂玉", 64, 101, 655, 92, 32, Q.Ink);
            syncButton = Q.Button(design, "RefreshSoulJades", "刷新", 735, 113, 150, 66, ReloadSoulJades, "button_secondary", 36);
            SoulJadeTab(design, "SocketTab", "镶嵌", 100, 193, 247, true, CloseOperationView);
            refineButton = SoulJadeTab(design, "RefineTab", "洗练", 347, 193, 247, false, ShowRefineView);
            refineLabel = refineButton.GetComponentInChildren<TMP_Text>();
            upgradeButton = SoulJadeTab(design, "UpgradeTab", "升级", 594, 193, 247, false, ShowUpgradeView);
            upgradeLabel = upgradeButton.GetComponentInChildren<TMP_Text>();
            Q.Divider(design, 55, 270, 831);

            var ring = Q.Art(design, "soul_ring", 224, 275, 492, 492, true);
            ring.name = "SoulJadeRing";
            ring.color = ring.sprite != null ? Color.white : Color.clear;
            Vector2[] centers = {
                new Vector2(470,343), new Vector2(245,410), new Vector2(695,410),
                new Vector2(245,610), new Vector2(695,610), new Vector2(470,710)
            };
            for (int i = 0; i < slotButtons.Length; i++)
            {
                int index = i;
                var p = centers[i];
                var button = Q.Button(design, "Socket_" + i, "", p.x - 58, p.y - 58, 116, 116,
                    () => SelectSlot(index), "souljade_socket");
                slotButtons[i] = button;
                slotIcons[i] = Q.Icon(button.transform, "jade_comma", 7, 7, 102, 102);
                slotIcons[i].name = "EquippedJade_" + i;
                SetJadeIcon(slotIcons[i], null);
                slotOutlines[i] = button.gameObject.AddComponent<Outline>();
                slotOutlines[i].effectDistance = new Vector2(1.5f, -1.5f);
                slotOutlines[i].enabled = false;
                emptySlotLabels[i] = Q.Text(button.transform, "EmptySocket", "＋", 0, 21, 116, 74, 33, Q.Ink);
            }

            var inventoryPanel = CompactInfoCard.Create(design, "SoulInventoryPanel", 50, 835, 841, 604);
            Q.StretchHeight(inventoryPanel.rectTransform, 835, Q.BackFooterHeight + 176);
            Q.Text(design, "InventoryTitle", "魂玉列表", 82, 841, 350, 66, 40, Q.Ink, TextAlignmentOptions.MidlineLeft);
            BuildInventory();
            SetTopRect("OwnedJadeCount", 670, 874, 380, 64);
            ownedCountLabel.fontSize = 35;
            ownedCountLabel.color = Q.Ink;
            ownedCountLabel.alignment = TextAlignmentOptions.MidlineRight;
            Q.Divider(design, 82, 907, 777);

            detailName = Q.Text(design, "SelectedJadeName", "", 83, 924, 385, 65, 39, Q.Ink, TextAlignmentOptions.MidlineLeft);
            detailName.enableWordWrapping = false;
            detailRarity = Q.Text(design, "SelectedJadeRarity", "", 83, 991, 392, 65, 33, Q.Jade, TextAlignmentOptions.MidlineLeft);
            detailRarity.enableWordWrapping = false;
            detailEffect = Q.Text(design, "SelectedJadeAffixes", "", 485, 923, 375, 202, 34, Q.Ink, TextAlignmentOptions.TopLeft);
            detailEffect.enableWordWrapping = false;
            SetTopRect("OwnedJadeViewport", 470, 1196, 797, 484);
            Q.StretchHeight(inventoryScroll.viewport, 1132, Q.BackFooterHeight + 194);
            ConfigureInventoryGrid();

            equipButton = Q.Button(design, "ReplaceJade", "镶嵌", 80, 1454, 376, 96, EquipSelected, "button_primary", 40);
            Q.PinBottom((RectTransform)equipButton.transform, Q.BackFooterHeight + 66);
            equipLabel = equipButton.GetComponentInChildren<TMP_Text>();
            removeButton = Q.Button(design, "RemoveJade", "卸下", 485, 1454, 376, 96, RemoveSelected, "button_secondary", 40);
            Q.PinBottom((RectTransform)removeButton.transform, Q.BackFooterHeight + 66);
            var hint = Q.Text(design, "InventoryScrollHint", "通用槽位 · 同一魂玉只能镶嵌一次", 65, 1554, 811, 52, 33, Q.Ink);
            Q.PinBottom(hint.rectTransform, Q.BackFooterHeight + 8);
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
            operationDesign = Q.Page(page.transform, upgrade ? "SoulJadeUpgradePage" : "SoulJadeRefinePage",
                upgrade ? "魂玉升级" : "魂玉洗练", CloseOperationView, out operationView);
            var summary = CompactInfoCard.Create(operationDesign, "OperationSummary", 55, 174, 831, 154).rectTransform;
            var icon = Q.Icon(summary, "jade_comma", 33, 22, 108, 108);
            SetJadeIcon(icon, OwnedIcon(owned));
            Q.Text(summary, "OperationJadeName", owned.Name, 170, 11, 620, 70, 40, Q.Ink, TextAlignmentOptions.Left);
            Q.Text(summary, "OperationCurrentLevel", "当前等级  " + owned.Level + " / " + owned.MaxLevel,
                170, 81, 620, 57, 34, Q.Jade, TextAlignmentOptions.Left);
            const float actionsHeight = 462f;
            const float actionsBottom = Q.BackFooterHeight + 16f;
            var details = CompactInfoCard.Create(operationDesign, "OperationDetails", 55, 362, 831, 324).rectTransform;
            Q.StretchHeight(details, 362, actionsBottom + actionsHeight + 24);
            Q.Text(details, "OperationHeading", "当前词条", 33, 13, 765, 62, 39, Q.Ink, TextAlignmentOptions.Left);
            Q.Divider(details, 33, 80, 765);
            var affixes = Q.Scroll(details, "OperationAffixViewport", 36, 101, 759, 199, Mathf.Max(199, owned.Affixes.Count * 57));
            Q.StretchHeight((RectTransform)affixes.parent, 101, 24);
            for (int i = 0; i < owned.Affixes.Count; i++)
            {
                Q.Text(affixes, "CurrentAffix" + i, FormatAffix(owned.Affixes[i]), 0, i * 57, 759, 54, 36,
                    Q.Ink, TextAlignmentOptions.Left);
            }
            var actions = Q.Rect(operationDesign, "OperationActions", 0, 0, 941, actionsHeight);
            Q.PinBottom(actions, actionsBottom);
            long essence = soulService != null && soulService.Data != null ? soulService.Data.Essence : 0;
            long cost = upgrade ? owned.UpgradeCost : owned.RefineCost;
            bool atMax = upgrade && owned.Level >= owned.MaxLevel;
            bool ready = soulService != null && soulService.CanMutate;
            Q.Text(actions, "OperationRule", upgrade ? "提升魂玉等级，增强当前词条" : "重新生成词条，替换当前属性",
                68, 0, 805, 56, 34, Q.Ink);
            Q.Text(actions, "EssenceBalance", "玉髓  " + essence.ToString("N0"), 80, 60, 781, 60, 36, Q.Jade);
            Q.Text(actions, "OperationCost", atMax ? "已达最高等级" : "消耗玉髓  " + cost.ToString("N0"),
                65, 122, 811, 56, 34, essence >= cost ? Q.Ink : new Color32(141, 57, 39, 255));
            string actionLabel = soulService != null && soulService.IsBusy ? "处理中…" : atMax ? "已满级" :
                essence < cost ? "玉髓不足" : upgrade ? "确认升级" : "确认洗练";
            var confirm = Q.Button(actions, "ConfirmSoulJadeOperation", actionLabel, 230, 195, 481, 91,
                ConfirmSoulJadeOperation, "button_primary", 39);
            SetActionAvailable(confirm, ready && !atMax && essence >= cost, true);
            Q.Text(actions, "OperationStatus", soulService != null ? soulService.Status : "请先同步魂玉",
                62, 295, 817, 99, 33, Q.Ink);
            var refresh = Q.Button(actions, "RefreshOperation", "刷新", 365, 393, 211, 69,
                ReloadSoulJades, "button_secondary", 36);
            SetActionAvailable(refresh, soulService != null && !soulService.IsBusy);
            operationView.transform.SetAsLastSibling();
        }
    }
}
