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

        private static RectTransform BuildDetailSurface(RectTransform parent)
        {
            var surface = Q.Panel(parent, "DetailSurface", 35, 0, 871, 576, new Color32(51, 92, 87, 146)).rectTransform;
            Q.PinBottom(surface, 139);
            Q.Panel(surface, "TopEdge", 0, 0, 871, 2, new Color32(165, 177, 144, 170));
            return surface;
        }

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
            BuildBottomTabs(design, true);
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

        private static readonly Vector2[] SocketCenters =
        {
            new Vector2(374, 270), new Vector2(877, 270), new Vector2(187, 625),
            new Vector2(1065, 625), new Vector2(374, 969), new Vector2(877, 969)
        };

        private void BuildSocketPlate(RectTransform alcove)
        {
            const float size = 668f;
            var plate = A(alcove, "JadeSocketPlate", "03_Jade_Ring_Mechanism", Q.Width / 2, 438, size, size);
            var center = plate.rectTransform;
            A(center, "JadeCore", "04_Central_Jade_Core", size / 2, size / 2, 134, 190);
            sockets = new Button[equipped.Length];
            insetIcons = new Image[sockets.Length];
            socketPluses = new GameObject[sockets.Length];
            for (int i = 0; i < sockets.Length; i++)
            {
                int index = i;
                var position = SocketCenters[i];
                var anchor = new Vector2(position.x / 1254f, 1f - position.y / 1254f);
                var socket = HitTarget(center, "JadeSocket_" + i, anchor, Vector2.zero,
                    new Vector2(128, 128), () => SelectSlot(index));
                sockets[i] = socket;
                insetIcons[i] = Q.Icon(socket.transform, "jade_comma", 10, 10, 108, 108);
                var plus = Q.Rect(socket.transform, "EmptySocket", 44, 44, 40, 40);
                Q.Panel(plus, "Horizontal", 0, 17, 40, 6, Q.Paper);
                Q.Panel(plus, "Vertical", 17, 0, 6, 40, Q.Paper);
                socketPluses[i] = plus.gameObject;
            }
        }

        private void BuildBottomTabs(RectTransform parent, bool socket)
        {
            var bar = Q.Rect(parent, "JadeNavigation", 192, 0, 692, 94);
            Q.PinBottom(bar, 24);
            Q.Panel(bar, "NavRule", 0, 0, 692, 2, new Color32(133, 159, 150, 140));
            BottomTab(bar, "UpgradeTab", "升级", 0, !socket && operationIsUpgrade, ShowUpgradeView);
            BottomTab(bar, "RefineTab", "洗练", 346, !socket && !operationIsUpgrade, ShowRefineView);
        }

        private static void BottomTab(RectTransform bar, string name, string label, float x,
            bool active, UnityEngine.Events.UnityAction action)
        {
            var tab = Q.Button(bar, name, label, x, 0, 346, 94, action, null, 35);
            tab.interactable = !active;
            tab.GetComponentInChildren<TMP_Text>().color = active ? CaptionGold : Q.Paper;
            if (active) Q.Panel(tab.transform, "Indicator", 144, 79, 58, 3, CaptionGold);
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

        private void BuildQuietInkOperation(bool upgrade)
        {
            if (operationView != null) { operationView.SetActive(false); Destroy(operationView); }
            var owned = GetSelectedOwned();
            operationIsUpgrade = upgrade;
            operationDesign = Q.Page(page.transform, upgrade ? "SoulJadeUpgradePage" : "SoulJadeRefinePage",
                null, CloseOperationView, out operationView, LakeBackground);
            var details = BuildDetailSurface(operationDesign);
            BuildBottomTabs(operationDesign, false);
            if (owned == null)
            {
                string hint = soulService != null && !soulService.IsSynchronized ? soulService.Status :
                    ownedJades.Count == 0 ? "尚未获得魂玉" : "请返回选择一枚魂玉";
                Q.Text(details, "SelectionHint", hint, 42, 90, 786, 125, 34, Q.Paper);
                return;
            }

            var summary = Q.Rect(operationDesign, "OperationSummary", 0, 110, Q.Width, 640);
            var icon = Q.Icon(summary, "jade_comma", 292, 149, 357, 357);
            SetJadeIcon(icon, OwnedIcon(owned));
            Q.Text(details, "OperationCurrentLevel", $"等级 {owned.Level} / {owned.MaxLevel}", 42, 24, 786, 48,
                28, CaptionGold, TextAlignmentOptions.MidlineLeft);
            Q.Text(details, "OperationJadeName", owned.Name, 42, 76, 786, 74, 50, Q.Paper, TextAlignmentOptions.MidlineLeft);
            Q.Text(details, "OperationRule", upgrade ? "升级增强当前词条" : "洗练将替换当前词条",
                44, 160, 783, 52, 29, CaptionGold, TextAlignmentOptions.MidlineLeft);
            Q.Panel(details, "StatsRule", 44, 228, 782, 2, new Color32(133, 159, 150, 140));
            var affixes = Q.Scroll(details, "OperationAffixViewport", 44, 246, 783, 149, Mathf.Max(149, owned.Affixes.Count * 50));
            for (int i = 0; i < owned.Affixes.Count; i++)
                Q.Text(affixes, "CurrentAffix" + i, FormatAffix(owned.Affixes[i]), 0, i * 50, 780, 48, 31, Q.Paper, TextAlignmentOptions.MidlineLeft);
            long essence = soulService != null && soulService.Data != null ? soulService.Data.Essence : 0;
            long cost = upgrade ? owned.UpgradeCost : owned.RefineCost;
            bool atMax = upgrade && owned.Level >= owned.MaxLevel;
            Q.Text(details, "OperationCost", atMax ? "已达最高等级" : $"消耗玉髓 {cost:N0}　持有 {essence:N0}",
                44, 403, 782, 49, 29, CaptionGold, TextAlignmentOptions.MidlineLeft);
            string actionLabel = soulService != null && soulService.IsBusy ? "处理中…" : atMax ? "已满级" :
                essence < cost ? "玉髓不足" : upgrade ? "确认升级" : "确认洗练";
            var confirm = Q.Button(details, "ConfirmSoulJadeOperation", actionLabel, 465, 467, 365, 92,
                ConfirmSoulJadeOperation, "button_primary", 36);
            SetActionAvailable(confirm, soulService != null && soulService.CanMutate && !atMax && essence >= cost, true);
            Q.Text(details, "OperationStatus", soulService?.Status ?? "请先同步魂玉", 44, 467, 392, 108, 25,
                Q.Paper, TextAlignmentOptions.MidlineLeft);
        }
    }
}
