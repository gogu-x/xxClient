using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using XiuXian.Network;
using ActivityProtocol = XiuXian.Actv;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class LobbyFeaturePanel
    {
        [Serializable] private sealed class ActivityCatalog
        {
            public OnlineRow[] ActvOnlineCfg; public ShopRow[] ActvShopCfg; public GoodsRow[] ActvShopGoodsCfg;
            public TaskRow[] ActvTaskCfg; public ItemRow[] ActvItemCfg; public RewardRow[] ActvRewardCfg;
            public LotteryRow[] ActvTaskLotteryCfg; public PoolRow[] ActvLotteryPoolCfg;
            public PoolRewardRow[] ActvLotteryRewardCfg;
            public EquipmentRow[] BattleEquipCfg;
        }
        [Serializable] private sealed class OnlineRow { public string ID, ContentID; }
        [Serializable] private sealed class ShopRow { public string CfgID, GoodsGroupID; }
        [Serializable] private sealed class GoodsRow { public string CfgID, GroupID, Name, CostItemID, CostCount, RewardGroupID, Limit, LimitResetType, Sort; }
        [Serializable] private sealed class TaskRow { public string CfgID, Name, RewardGroupID; }
        [Serializable] private sealed class ItemRow { public string CfgID, Name; }
        [Serializable] private sealed class RewardRow { public string GroupID, RewardType, RewardID, Count; }
        [Serializable] private sealed class LotteryRow { public string CfgID, LotteryPoolID; }
        [Serializable] private sealed class PoolRow { public string CfgID, CostItemID, CostCount, DrawCounts, RewardGroupID; }
        [Serializable] private sealed class PoolRewardRow { public string GroupID, RewardGroupID; }
        [Serializable] private sealed class EquipmentRow { public string CfgID, Name; }
        private ActivityCatalog activityCatalog;
        private ActivityService activityService;
        private ulong selectedActivity;
        private bool activitySubscribed;
        private bool showActivityTasks;
        private int activityShopCategory;

        private void OpenActivities()
        {
            activityService = ActivityService.Instance;
            if (!activitySubscribed) { activityService.Changed += ActivityChanged; activitySubscribed = true; }
            selectedActivity = 0; showActivityTasks = false;
            activityService.Reload();
        }
        private void ActivityChanged()
        {
            if (page != null && page.activeInHierarchy && (current == Feature.Activity || current == Feature.Welfare)) Rebuild();
        }
        private void StopActivities()
        {
            if (activitySubscribed && activityService != null) activityService.Changed -= ActivityChanged;
            activitySubscribed = false;
        }
        private void BuildActivities(Transform d)
        {
            Q.BackButton(d,"Back",24,24,Close);
            if (activityCatalog == null)
            {
                var asset = Resources.Load<TextAsset>("ActivityCatalog");
                if (asset != null) activityCatalog = JsonUtility.FromJson<ActivityCatalog>(asset.text);
            }
            var service = activityService;
            if (service == null) { Caption(d, "正在准备活动", 500); return; }
            var status=Q.Text(d, "ActivityStatus", service.Status, 200, 1535, 520, 40, 20, Q.Ink);
            Q.PinBottom(status.rectTransform,Q.BackFooterHeight+8f);
            ActivityButton(d, "Reload", "刷新", 755, 20, 150, 65, service.Busy ? null : (UnityEngine.Events.UnityAction)service.Reload, false, 22);
            var list = Q.Scroll(d, "ActivityList", 230, 1590, 666, 70, Mathf.Max(70, Mathf.CeilToInt(service.Activities.Count / 3f) * 75));
            Q.PinBottom((RectTransform)list.parent,26f);
            for (int i = 0; i < service.Activities.Count; i++)
            {
                var info = service.Activities[i];
                string label = Name(info);
                ActivityButton(list, "Activity" + i, label, i % 3 * 222, i / 3 * 75, 210, 68, service.Busy ? null : (UnityEngine.Events.UnityAction)(() => { selectedActivity = info.Id; service.Select(info); }), selectedActivity == info.Id, 25);
            }
            if (service.Activities.Count == 0) Q.Text(list, "Empty", service.Loaded ? "当前没有开放活动" : "活动数据尚未同步", 15, 12, 636, 46, 25, Q.Muted);
            var chosen = service.Activities.FirstOrDefault(a => a.Id == selectedActivity);
            if (chosen == null) { Caption(d, "选择下方活动", 500); return; }
            string art = chosen.TemplateType == 7001 ? "login" : chosen.TemplateType == 7002 ? "lottery" : "shop";
            var backgroundTexture = Resources.Load<Texture2D>("UI/ActivityReferenceV2/background_" + art);
            if (backgroundTexture != null)
            {
                var background = Q.Rect(d.parent, "ActivityBackground", 0, 0, Q.Width, Q.Height).gameObject.AddComponent<RawImage>();
                background.texture = backgroundTexture; background.raycastTarget = false;
                background.rectTransform.anchorMin=background.rectTransform.anchorMax=background.rectTransform.pivot=new Vector2(.5f,.5f);
                background.rectTransform.anchoredPosition=Vector2.zero;
                var fit=background.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio=(float)backgroundTexture.width/backgroundTexture.height;
                background.transform.SetSiblingIndex(1);
            }
            ActivityResource(d, "TitlePlaque", "title_plaque", 280, 15, 430, 75);
            string title = chosen.TemplateType == 7002 ? "瑶翠宝阁" : chosen.TemplateType == 7003 ? "活动商店" : Name(chosen);
            Q.Text(d, "ActivityTitle", title, 300, 24, 390, 55, 35, Q.Paper);
            if (chosen.TemplateType == 7003)
            {
                ShopDetails(d,service,chosen);
                var goods=d.Find("Goods") as RectTransform;
                if(goods!=null)Q.StretchHeight(goods,455,192);
            }
            else
            {
                const float contentTop=112f;
                var content=Q.Scroll(d,"ActivityDetails",0,contentTop,941,1368,1480);
                Q.StretchHeight((RectTransform)content.parent,contentTop,192);
                Q.Text(content, "ActivitySubtitle", chosen.EndTime > 0 ? "活动结束  " + TimeText(chosen.EndTime) : "仙途相会 · 共赴盛典", 200, 210, 680, 38, 22, Q.Ink);
                if (chosen.TemplateType == 7001) SevenDayDetails(content, service.SevenDay);
                else if (chosen.TemplateType == 7002) LotteryDetails(content, service);
                else Q.Text(content, "Unavailable", "该活动暂无可用玩法", 70, 690, 800, 70, 28, Q.Muted);
                foreach(RectTransform child in content)child.anchoredPosition+=new Vector2(0,contentTop);
            }
        }
        private static string Name(ActivityProtocol.ActvInfo a) => a.TemplateType == 7001 ? "七日登录" : a.TemplateType == 7002 ? "任务与寻宝" : a.TemplateType == 7003 ? "限时商店" : "活动 #" + a.CfgId;
        private static Image ActivityAtlas(Transform parent, string name, string atlas, int columns, int rows, int cell, float x, float y, float w, float h)
        {
            string[] controls = { "button_claim", "button_draw_jade", "button_locked", "panel_login_row", "title_plaque", "badge_day_jade" };
            string[] indicators = { "nav_back", "nav_help", "status_notice", "status_lock", "status_claimed", "progress_empty" };
            var files = atlas == "controls" ? controls : indicators;
            if (cell < 0 || cell >= files.Length) return null;
            return ActivityResource(parent, name, files[cell], x, y, w, h);
        }
        private static Image ActivityResource(Transform parent, string name, string file, float x, float y, float w, float h)
        {
            var sprite = Resources.Load<Sprite>("UI/ActivityReferenceV2/" + file);
            if (sprite == null) return null;
            var image = Q.Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.raycastTarget = false;
            image.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = image.type != Image.Type.Sliced;
            return image;
        }
        private static Button ActivityButton(Transform parent, string name, string label, float x, float y, float w, float h, UnityEngine.Events.UnityAction action, bool primary = true, int size = 26, string resource = null)
        {
            var button = Q.Button(parent, name, label, x, y, w, h, action, null, size);
            var art = resource == null ? ActivityAtlas(button.transform, "Artwork", "controls", 2, 3, action == null ? 2 : primary ? 0 : 1, 0, 0, w, h) : ActivityResource(button.transform, "Artwork", resource, 0, 0, w, h);
            if (art != null) art.transform.SetAsFirstSibling();
            var text = button.GetComponentInChildren<TMP_Text>();
            if (text != null) text.color = action == null || resource == "tab_idle" ? Q.Ink : Q.Paper;
            return button;
        }
        private static Image ActivitySurface(Transform p, string name, float x, float y, float w, float h)
        {
            var surface = Q.Rect(p, name, x, y, w, h).gameObject.AddComponent<Image>();
            surface.color = new Color32(246, 235, 207, 230); surface.raycastTarget = false;
            var art = ActivityAtlas(surface.transform, "PanelArtwork", "controls", 2, 3, 3, 0, 0, w, h);
            if (art != null) surface.color = Color.clear;
            return surface;
        }
        private static string TimeText(long ts) { try { return DateTimeOffset.FromUnixTimeSeconds(ts).ToLocalTime().ToString("yyyy-MM-dd HH:mm"); } catch { return "—"; } }
        private static void ActivityItemIcon(Transform parent, int icon, float x, float y, float size)
        {
            string[] files = { "item_summon_ticket", "currency_jade", "item_sword", "item_crown" };
            if (icon >= 0 && icon < files.Length) ActivityResource(parent, "ActivityItemIcon", files[icon], x, y, size, size);
        }
        private int RewardIcon(string group)
        {
            var reward = activityCatalog?.ActvRewardCfg?.FirstOrDefault(x => x.GroupID == group);
            if (reward == null) return -1;
            if (reward.RewardType == "1") return reward.RewardID == "1000301" ? 0 : reward.RewardID == "1000302" ? 1 : -1;
            return reward.RewardType == "2" ? reward.RewardID == "1" ? 2 : reward.RewardID == "2" ? 3 : -1 : -1;
        }
        private void SevenDayDetails(Transform d, ActivityProtocol.SevenDayLoginData state)
        {
            if (state == null) return;
            Q.Text(d, "LoginDescription", "累计登录七日 · 获得珍稀奖励", 200, 315, 650, 45, 26, Q.Ink);
            for (int i = 0; i < 7; i++)
            {
                float y = 385 + i * 145;
                var card = ActivitySurface(d, "DayCard" + i, 35, y, 870, 130);
                ActivityAtlas(card.transform, "DayBadge", "controls", 2, 3, 5, 12, 5, 125, 110);
                Q.Text(card.transform, "Day", "第 " + (i + 1) + " 天", 15, 35, 120, 48, 25, Q.Paper);
                Q.Text(card.transform, "Reward", "奖励数据待接入", 235, 33, 330, 48, 25, Q.Muted, TextAlignmentOptions.MidlineLeft);
                if (i >= state.LoginDays) ActivityAtlas(card.transform, "Locked", "indicators", 3, 2, 3, 580, 25, 65, 65);
                Q.Text(card.transform, "State", i < state.LoginDays ? "已达成" : "待解锁", 610, 35, 190, 48, 24, i < state.LoginDays ? Q.Jade : Q.Muted);
            }
            Q.Text(d, "LoginProgress", "登录进度  " + state.LoginDays + " / 7", 80, 1440, 400, 55, 27, Q.Ink, TextAlignmentOptions.MidlineLeft);
            Q.Text(d, "LoginReset", "下次刷新  " + TimeText(state.NextResetTime), 430, 1480, 430, 55, 22, Q.Muted, TextAlignmentOptions.MidlineRight);
            var progressLine = Q.Rect(d, "ProgressLine", 305, 1561, 324, 3).gameObject.AddComponent<Image>();
            progressLine.color = new Color32(161, 132, 83, 220); progressLine.raycastTarget = false;
            for (int i = 0; i < 7; i++)
            {
                var marker = ActivityAtlas(d, "Progress" + i, "indicators", 3, 2, 5, 285 + i * 54, 1540, 46, 46);
                if (marker != null && i >= state.LoginDays) marker.color = new Color(.55f, .55f, .55f, .8f);
            }
        }
        private void LotteryDetails(Transform d, ActivityService service)
        {
            var state = service.Lottery; if (state == null) return;
            var chosen = service.Activities.FirstOrDefault(a => a.Id == state.ActvId);
            var online = activityCatalog?.ActvOnlineCfg?.FirstOrDefault(x => x.ID == chosen?.CfgId.ToString());
            var lottery = activityCatalog?.ActvTaskLotteryCfg?.FirstOrDefault(x => x.CfgID == online?.ContentID);
            var pool = activityCatalog?.ActvLotteryPoolCfg?.FirstOrDefault(x => x.CfgID == lottery?.LotteryPoolID);
            ActivitySurface(d, "DrawCostPanel", 470, 425, 410, 70);
            ActivityItemIcon(d, 0, 480, 431, 52);
            Q.Text(d, "DrawCost", pool == null ? "抽奖配置不可用" : ItemName(pool.CostItemID) + " · 数量待同步", 540, 437, 320, 44, 22, Q.Ink);
            bool open = chosen != null && chosen.Status == ActivityProtocol.ActvStatus.Ongoing && !service.Busy && state.PendingRewards == 0 && pool != null;
            ActivityButton(d, "DrawOne", "单次寻宝", 65, 1480, 375, 96, open && AllowsDraw(pool.DrawCounts, 1) ? (UnityEngine.Events.UnityAction)(() => service.Draw(1)) : null, false, 30);
            ActivityButton(d, "DrawTen", "十次寻宝", 500, 1480, 375, 96, open && AllowsDraw(pool.DrawCounts, 10) ? (UnityEngine.Events.UnityAction)(() => service.Draw(10)) : null, true, 30);
            ActivityAtlas(d, "PrizeHeading", "controls", 2, 3, 4, 245, 790, 450, 75);
            Q.Text(d, "PrizesTitle", showActivityTasks ? "修行任务" : "奖励预览", 245, 802, 450, 46, 28, Q.Paper);
            var prizes = activityCatalog?.ActvLotteryRewardCfg?.Where(x => x.GroupID == pool?.RewardGroupID).ToArray();
            if (!showActivityTasks && (prizes == null || prizes.Length == 0)) Q.Text(d, "PrizesUnavailable", "奖池配置不可用", 65, 875, 800, 48, 24, Q.Muted);
            else if (!showActivityTasks) for (int i = 0; i < prizes.Length; i++)
            {
                int col = i % 4, row = i / 4;
                float x = 60 + col * 205, y = 870 + row * 205;
                ActivitySurface(d, "Prize" + i, x, y, 190, 190);
                ActivityItemIcon(d, RewardIcon(prizes[i].RewardGroupID), x + 35, y + 8, 120);
                Q.Text(d, "PrizeLabel" + i, Rewards(prizes[i].RewardGroupID), x + 5, y + 132, 180, 50, 20, Q.Ink);
            }
            ActivityButton(d, "ToggleTasks", showActivityTasks ? "返回奖励预览" : "活动任务  ›", 65, 1360, 810, 82,
                () => { showActivityTasks = !showActivityTasks; Rebuild(); }, false, 26);
            if (!showActivityTasks) return;
            var list = Q.Scroll(d, "Tasks", 55, 870, 831, 460, Mathf.Max(460, state.Tasks.Count * 140));
            for (int i = 0; i < state.Tasks.Count; i++)
            {
                var task = state.Tasks[i]; var cfg = activityCatalog?.ActvTaskCfg?.FirstOrDefault(x => x.CfgID == task.TaskId.ToString());
                float y = i * 140; ActivitySurface(list, "Task" + i, 0, y, 800, 126);
                Q.Text(list, "TaskName" + i, (cfg?.Name ?? "任务 #" + task.TaskId) + "  " + task.Progress + "/" + task.Target + "\n" + Rewards(cfg?.RewardGroupID), 20, y + 10, 550, 100, 23, Q.Ink, TextAlignmentOptions.MidlineLeft);
                ActivityButton(list, "Claim" + i, task.Status == 2 ? "已领取" : task.Status == 1 ? "领取" : "进行中", 610, y + 25, 170, 76, open && task.Status == 1 ? (UnityEngine.Events.UnityAction)(() => service.Claim(task.TaskId)) : null, true, 24);
            }
        }
        private void ShopDetails(Transform d, ActivityService service, ActivityProtocol.ActvInfo chosen)
        {
            var state = service.Shop; if (state == null) return;
            var online = activityCatalog?.ActvOnlineCfg?.FirstOrDefault(x => x.ID == chosen.CfgId.ToString());
            var shop = activityCatalog?.ActvShopCfg?.FirstOrDefault(x => x.CfgID == online?.ContentID);
            Q.Text(d, "ShopHeroTitle", "灵缘集市", 65, 180, 580, 95, 62, Q.Ink, TextAlignmentOptions.MidlineLeft);
            Q.Text(d, "ShopDescription", "收集活动道具 · 兑换珍稀奖励", 65, 282, 790, 48, 25, Q.Ink, TextAlignmentOptions.MidlineLeft);
            ActivitySurface(d, "CurrencyPlate", 560, 280, 325, 62);
            ActivityResource(d, "ShopCurrency", "currency_jade", 575, 287, 48, 48);
            Q.Text(d, "ShopBalance", "余额待同步", 625, 291, 240, 40, 22, Q.Ink);
            string[] categories = { "珍稀装备", "养成材料", "道具礼包", "其他兑换" };
            for (int c = 0; c < categories.Length; c++)
            {
                int selectedCategory = c;
                ActivityButton(d, "ShopCategory" + c, categories[c], 55 + c * 209, 360, 200, 65,
                    () => { activityShopCategory = selectedCategory; Rebuild(); }, activityShopCategory == c, 24, activityShopCategory == c ? "tab_selected" : "tab_idle");
            }
            var displayedGoods = state.Goods.Where(g => {
                var definition = activityCatalog?.ActvShopGoodsCfg?.FirstOrDefault(x => x.CfgID == g.GoodsId.ToString() && x.GroupID == shop?.GoodsGroupID);
                var reward = activityCatalog?.ActvRewardCfg?.FirstOrDefault(x => x.GroupID == definition?.RewardGroupID);
                return activityShopCategory == 0 ? reward?.RewardType == "2" : activityShopCategory == 2 ? reward?.RewardType == "1" : false;
            }).ToArray();
            var list = Q.Scroll(d, "Goods", 55, 455, 831, 1080, Mathf.Max(1080, displayedGoods.Length * 180));
            if (displayedGoods.Length == 0) Q.Text(list, "EmptyCategory", "当前分类暂无商品", 50, 70, 730, 60, 27, Q.Muted);
            for (int i = 0; i < displayedGoods.Length; i++)
            {
                var item = displayedGoods[i]; var cfg = activityCatalog?.ActvShopGoodsCfg?.FirstOrDefault(x => x.CfgID == item.GoodsId.ToString() && x.GroupID == shop?.GoodsGroupID);
                float y = i * 180; ActivitySurface(list, "Goods" + i, 0, y, 800, 165);
                ActivityResource(list, "ProductSlot" + i, "slot_reward_gold", 15, y + 12, 140, 140);
                if (cfg != null) ActivityItemIcon(list, RewardIcon(cfg.RewardGroupID), 23, y + 20, 124);
                int limit; int.TryParse(cfg?.Limit, out limit);
                Q.Text(list, "GoodsName" + i, cfg?.Name ?? "商品配置不可用", 165, y + 17, 390, 45, 30, Q.Ink, TextAlignmentOptions.MidlineLeft);
                string description = cfg == null ? "" : Rewards(cfg.RewardGroupID) + "\n" + (limit == 0 ? "不限购" : "限购  " + item.Bought + "/" + limit + (cfg.LimitResetType == "1" ? " · 每日" : " · 本期"));
                Q.Text(list, "GoodsText" + i, description, 165, y + 65, 390, 80, 22, Q.Ink, TextAlignmentOptions.MidlineLeft);
                if (cfg != null)
                {
                    ActivityResource(list, "CostIcon" + i, cfg.CostItemID == "1000301" ? "item_summon_ticket" : "currency_jade", 592, y + 13, 42, 42);
                    Q.Text(list, "Price" + i, cfg.CostCount, 635, y + 15, 140, 42, 27, Q.Cinnabar);
                }
                bool buy = cfg != null && chosen.Status == ActivityProtocol.ActvStatus.Ongoing && !service.Busy && !state.Pending && (limit == 0 || item.Bought < limit);
                ActivityButton(list, "Buy" + i, "兑换", 595, y + 78, 185, 65, buy ? (UnityEngine.Events.UnityAction)(() => service.Buy(item.GoodsId)) : null, true, 26);
            }
        }
        private string ItemName(string id) => activityCatalog?.ActvItemCfg?.FirstOrDefault(x => x.CfgID == id)?.Name ?? "道具 #" + id;
        private static bool AllowsDraw(string counts, int count) => (counts ?? "").Trim('[', ']').Split(',').Any(x => x.Trim() == count.ToString());
        private string Rewards(string group)
        {
            var rows = activityCatalog?.ActvRewardCfg?.Where(x => x.GroupID == group).ToArray();
            return rows == null || rows.Length == 0 ? "奖励配置不可用" : string.Join("、", rows.Select(x => (x.RewardType == "1" ? ItemName(x.RewardID) : activityCatalog?.BattleEquipCfg?.FirstOrDefault(e => e.CfgID == x.RewardID)?.Name ?? "装备 #" + x.RewardID) + " ×" + x.Count));
        }
    }
}
