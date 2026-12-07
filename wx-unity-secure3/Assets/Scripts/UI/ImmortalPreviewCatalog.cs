using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Config;

namespace XiuXian.Core
{
    // 独立美术预览展示正式配置中的定义，不生成玩家库存、任务进度或奖励记录。
    internal static class ImmortalPreviewCatalog
    {
        internal enum Page { Character, Cultivation, Equipment, Inventory, Talents, SoulJade, Battle, Tasks, Sect, Events, Gifts, Partners, Ranking, Estate }

        private static IEnumerable<(string name, string detail, string art)> Entries(Page page)
        {
            switch (page)
            {
                case Page.Character:
                    foreach (var r in GameConfig.CharacterAppearanceCfg.Rows) yield return (r.Name, r.Title, r.Figure);
                    break;
                case Page.Cultivation:
                    foreach (var r in GameConfig.CultivationPillCfg.Rows) yield return (GameConfig.ItemCfg.Get(r.CfgID).Name, $"服用收益  +{r.Gain}", GameConfig.ItemCfg.Get(r.CfgID).IconKey);
                    foreach (var r in GameConfig.CultivationRealmCfg.Rows) yield return (r.Name, $"修为上限  {r.Required}\n每分钟修为  +{r.PerMinute}", "");
                    break;
                case Page.Inventory:
                    foreach (var r in GameConfig.ActvItemCfg.Rows) yield return (r.Name, "", r.IconKey);
                    foreach (var r in GameConfig.CultivationPillCfg.Rows) yield return (GameConfig.ItemCfg.Get(r.CfgID).Name, $"服用收益  +{r.Gain}", GameConfig.ItemCfg.Get(r.CfgID).IconKey);
                    goto case Page.Equipment;
                case Page.Equipment:
                    foreach (var r in GameConfig.BattleEquipCfg.Rows) yield return (GameConfig.ItemCfg.Get(r.CfgID).Name, GameConfig.EquipmentSlotCfg.Get(r.Slot).Name + " · " + r.Rarity, GameConfig.ItemCfg.Get(r.CfgID).IconKey);
                    break;
                case Page.Talents:
                    foreach (var r in GameConfig.TalentNodeCfg.Rows) yield return (r.Name, $"{GameConfig.TalentBranchCfg.Get(r.BranchID).Name}\n{r.Effect}\n修习消耗  {r.PointCost} 天赋点", r.IconKey);
                    break;
                case Page.SoulJade:
                    foreach (var r in GameConfig.SoulJadeCfg.Rows) yield return (GameConfig.ItemCfg.Get(r.CfgID).Name, r.Rarity, GameConfig.ItemCfg.Get(r.CfgID).IconKey);
                    foreach (var r in GameConfig.SoulJadeLevelCfg.Rows) yield return ($"魂玉等级 {r.CfgID}", $"升级消耗  {r.UpgradeCost}\n洗炼消耗  {r.RefineCost}", "");
                    break;
                case Page.Battle:
                    foreach (var r in GameConfig.TrailBossCfg.Rows) yield return (r.Name, GameConfig.BattleStageDisplayCfg.Get(r.StageID).Scene, "");
                    break;
                case Page.Tasks:
                    foreach (var r in GameConfig.TaskCfg.Rows)
                    {
                        var detail = r.Description;
                        foreach (var reward in r.Rewards) detail += $"\n{GameConfig.ItemCfg.Get(reward.ID).Name} × {reward.Count}";
                        yield return (r.Name, detail, r.IconKey);
                    }
                    break;
                case Page.Sect:
                    foreach (var r in GameConfig.SectMenuCfg.Rows) yield return (r.Name, GameConfig.FeatureMenuCfg.Get((int)LobbyFeaturePanel.Feature.Sect).EmptyText, r.Icon);
                    break;
                case Page.Events:
                    foreach (var r in GameConfig.ActvOnlineCfg.Rows) yield return (r.DisplayName, r.SignDays > 0 ? $"累计登录 {r.SignDays} 天" : "", r.CardResource);
                    break;
                case Page.Gifts:
                    foreach (var r in GameConfig.ActvRewardCfg.Rows)
                    {
                        var item = GameConfig.ItemCfg.Find(r.RewardID);
                        yield return (item?.Name ?? r.RewardID.ToString(), $"奖励组 {r.GroupID}  × {r.Count}", item?.IconKey);
                    }
                    break;
                case Page.Partners:
                    var partner = GameConfig.FeatureMenuCfg.Get((int)LobbyFeaturePanel.Feature.Partner);
                    yield return (partner.Name, partner.EmptyText, partner.Art);
                    break;
                case Page.Ranking:
                case Page.Estate:
                    var feature = page == Page.Estate ? LobbyFeaturePanel.Feature.Estate : LobbyFeaturePanel.Feature.Rank;
                    var description = GameConfig.FeatureMenuCfg.Get((int)feature).EmptyText;
                    foreach (var r in GameConfig.FeatureTabCfg.Rows.Where(t => t.Page == feature.ToString()).OrderBy(t => t.TabID))
                        yield return (r.Name, description, r.Icon);
                    break;
            }
        }

        internal static void Draw(Transform body, Page page, Color accent, Color surface, Func<string,float,float,float,float,Transform> card)
        {
            var rows = Entries(page).ToArray();
            if (rows.Length == 0) return;
            var list = FeaturePageKit.Scroll(body, "Definitions", 0, 0, 620, 660, Mathf.Max(660, rows.Length * 84));
            var detail = card("Definition", 655, 0, 675, 660);
            var art = FeaturePageKit.Rect(detail, "Art", 162, 25, 350, 335).gameObject.AddComponent<Image>();
            art.preserveAspect = true;
            var title = FeaturePageKit.Text(detail, "Name", "", 42, 380, 590, 70, 37, accent);
            var text = FeaturePageKit.Text(detail, "Description", "", 42, 460, 590, 169, 26);
            void Select(int index)
            {
                var row = rows[index];
                title.text = row.name;
                text.text = row.detail;
                art.sprite = string.IsNullOrEmpty(row.art) ? null : row.art.Contains("/")
                    ? Resources.Load<Sprite>(row.art) : QuietInkUI.Sprite(row.art);
                art.enabled = art.sprite != null;
            }
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                FeaturePageKit.Button(list, "Row" + i, rows[i].name, 0, i * 84, 595, 76, surface, () => Select(index));
            }
            Select(0);
        }
    }
}
