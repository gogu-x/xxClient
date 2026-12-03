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
            design = Q.Page(transform, "SoulJadeArtDirectionPage", "魂玉", Close, out page, showHeader:false);
            var mechanism = Q.SceneHeading(design, "scene-jade", "魂玉镶嵌", Close, 755);
            mechanism.name = "SoulJadeRing";
            serverStatusLabel = Q.Text(design, "ServerState", "登录后同步魂玉", 390, 680, 385, 48, 22, Color.white);
            syncButton = Q.Button(design, "RefreshSoulJades", "刷新", 777, 679, 130, 48, ReloadSoulJades, "button_secondary", 23);
            Q.Tab(design, "SocketTab", "镶嵌", 100, 754, 247, true, CloseOperationView);
            refineButton = Q.Tab(design, "RefineTab", "洗练", 347, 754, 247, false, ShowRefineView);
            refineLabel = refineButton.GetComponentInChildren<TMP_Text>();
            upgradeButton = Q.Tab(design, "UpgradeTab", "升级", 594, 754, 247, false, ShowUpgradeView);
            upgradeLabel = upgradeButton.GetComponentInChildren<TMP_Text>();
            Vector2[] centers = {
                new Vector2(470,93), new Vector2(202,239), new Vector2(739,239),
                new Vector2(202,493), new Vector2(739,493), new Vector2(470,602)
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
                emptySlotLabels[i] = Q.Text(button.transform, "EmptySocket", "＋", 22, 22, 72, 72, 36, Q.Muted);
            }

            var inventoryPanel = CompactInfoCard.Create(design, "SoulInventoryPanel", 50, 835, 841, 604);
            Q.StretchHeight(inventoryPanel.rectTransform, 835, Q.BackFooterHeight + 148);
            detailName = Q.Text(design, "SelectedJadeName", "", 83, 918, 337, 41, 27, Q.Ink, TextAlignmentOptions.MidlineLeft);
            detailName.enableWordWrapping = false;
            detailRarity = Q.Text(design, "SelectedJadeRarity", "", 83, 965, 337, 40, 22, Q.Muted, TextAlignmentOptions.MidlineLeft);
            detailRarity.enableWordWrapping = false;
            detailEffect = Q.Text(design, "SelectedJadeAffixes", "", 422, 916, 437, 114, 22, Q.Ink, TextAlignmentOptions.MidlineLeft);
            detailEffect.enableAutoSizing = true; detailEffect.fontSizeMin = 18; detailEffect.fontSizeMax = 22;
            detailEffect.lineSpacing = 2;
            detailEffect.enableWordWrapping = false;
            detailLore = Q.Text(design, "SelectedJadeLore", "", 300, 694, 341, 30, 23);
            detailLore.gameObject.SetActive(false);

            Q.Text(design, "InventoryTitle", "魂玉列表", 82, 844, 250, 42, 29, Q.Ink, TextAlignmentOptions.Left);
            BuildInventory();
            SetTopRect("OwnedJadeCount", 730, 865, 250, 36);
            ownedCountLabel.fontSize = 23;
            ownedCountLabel.color = Q.Muted;
            Q.Divider(design, 82, 900, 777);
            SetTopRect("OwnedJadeViewport", 470, 1158, 797, 484);
            Q.StretchHeight(inventoryScroll.viewport, 1044, Q.BackFooterHeight + 172);
            ConfigureInventoryGrid();

            equipButton = Q.Button(design, "ReplaceJade", "镶嵌", 80, 1454, 376, 80, EquipSelected);
            Q.PinBottom((RectTransform)equipButton.transform, Q.BackFooterHeight + 52);
            equipLabel = equipButton.GetComponentInChildren<TMP_Text>();
            removeButton = Q.Button(design, "RemoveJade", "卸下", 485, 1454, 376, 80, RemoveSelected, "button_secondary");
            Q.PinBottom((RectTransform)removeButton.transform, Q.BackFooterHeight + 52);
            var hint = Q.Text(design, "InventoryScrollHint", "通用槽位 · 同一魂玉只能镶嵌一次", 100, 1554, 741, 32, 23, Q.Muted);
            Q.PinBottom(hint.rectTransform, Q.BackFooterHeight + 8);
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
