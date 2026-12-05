using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using XiuXian.Config;
using XiuXian.Config.Rows;

namespace XiuXian.Core
{
    public static class BattleStatusPresentationCatalog
    {
        [Flags]
        public enum SkillEffects { None = 0, Damage = 1, Heal = 2, Stun = 4, Silence = 8, Dot = 16, Hot = 32, Attribute = 64 }

        private static int Id(string value) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? id : 0;

        public static int GetStatusKind(string id) => GameConfig.BattleStatusCfg.Find(Id(id))?.Kind ?? 0;
        public static int GetSkillCooldown(string id) => GameConfig.BattleSkillCfg.Find(Id(id))?.Cooldown ?? 0;
        public static int GetSkillTargetRule(string id) => GameConfig.BattleSkillCfg.Find(Id(id))?.TargetRule ?? 0;
        public static bool IsStunStatus(string id) => GetStatusKind(id) == 1;
        public static bool SkillAppliesStun(string id) => (GetSkillEffects(id) & SkillEffects.Stun) != 0;
        public static IEnumerable<int> DamageSkillIds => GameConfig.BattleSkillCfg.Rows
            .Where(row => (Effects(row) & SkillEffects.Damage) != 0).Select(row => row.CfgID);

        public static SkillEffects GetSkillEffects(string id) => Effects(GameConfig.BattleSkillCfg.Find(Id(id)));

        private static SkillEffects Effects(BattleSkillCfgRow skill)
        {
            var flags = SkillEffects.None;
            if (skill == null) return flags;
            foreach (var effect in skill.Effects)
            {
                flags |= effect.Typ switch {
                    "battle_damage" => SkillEffects.Damage,
                    "battle_heal" => SkillEffects.Heal,
                    "battle_status" => (SkillEffects)(1 << (GameConfig.BattleStatusCfg.Get(effect.ID).Kind + 1)),
                    _ => throw new InvalidDataException($"技能 {skill.CfgID} 的效果类型未知 {effect.Typ}")
                };
            }
            return flags;
        }
    }
}
