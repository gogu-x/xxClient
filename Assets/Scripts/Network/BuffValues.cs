using System.Collections.Generic;
using XiuXian.Config;

namespace XiuXian.Network
{
    /// <summary>把服务端下发的属性词条列表换算成界面需要的数值，词条含义来自 BuffCfg。</summary>
    public static class BuffValues
    {
        /// <summary>BuffCfg.value_type 的固定值类型。</summary>
        public const int FlatType = 1;

        /// <summary>BuffCfg.value_type 的千分比类型。</summary>
        public const int PermilleType = 2;

        /// <summary>BuffCfg.attr 的属性编号：生命、攻击、防御、速度。</summary>
        public const int Hp = 1, Attack = 2, Defense = 3, Speed = 4;

        /// <summary>返回属性词条作用的战斗属性显示名，例如“攻击”；词条未配置时返回编号。</summary>
        public static string AttributeName(int buffId)
        {
            var buff = GameConfig.BuffCfg.Find(buffId);
            return buff == null ? buffId.ToString() : GameConfig.BattleAttributeDisplayCfg.Find(buff.Attr)?.Name ?? buff.Name;
        }

        /// <summary>汇总词条中作用于指定属性、指定数值类型的数值。</summary>
        public static long Sum(IEnumerable<BuffValue> buffs, int attr, int valueType)
        {
            long total = 0;
            if (buffs == null) return total;
            foreach (var buff in buffs)
            {
                var config = GameConfig.BuffCfg.Find(buff.BuffId);
                if (config != null && config.Attr == attr && config.ValueType == valueType) total += buff.Value;
            }
            return total;
        }

        /// <summary>汇总词条中作用于指定属性的固定值。</summary>
        public static long Flat(IEnumerable<BuffValue> buffs, int attr) => Sum(buffs, attr, FlatType);

        /// <summary>汇总词条中作用于指定属性的千分比，100 表示提升 10%。</summary>
        public static long PermilleOf(IEnumerable<BuffValue> buffs, int attr) => Sum(buffs, attr, PermilleType);
    }
}
