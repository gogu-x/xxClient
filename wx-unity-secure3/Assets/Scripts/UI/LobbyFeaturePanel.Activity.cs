using XiuXian.Config;
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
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
        private ActivityService activityService;
        private ulong selectedActivity;
        private NetworkManager activityClock;
        private bool showActivityTasks;
        private int activityShopCategory;
        // 未手动选择日期时，日历跟随区服当天。
        private DateTime? selectedCalendarDay;
        private DateTime? displayedServerDay;
        private TimeSpan? displayedOffset;

        private void OpenActivities()
        {
            activityService = ActivityService.Instance;
            if (activityClock == null)
            {
                activityService.Changed += ActivityChanged;
                activityClock = NetworkManager.Instance;
                activityClock.OnServerTimeSynced += OnActivityClockSynced;
            }
            selectedActivity = 0;
            selectedCalendarDay = null;
            showActivityTasks = false;
            activityService.Reload();
        }
        private void ActivityChanged()
        {
            if (page != null && page.activeInHierarchy && (current == Feature.Activity || current == Feature.Welfare))
                Rebuild();
        }
        private void StopActivities()
        {
            if (activityService != null) activityService.Changed -= ActivityChanged;
            if (activityClock != null) activityClock.OnServerTimeSynced -= OnActivityClockSynced;
            activityClock = null;
        }
        private void OnActivityClockSynced()
        {
            var now = activityClock.ServerNow;
            if (now?.Date == displayedServerDay && now?.Offset == displayedOffset) return;
            displayedServerDay = now?.Date;
            displayedOffset = now?.Offset;
            ActivityChanged();
        }

        private static bool IsOngoing(ActivityProtocol.ActvInfo info)
        {
            return info.Status == ActivityProtocol.ActvStatus.Ongoing;
        }

        private void ShowActivityList()
        {
            selectedActivity = 0;
            Rebuild();
        }

        private void BuildActivities(Transform d, List<ActivityProtocol.ActvInfo> ongoing, ActivityProtocol.ActvInfo chosen)
        {
            var now = NetworkManager.Instance.ServerNow;
            displayedServerDay = now?.Date;
            displayedOffset = now?.Offset;
            var service = activityService;
            bool lotteryPage = ActivityService.TemplateOf(chosen) == 7002;
            if (!string.IsNullOrEmpty(service.Status))
            {
                var feedback = Q.Text(d, "ActivityFeedback", service.Status, 200, 0, 675, 40, 22, Q.Ink);
                Q.PinBottom(feedback.rectTransform, lotteryPage ? 20f : Q.BackFooterHeight + 8f);
            }
            if (chosen == null)
            {
                if (now.HasValue)
                    BuildActivityCalendar(d, ongoing, now.Value);
                else
                    Q.Text(d, "ActivityClock", "正在同步区服时间…", 42, 20, 857, 62, 32, Q.Muted);
                return;
            }
            if (lotteryPage)
            {
                LotteryDetails(d, service, chosen);
            }
            else if (ActivityService.TemplateOf(chosen) == 7003)
            {
                ShopDetails(d, service, chosen);
            }
            else if (ActivityService.TemplateOf(chosen) == 7001 && service.SevenDay != null)
            {
                const float contentTop = 24f;
                var content = Q.Scroll(d, "ActivityDetails", 0, contentTop, 941, 690, 858);
                Q.StretchHeight((RectTransform)content.parent, contentTop, 192);
                SevenDayDetails(content, service.SevenDay, chosen.CfgId);
            }
        }
        private void SelectCalendarDay(DateTime day)
        {
            selectedCalendarDay = day;
            Rebuild();
        }

        private void BuildActivityCalendar(Transform body, List<ActivityProtocol.ActvInfo> ongoing, DateTimeOffset now)
        {
            var activityDay = selectedCalendarDay ?? now.Date;
            int weekday = ((int)activityDay.DayOfWeek + 6) % 7;
            var monday = activityDay.AddDays(-weekday);
            var sunday = monday.AddDays(6);
            var week = Q.Panel(body, "Week", 42, 20, 857, 62, new Color32(34, 64, 76, 255));
            Q.Text(week.transform, "WeekRange", monday.ToString("MM/dd") + " — " + sunday.ToString("MM/dd"),
                90, 0, 677, 62, 32, Color.white);
            var prev = Q.Button(week.transform, "PreviousWeek", "‹", 0, 0, 90, 62,
                () => SelectCalendarDay(activityDay.AddDays(-7)), null, 42);
            var next = Q.Button(week.transform, "NextWeek", "›", 767, 0, 90, 62,
                () => SelectCalendarDay(activityDay.AddDays(7)), null, 42);
            prev.GetComponentInChildren<TMP_Text>().color = next.GetComponentInChildren<TMP_Text>().color = Color.white;

            for (int i = 0; i < 7; i++)
            {
                var date = monday.AddDays(i);
                bool selected = date == activityDay;
                var day = Q.Button(body, "Day" + i, date.ToString("dd") + "\n周" + "一二三四五六日"[i],
                    42 + i * 123, 92, 119, 92, () => SelectCalendarDay(date), null, 28);
                day.image.color = selected ? Q.Jade : new Color32(216, 231, 228, 255);
                var label = day.GetComponentInChildren<TMP_Text>();
                label.color = selected ? Color.white : Q.Ink;
            }

            long start = new DateTimeOffset(activityDay, now.Offset).ToUnixTimeSeconds();
            long end = new DateTimeOffset(activityDay.AddDays(1), now.Offset).ToUnixTimeSeconds();
            var entries = ongoing.FindAll(info => (info.StartTime == 0 || info.StartTime < end)
                && (info.EndTime == 0 || info.EndTime > start));
            const float top = 208, stride = 228, height = 210;
            var list = Q.Scroll(body, "ActivityList", 42, top, 857, 1, entries.Count * stride);
            Q.StretchHeight((RectTransform)list.parent, top, Q.BackFooterHeight + 56);
            for (int i = 0; i < entries.Count; i++)
            {
                var info = entries[i];
                var row = Q.Button(list, "Activity_" + info.Id, "", 0, i * stride, 857, height, () =>
                {
                    selectedActivity = info.Id;
                    showActivityTasks = false;
                    activityShopCategory = 0;
                    activityService.Select(info);
                }, null);
                row.interactable = !activityService.Busy;
                var maskImage = row.image;
                maskImage.sprite = UIButtonSkin.GetSharedSprite();
                maskImage.type = Image.Type.Sliced;
                maskImage.color = Color.white;
                row.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                var config = GameConfig.ActvOnlineCfg.Find(info.CfgId);
                var art = Q.Rect(row.transform, "CardArt", 0, 0, 857, height).gameObject.AddComponent<Image>();
                if (!string.IsNullOrWhiteSpace(config?.CardResource))
                    art.sprite = Resources.Load<Sprite>(config.CardResource.Trim());
                if (art.sprite == null) art.sprite = Q.Sprite("scene-gate");
                Q.CoverBackground(art);
                row.targetGraphic = art;
                Q.Panel(row.transform, "Caption", 0, height - 89, 857, 89, new Color32(18, 41, 51, 218));
                var title = row.GetComponentInChildren<TMP_Text>();
                title.name = "Title";
                title.text = Name(info);
                title.color = Color.white;
                title.alignment = TextAlignmentOptions.MidlineLeft;
                title.rectTransform.anchoredPosition = new Vector2(20, -(height - 81));
                title.rectTransform.sizeDelta = new Vector2(320, 64);
                title.transform.SetAsLastSibling();
                var badge = Q.Panel(row.transform, "Status", 0, 0, 132, 46, Q.Jade);
                Q.Text(badge.transform, "Label", "进行中", 0, 0, 132, 46, 24, Color.white);
                BuildActivityTimeline((RectTransform)row.transform, info);
            }
        }

        private void BuildActivityTimeline(RectTransform header, ActivityProtocol.ActvInfo activity)
        {
            long start = activity.StartTime, end = activity.EndTime;

            var title = (RectTransform)header.Find("Title");
            title.sizeDelta = new Vector2(320, title.sizeDelta.y);
            var titleText = title.GetComponent<TMP_Text>();
            titleText.enableWordWrapping = false;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 28;
            titleText.fontSizeMax = 43;

            if (start < 0 || end < 0 || (end > 0 && end <= start)) return;
            const float timelineX = 335;
            bool timed = start > 0 && end > start;
            string from = start > 0 ? TimeText(start) : "即时开启";
            string until = end > 0 ? TimeText(end) : "长期开放";
            float top = header.rect.height - 89;
            var dates = Q.Text(header, "ActivityTimeRange", from + "  →  " + until, timelineX,
                top + (timed ? 5 : 15), 502, 53, 26, Color.white, TextAlignmentOptions.MidlineRight);
            dates.enableWordWrapping = false;
            dates.enableAutoSizing = true;
            dates.fontSizeMin = 20;
            dates.fontSizeMax = 26;
            if (!timed) return;

            var track = Q.Panel(header, "ActivityTimeTrack", timelineX, top + 61, 502, 7, new Color(1, 1, 1, .28f));
            var fill = Q.Panel(track.transform, "Elapsed", 0, 0, 0, 0, new Color32(161, 223, 193, 255)).rectTransform;
            fill.anchorMin = Vector2.zero;
            StartCoroutine(UpdateActivityTimeline(fill, start, end));
        }

        private static IEnumerator UpdateActivityTimeline(RectTransform fill, long start, long end)
        {
            var tick = new WaitForSecondsRealtime(1f);
            while (fill != null && fill.gameObject.activeInHierarchy)
            {
                var serverNow = NetworkManager.Instance.ServerNow;
                if (!serverNow.HasValue) yield break;
                long now = serverNow.Value.ToUnixTimeSeconds();
                float elapsed = Mathf.Clamp01((float)((now - start) / (double)(end - start)));
                fill.anchorMax = new Vector2(elapsed, 1f);
                yield return tick;
            }
        }

        private static string Name(ActivityProtocol.ActvInfo a) => GameConfig.ActvOnlineCfg.Get(a.CfgId).DisplayName;
        private static Image ActivityResource(Transform parent, string name, string file, float x, float y, float w, float h)
        {
            var sprite = Resources.Load<Sprite>("UI/ActivityReferenceV2/" + file);
            if (sprite == null)
                return null;
            var image = Q.Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = image.type != Image.Type.Sliced;
            return image;
        }
        private static Button ActivityButton(Transform parent, string name, string label, float x, float y, float w, float h,
                                             UnityEngine.Events.UnityAction action, bool primary = true, int size = 26)
        {
            string style = action == null ? "button_disabled" : primary ? "button_primary" : "button_secondary";
            return Q.Button(parent, name, label, x, y, w, h, action, style, size);
        }
        private static string TimeText(long ts)
        {
            try
            {
                var now = NetworkManager.Instance.ServerNow;
                return now.HasValue ? DateTimeOffset.FromUnixTimeSeconds(ts).ToOffset(now.Value.Offset).ToString("yyyy-MM-dd HH:mm") : "—";
            }
            catch
            {
                return "—";
            }
        }
        private static void ActivityItemIcon(Transform parent, string key, float x, float y, float size)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (key.StartsWith("item_", StringComparison.Ordinal))
                ActivityResource(parent, "ActivityItemIcon", key, x, y, size, size);
            else if (Q.Sprite(key) != null)
                Q.Icon(parent, key, x, y, size, size);
        }
        private string RewardIcon(int? group)
        {
            var reward = GameConfig.ActvRewardCfg.Rows.FirstOrDefault(row => row.GroupID == group);
            if (reward == null) return null;
            if (reward.RewardType == 1) return GameConfig.ActvItemCfg.Get(reward.RewardID).IconKey;
            return reward.RewardType == 2 ? GameConfig.BattleEquipCfg.Get(reward.RewardID).ActivityIcon : null;
        }
        private void SevenDayDetails(Transform d, ActivityProtocol.SevenDayLoginData state, int configId)
        {
            if (state == null)
                return;
            int days = GameConfig.ActvOnlineCfg.Get(configId).SignDays;
            Q.Text(d, "LoginDescription", "累计登录 " + days + " 天", 55, 15, 831, 45, 26, Q.Ink);
            for (int i = 0; i < days; i++)
            {
                float y = 82 + i * 86;
                var row = Q.Rect(d, "DayRow" + i, 55, y, 831, 86);
                Q.Text(row, "Day", "第 " + (i + 1) + " 天", 0, 12, 152, 58, 28, Q.Jade, TextAlignmentOptions.MidlineLeft);
                Q.Text(row, "State", i < state.LoginDays ? Q.Labels.LoginReached : Q.Labels.Locked, 620, 12, 211, 58, 24, i < state.LoginDays ? Q.Jade : Q.Muted, TextAlignmentOptions.MidlineRight);
            }
            Q.Text(d, "LoginProgress", "登录进度  " + state.LoginDays + " / " + days, 55, 106 + 86 * days, 400, 55, 27, Q.Ink, TextAlignmentOptions.MidlineLeft);
            Q.Text(d, "LoginReset", "下次刷新  " + TimeText(state.NextResetTime), 455, 106 + 86 * days, 431, 55, 22, Q.Muted, TextAlignmentOptions.MidlineRight);
            var progressLine = Q.Rect(d, "ProgressLine", 305, 201 + 86 * days, 324, 3).gameObject.AddComponent<Image>();
            progressLine.color = Q.LineColor;
            progressLine.raycastTarget = false;
            for (int i = 0; i < days; i++)
            {
                Q.Text(d, "Progress" + i, "●", 285 + i * 324f / Mathf.Max(1, days - 1), 180 + 86 * days, 46, 46, 24, i < state.LoginDays ? Q.Jade : Q.Muted);
            }
        }
        private void LotteryDetails(Transform d, ActivityService service, ActivityProtocol.ActvInfo chosen)
        {
            var state = service.Lottery;
            if (state == null)
                return;
            if (state.ActvId != chosen.Id) return;
            var online = chosen == null ? null : GameConfig.ActvOnlineCfg.Find(chosen.CfgId);
            var lottery = online == null ? null : GameConfig.ActvTaskLotteryCfg.Find(online.ContentID);
            var pool = lottery == null ? null : GameConfig.ActvLotteryPoolCfg.Find(lottery.LotteryPoolID);
            const float tabY = 24f;
            Q.Tab(d, "PrizesTab", "奖励预览", 55, tabY, 415, !showActivityTasks, () => { showActivityTasks = false; Rebuild(); });
            Q.Tab(d, "ToggleTasks", "修行任务", 470, tabY, 416, showActivityTasks, () => { showActivityTasks = true; Rebuild(); });
            var prizes = GameConfig.ActvLotteryRewardCfg.Rows.Where(x => x.GroupID == pool?.RewardGroupID).ToArray();
            bool open = chosen.Status == ActivityProtocol.ActvStatus.Ongoing && !service.Busy && state.PendingRewards == 0 && pool != null;
            float listTop = tabY + 99;
            int rows = showActivityTasks ? state.Tasks.Count : Mathf.CeilToInt((prizes?.Length ?? 0) / 4f);
            float contentHeight = rows * (showActivityTasks ? 140 : 211);
            float listHeight = Mathf.Min(contentHeight, 472);
            var list = Q.Scroll(d, showActivityTasks ? "Tasks" : "Prizes", 55, listTop, 831, listHeight, contentHeight);
            if (!showActivityTasks && prizes != null)
                for (int i = 0; i < prizes.Length; i++)
                {
                    int col = i % 4, row = i / 4;
                    float x = (831 - Mathf.Min(prizes.Length, 4) * 208 + 18) * .5f + col * 208, y = row * 211;
                    ActivityItemIcon(list, RewardIcon(prizes[i].RewardGroupID), x + 27, y + 5, 136);
                    Q.Text(list, "PrizeLabel" + i, Rewards(prizes[i].RewardGroupID), x + 5, y + 143, 180, 48, 20, Q.Ink);
                }
            if (!showActivityTasks && pool != null)
            {
                float costTop = listTop + listHeight + 26;
                Q.Divider(d, 55, costTop, 831);
                ActivityItemIcon(d, GameConfig.ActvItemCfg.Get(pool.CostItemID).IconKey, 65, costTop + 20, 54);
                Q.Text(d, "DrawCost", ItemName(pool.CostItemID), 135, costTop + 17, 470, 56, 27, Q.Ink, TextAlignmentOptions.MidlineLeft);
                DrawButtons(d, service, pool, open, costTop + 107);
            }
            if (!showActivityTasks)
                return;
            Q.StretchHeight((RectTransform)list.parent, listTop, Q.BackFooterHeight + 16f);
            for (int i = 0; i < state.Tasks.Count; i++)
            {
                var task = state.Tasks[i];
                var cfg = GameConfig.ActvTaskCfg.Find(task.TaskId);
                float y = i * 140;
                Q.Text(list, "TaskName" + i,
                       (cfg?.Name ?? "任务 #" + task.TaskId) + "  " + task.Progress + "/" + cfg?.Target, 0, y + 6,
                       525, 53, 28, Q.Ink, TextAlignmentOptions.MidlineLeft);
                Q.Text(list, "TaskReward" + i, cfg?.Description + " · " + Rewards(cfg?.RewardGroupID), 0, y + 60, 525, 59, 23, Q.Muted, TextAlignmentOptions.MidlineLeft);
                if (task.Status == 1 || task.Status == 2)
                    Q.Icon(list, task.Status == 2 ? "claim-done" : "claim-ready", 540, y + 36, 56, 56);
                ActivityButton(list, "Claim" + i,
                               task.Status == 2   ? Q.Labels.Claimed
                               : task.Status == 1 ? Q.Labels.Claim
                                                  : "进行中",
                               610, y + 25, 170, 76, open && task.Status == 1 ? (UnityEngine.Events.UnityAction)(() => service.Claim(task.TaskId)) : null,
                               true, 24);
            }
        }
        private void ShopDetails(Transform d, ActivityService service, ActivityProtocol.ActvInfo chosen)
        {
            var state = service.Shop;
            if (state == null)
                return;
            var online = GameConfig.ActvOnlineCfg.Find(chosen.CfgId);
            var shop = online == null ? null : GameConfig.ActvShopCfg.Find(online.ContentID);
            var categories = GameConfig.ShopCategoryCfg.Rows;
            if (categories.Count > 0 && !GameConfig.ShopCategoryCfg.TryGet(activityShopCategory, out _)) activityShopCategory = categories[0].CfgID;
            float categoryWidth = 831f / Mathf.Max(1, categories.Count);
            for (int c = 0; c < categories.Count; c++)
            {
                int selectedCategory = categories[c].CfgID;
                ActivityButton(d, "ShopCategory" + c, categories[c].Name, 55 + c * categoryWidth, 24, categoryWidth - 6, 65,
                               () =>
                               {
                                   activityShopCategory = selectedCategory;
                                   Rebuild();
                               },
                               activityShopCategory == selectedCategory, 24);
            }
            var displayedGoods = state.Goods
                                     .Where(g =>
                                            {
                                                var definition = GameConfig.ActvShopGoodsCfg.Find(g.GoodsId);
                    return definition != null && definition.GroupID == shop?.GoodsGroupID && definition.CategoryID == activityShopCategory;
                                            })
                                     .ToArray();
            if (displayedGoods.Length == 0) return;
            var list = Q.Scroll(d, "Goods", 55, 114, 831, 1, displayedGoods.Length * 180);
            Q.StretchHeight((RectTransform)list.parent, 114, 192);
            for (int i = 0; i < displayedGoods.Length; i++)
            {
                var item = displayedGoods[i];
                var cfg = GameConfig.ActvShopGoodsCfg.Get(item.GoodsId);
                float y = i * 180;
                if (cfg != null)
                    ActivityItemIcon(list, RewardIcon(cfg.RewardGroupID), 0, y + 20, 116);
                int limit = cfg?.Limit ?? 0;
                Q.Text(list, "GoodsName" + i, cfg?.Name ?? "商品配置不可用", 140, y + 17, 461, 45, 30, Q.Ink, TextAlignmentOptions.MidlineLeft);
                string description =
                    cfg == null ? ""
                                : Rewards(cfg.RewardGroupID) + "\n" +
                                      (limit == 0 ? "不限购" : "限购  " + item.Bought + "/" + limit + (cfg.LimitResetType == 1 ? " · 每日" : " · 本期"));
                Q.Text(list, "GoodsText" + i, description, 140, y + 65, 461, 80, 22, Q.Ink, TextAlignmentOptions.MidlineLeft);
                if (cfg != null)
                {
                    ActivityItemIcon(list, GameConfig.ActvItemCfg.Get(cfg.CostItemID).IconKey, 643, y + 13, 42);
                    Q.Text(list, "Price" + i, (cfg.CostCount * cfg.PurchaseCount).ToString(), 691, y + 15, 140, 42, 27, Q.Cinnabar);
                }
                bool buy = cfg != null && cfg.PurchaseCount > 0 && chosen.Status == ActivityProtocol.ActvStatus.Ongoing && !service.Busy && !state.Pending &&
                           (limit == 0 || item.Bought <= limit - cfg.PurchaseCount);
                ActivityButton(list, "Buy" + i, cfg == null || cfg.PurchaseCount == 1 ? Q.Labels.ShopBuy : "兑换 ×" + cfg.PurchaseCount, 646, y + 78, 185, 65,
                               buy ? (UnityEngine.Events.UnityAction)(() => service.Buy(item.GoodsId, cfg.PurchaseCount)) : null, true, 26);
            }
        }
        private static void DrawButtons(Transform d, ActivityService service, XiuXian.Config.Rows.ActvLotteryPoolCfgRow pool, bool open, float y)
        {
            float width = 831f / Mathf.Max(1, pool.DrawCounts.Length);
            for (int i = 0; i < pool.DrawCounts.Length; i++)
            {
                int count = pool.DrawCounts[i];
                string label = count + "次寻宝 · " + ((long)pool.CostCount * count);
                ActivityButton(d, "Draw" + count, label, 55 + width * i, y, width - 8, 90,
                    open ? (UnityEngine.Events.UnityAction)(() => service.Draw(count)) : null, i > 0, 30);
            }
        }

        private string ItemName(int id) => GameConfig.ActvItemCfg.Find(id)?.Name ?? "道具 #" + id;
        private string Rewards(int? group)
        {
            var rows = GameConfig.ActvRewardCfg.Rows.Where(x => x.GroupID == group).ToArray();
            return rows == null || rows.Length == 0
                       ? "奖励配置不可用"
                       : string.Join("、", rows.Select(x => (x.RewardType == 1
                                                                 ? ItemName(x.RewardID)
                                                                 : GameConfig.BattleEquipCfg.Find(x.RewardID)?.Name ??
                                                                       "装备 #" + x.RewardID) +
                                                            " ×" + x.Count));
        }
    }
}
