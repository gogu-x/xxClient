using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class RoleSoulJadePanel
    {
        private TMP_Text selectedSocketLabel, inventoryEmpty;
        private Button[] sockets;
        private Image[] insetIcons;
        private GameObject[] socketPluses;
        private TMP_Text socketCount;
        private GameObject jadePopup;
        private Image popupIcon;

        private const string LakeBackground = "page-jade-lake";
        private static readonly Color CaptionGold = new Color32(232, 211, 164, 255);

        private void BuildQuietInkSoulJadePage()
        {
            design = Q.Page(transform, "SoulJadeArtDirectionPage", null, Close, out page, LakeBackground);
            var alcove = Q.Rect(design, "DisplayAlcove", 0, 0, Q.Width, 820);
            BuildSocketPlate(alcove);
            var shelf = Q.Rect(design, "JadeLibrary", 0, 0, Q.Width, 603);
            Q.PinBottom(shelf, 120);
            ownedCountLabel = Q.Text(shelf, "OwnedJadeCount", "", 54, 8, 200, 54, 26, Q.Ink, TextAlignmentOptions.MidlineLeft);
            socketCount = Q.Text(shelf, "EquippedCount", "", 489, 8, 394, 54, 26, Q.Ink, TextAlignmentOptions.MidlineRight);
            BuildInventory(shelf);
            inventoryEmpty = Q.Text(shelf, "InventoryEmpty", "", 55, 106, 831, 64, 31, Q.Ink);
            serverStatusLabel = Q.Text(shelf, "ServerState", "", 54, 548, 832, 52, 24, Q.Paper);
            BuildBottomTabs(design, JadePage.Socket);
            BuildJadePopup();
        }

        private void BuildJadePopup()
        {
            var overlay = Q.Rect(page.transform, "JadePopup", 0, 0, 0, 0);
            Stretch(overlay);
            jadePopup = overlay.gameObject;
            var shade = Q.Panel(overlay, "DismissPopup", 0, 0, 0, 0, new Color(0, .06f, .06f, .45f));
            Stretch(shade.rectTransform);
            Bind(shade, CloseJadePopup);
            var safe = Q.Design(overlay, "PopupSafeArea");
            var card = Q.Panel(safe, "JadePropertyCard", 168, 611, 605, 450, new Color32(225, 235, 215, 255));
            card.raycastTarget = true;
            var panel = card.rectTransform;
            Q.Panel(panel, "TopEdge", 0, 0, 605, 4, Q.Gold);
            popupIcon = Q.Icon(panel, "jade_comma", 23, 28, 98, 98);
            detailName = Q.Text(panel, "SelectedJadeName", "", 142, 21, 420, 59, 38, Q.Ink, TextAlignmentOptions.MidlineLeft);
            detailRarity = Q.Text(panel, "SelectedJadeRarity", "", 144, 84, 405, 43, 25, Q.Jade, TextAlignmentOptions.MidlineLeft);
            Q.Panel(panel, "Rule", 36, 147, 533, 2, Q.LineColor);
            var affixes = Q.Scroll(panel, "SelectedAffixViewport", 36, 166, 533, 112, 112);
            detailEffect = Q.Text(affixes, "SelectedJadeAffixes", "", 0, 0, 533, 112, 29, Q.Ink, TextAlignmentOptions.TopLeft);
            selectedSocketLabel = Q.Text(panel, "SelectedSocket", "", 36, 285, 533, 52, 25, Q.Jade, TextAlignmentOptions.MidlineLeft);
            Q.Button(panel, "CloseJadePopup", "关闭", 36, 350, 183, 73, CloseJadePopup, "button_secondary", 30);
            removeButton = Q.Button(panel, "RemoveJade", "卸下", 248, 350, 320, 73, RemoveSelected, "button_secondary", 32);
            equipButton = Q.Button(panel, "ReplaceJade", "确认镶嵌", 248, 350, 320, 73, EquipSelected, "button_primary", 32);
            equipLabel = equipButton.GetComponentInChildren<TMP_Text>();
            jadePopup.SetActive(false);
        }

        private void ShowJadePopup()
        {
            jadePopup.SetActive(true);
            jadePopup.transform.SetAsLastSibling();
        }

        private void CloseJadePopup()
        {
            if (jadePopup != null) jadePopup.SetActive(false);
        }

        private void BuildSocketPlate(RectTransform alcove)
        {
            const float size = 668f;
            var plate = Q.Art(alcove, "jade-hex-board", (Q.Width - size) * .5f, 438 - size * .5f, size, size);
            plate.name = "JadeSocketPlate";
            var center = plate.rectTransform;
            var core = Q.Icon(center, "jade-crimson-core", (size - 132) / 2, (size - 171) / 2, 132, 171);
            core.name = "JadeCore";
            sockets = new Button[equipped.Length];
            insetIcons = new Image[sockets.Length];
            socketPluses = new GameObject[sockets.Length];
            for (int i = 0; i < sockets.Length; i++)
            {
                int index = i;
                var position = XiuXian.Config.GameConfig.SoulJadeSocketCfg.Get(i + 1);
                var anchor = new Vector2(position.X / 1254f, 1f - position.Y / 1254f);
                var socket = HitTarget(center, "JadeSocket_" + i, anchor, Vector2.zero,
                    new Vector2(168, 168), () => SelectSlot(index));
                sockets[i] = socket;
                insetIcons[i] = Q.Icon(socket.transform, "jade_comma", 29, 29, 110, 110);
                var plus = Q.Rect(socket.transform, "EmptySocket", 64, 64, 40, 40);
                Q.Panel(plus, "Horizontal", 0, 17, 40, 6, Q.Paper);
                Q.Panel(plus, "Vertical", 17, 0, 6, 40, Q.Paper);
                socketPluses[i] = plus.gameObject;
            }
        }

        private enum JadePage { Socket, Upgrade, Refine, Warehouse }
        private JadePage activeJadePage;
        private ScrollRect warehouseScroll;

        private void BuildBottomTabs(RectTransform parent, JadePage active)
        {
            var bar = Q.Panel(parent, "JadeNavigation", 184, 0, 714, 94, DeepJade).rectTransform;
            Q.PinBottom(bar, 24);
            Q.Panel(bar, "NavRule", 0, 0, 714, 2, Q.LineColor);
            BottomTab(bar, "UpgradeTab", "升级", 0, active == JadePage.Upgrade, ShowUpgradeView);
            BottomTab(bar, "RefineTab", "洗练", 238, active == JadePage.Refine, ShowRefineView);
            BottomTab(bar, "WarehouseTab", "仓库", 476, active == JadePage.Warehouse, ShowWarehouse);
        }

        private static void BottomTab(RectTransform bar, string name, string label, float x,
            bool active, UnityEngine.Events.UnityAction action)
        {
            var tab = Q.Button(bar, name, label, x, 0, 238, 94, action, null, 35);
            tab.interactable = !active;
            tab.GetComponentInChildren<TMP_Text>().color = active ? CaptionGold : Q.Paper;
            if (active) Q.Panel(tab.transform, "Indicator", 87, 80, 64, 3, CaptionGold);
        }

        private void SetAffixText(string value)
        {
            detailEffect.text = value;
            float height = Mathf.Max(((RectTransform)detailEffect.transform.parent.parent).rect.height,
                detailEffect.GetPreferredValues(value, detailEffect.rectTransform.rect.width, Mathf.Infinity).y);
            detailEffect.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            var content = (RectTransform)detailEffect.transform.parent;
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            content.anchoredPosition = Vector2.zero;
        }

        private static readonly Color WorkPaper = new Color32(246, 239, 219, 255);
        private static readonly Color WorkMuted = new Color32(194, 191, 177, 255);
        private static readonly Color WorkRule = new Color32(106, 104, 89, 200);
        private static readonly Color DeepJade = new Color32(25, 62, 58, 241);

        private void OpenJadePage(JadePage active, string name)
        {
            if (operationView != null)
            {
                operationView.SetActive(false);
                Destroy(operationView);
            }
            activeJadePage = active;
            operationDesign = Q.Page(page.transform, name, null, CloseOperationView, out operationView, LakeBackground);
            if (active != JadePage.Refine) ResetReforge();
            BuildBottomTabs(operationDesign, active);
        }

        private void BuildQuietInkOperation(bool upgrade)
        {
            operationIsUpgrade = upgrade;
            OpenJadePage(upgrade ? JadePage.Upgrade : JadePage.Refine, upgrade ? "SoulJadeUpgradePage" : "SoulJadeRefinePage");
            var owned = GetSelectedOwned();
            if (owned == null)
            {
                string hint = soulService != null && !soulService.IsSynchronized ? soulService.Status :
                    ownedJades.Count == 0 ? "尚未获得魂玉" : "请在仓库选择魂玉";
                Q.Text(operationDesign, "SelectionHint", hint, 36, 440, 869, 160, 36, Q.Ink);
                return;
            }

            var hero = Q.Rect(operationDesign, "OperationSummary", 0, 63, Q.Width, 490);
            Q.Text(hero, "OperationJadeName", owned.Name, 46, 0, 849, 84, 55, Q.Ink);
            DrawJade(hero, owned, (Q.Width-312)/2, 102, 312);
            Q.Text(hero, "OperationCurrentLevel", $"{owned.Rarity}  ·  {owned.Level} 级", 60, 432, 821, 49, 29, Q.Ink);
            if (!upgrade)
            {
                BuildReforge(owned);
                return;
            }
            var details = Q.Panel(operationDesign, "OperationDetails", 84, 615, 773, 546, DeepJade).rectTransform;
            XiuXian.Config.Rows.SoulJadeLevelCfgRow next = null;
            foreach (var level in XiuXian.Config.GameConfig.SoulJadeLevelCfg.Rows)
                if (level.CfgID > owned.Level && (next == null || level.CfgID < next.CfgID)) next = level;
            bool atMax = next == null;
            Color accent = CaptionGold;
            Q.Text(details, "OperationHeading", "升级预览", 30, 14, 263, 75, 37, WorkPaper, TextAlignmentOptions.MidlineLeft);
            Q.Text(details, "LevelBefore", $"{owned.Level} 级", 344, 12, 140, 75, 40, WorkPaper);
            Q.Text(details, "LevelArrow", "→", 484, 12, 52, 75, 35, WorkMuted);
            Q.Text(details, "LevelAfter", atMax ? "已满级" : $"{next.CfgID} 级", 546, 12, 190, 75, 43, accent);
            Q.Panel(details, "HeadingRule", 28, 96, 717, 2, CaptionGold);
            Q.Text(details, "ColumnName", "词条", 34, 102, 260, 61, 24, WorkMuted, TextAlignmentOptions.MidlineLeft);
            Q.Text(details, "ColumnBefore", "当前", 330, 102, 120, 61, 24, WorkMuted, TextAlignmentOptions.MidlineRight);
            Q.Text(details, "ColumnAfter", atMax ? "状态" : "升级后", 554, 102, 180, 61, 24, accent, TextAlignmentOptions.MidlineRight);
            int count = owned.Affixes.Count;
            int rows = next != null ? Mathf.Max(count, next.AffixCount) : count;
            var list = Q.Scroll(details, "OperationAffixViewport", 24, 166, 725, 356, rows * 88);
            foreach (var affix in owned.Affixes)
            {
                var effect = XiuXian.Config.GameConfig.SoulJadeEffectAffixCfg.Find(affix.Key);
                string name = effect?.Name ?? XiuXian.Config.GameConfig.BattleAttributeDisplayCfg.Get(affix.Key).Name;
                string before = effect == null ? $"+{affix.Value:0.#}%" : "生效中";
                string after = next == null || effect != null ? "保持" : $"+{affix.Value + next.UpgradePermille / 10f:0.#}%";
                AddChangeRow(list, list.childCount, name, before, after, accent);
            }
            if (next != null && count < next.AffixCount)
            {
                var used = new System.Collections.Generic.HashSet<int>();
                foreach (var affix in owned.Affixes) used.Add(affix.Key);
                foreach (int key in next.AllowedAttributes)
                {
                    if (list.childCount >= next.AffixCount) break;
                    if (!used.Add(key)) continue;
                    var effect = XiuXian.Config.GameConfig.SoulJadeEffectAffixCfg.Find(key);
                    string name = effect?.Name ?? XiuXian.Config.GameConfig.BattleAttributeDisplayCfg.Get(key).Name;
                    AddChangeRow(list, list.childCount, name, "未解锁", effect == null ? $"+{next.NewAffixPermille / 10f:0.#}%" : "解锁", accent);
                }
            }

            long essence = soulService?.Data?.Essence ?? 0;
            long cost = owned.UpgradeCost;
            var footer = Q.Panel(operationDesign, "OperationFooter", 36, 0, 869, 164, DeepJade).rectTransform;
            Q.PinBottom(footer, 139);
            Q.Panel(footer, "FooterRule", 0, 0, 869, 2, WorkRule);
            Q.Text(footer, "Cost", atMax ? "已达最高等级" : $"消耗玉髓　{cost:N0}", 22, 12, 422, 72, 35, WorkPaper, TextAlignmentOptions.MidlineLeft);
            Q.Text(footer, "Balance", $"持有 {essence:N0}", 24, 91, 420, 52, 28, WorkMuted, TextAlignmentOptions.MidlineLeft);
            string label = soulService != null && soulService.IsBusy ? "处理中…" : atMax ? "已满级" :
                essence < cost ? "玉髓不足" : "确认升级";
            var confirm = Q.Button(footer, "ConfirmSoulJadeOperation", label, 454, 25, 392, 111, ConfirmSoulJadeOperation, null, 38);
            confirm.interactable = soulService != null && soulService.CanMutate && !atMax && essence >= cost;
            confirm.image.color = CaptionGold;
            confirm.GetComponentInChildren<TMP_Text>().color = Q.Ink;
            if (!string.IsNullOrEmpty(serverStatusLabel.text))
            {
                var status = Q.Text(operationDesign, "OperationStatus", serverStatusLabel.text, 50, 0, 841, 52, 24, WorkPaper);
                Q.PinBottom(status.rectTransform, 307);
            }
        }

        private static void AddChangeRow(RectTransform parent, int index, string name, string before, string after, Color accent)
        {
            var row = Q.Rect(parent, "AffixChange" + index, 0, index * 88, 725, 88);
            Q.Panel(row, "Rule", 0, 0, 725, 1, WorkRule);
            Q.Text(row, "Attribute", name, 10, 4, 294, 79, 32, WorkPaper, TextAlignmentOptions.MidlineLeft);
            Q.Text(row, "Before", before, 295, 4, 131, 79, 32, WorkMuted, TextAlignmentOptions.MidlineRight);
            Q.Text(row, "Arrow", "→", 437, 4, 72, 79, 28, WorkMuted);
            Q.Text(row, "After", after, 510, 4, 200, 79, 34, accent, TextAlignmentOptions.MidlineRight);
        }

        private void ShowWarehouse()
        {
            BuildWarehouse(1f);
        }

        private void BuildWarehouse(float scrollPosition)
        {
            OpenJadePage(JadePage.Warehouse, "SoulJadeWarehousePage");
            var header = Q.Panel(operationDesign, "WarehouseHeading", 42, 24, 857, 100, DeepJade).rectTransform;
            Q.Text(header, "WarehouseTitle", "魂玉仓库", 24, 5, 460, 90, 44, WorkPaper, TextAlignmentOptions.MidlineLeft);
            Q.Text(header, "WarehouseCount", $"共 {ownedJades.Count} 枚", 503, 8, 323, 84, 28, CaptionGold, TextAlignmentOptions.MidlineRight);

            const int columns = 3;
            int rows = (ownedJades.Count + columns - 1) / columns;
            var grid = Q.Scroll(operationDesign, "WarehouseGrid", 42, 148, 857, 1, rows * 258);
            warehouseScroll = grid.parent.GetComponent<ScrollRect>();
            Q.StretchHeight(warehouseScroll.viewport, 148, 144);
            if (ownedJades.Count == 0)
            {
                string hint = soulService != null && !soulService.IsSynchronized ? soulService.Status : "尚未获得魂玉";
                Q.Text(operationDesign, "WarehouseEmpty", hint, 50, 558, 841, 84, 34, Q.Ink);
            }
            for (int i = 0; i < ownedJades.Count; i++)
            {
                int index = i;
                var jade = ownedJades[i];
                var card = Q.Button(grid, "WarehouseJade_" + i, "", i % columns * 290, i / columns * 258,
                    276, 244, () => SelectWarehouseJade(index), null);
                card.image.color = new Color32(228, 236, 219, 247);
                var selected = Q.Panel(card.transform, "Selected", 0, 0, 276, 5, Q.Gold);
                selected.gameObject.SetActive(index == itemSelected);
                DrawJade(card.transform, jade, 68, 18, 140);
                Q.Text(card.transform, "Name", jade.Name, 7, 158, 262, 46, 31, Q.Ink);
                Q.Text(card.transform, "Grade", $"{jade.Rarity}  ·  {jade.Level} 级", 8, 207, 260, 30, 22, Q.Jade);
                if (System.Array.IndexOf(equipped, index) >= 0)
                {
                    var badge = Q.Panel(card.transform, "Mounted", 0, 10, 82, 34, DeepJade);
                    Q.Text(badge.transform, "Label", "已镶嵌", 0, 0, 82, 34, 19, WorkPaper);
                }
            }
            Canvas.ForceUpdateCanvases();
            warehouseScroll.verticalNormalizedPosition = scrollPosition;
        }

        private void SelectWarehouseJade(int index)
        {
            int previous = itemSelected;
            if (previous == index) return;
            var grid = warehouseScroll.content;
            if (previous >= 0) grid.GetChild(previous).Find("Selected").gameObject.SetActive(false);
            itemSelected = index;
            int slot = System.Array.IndexOf(equipped, index);
            if (slot >= 0) slotSelected = slot;
            grid.GetChild(index).Find("Selected").gameObject.SetActive(true);
            RefreshSlots();
            RefreshInventory();
            RefreshDetail();
        }
    }
}
