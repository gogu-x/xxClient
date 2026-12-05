using System.Linq;
using XiuXian.Config;
using System.Collections.Generic;

namespace XiuXian.Core
{
    /// <summary>当前 Vampire 骨架的施法片段及原片段出手时刻（秒）。</summary>
    public static class VampireSpellMotions
    {
        public readonly struct Motion
        {
            public readonly string Name, Source;
            public readonly float Release;
            public Motion(string name, string source, float release)
            { Name = name; Source = source; Release = release; }
        }

        // 用当前角色采样手部相对髋部的轨迹：前推、扫过正前方、合掌、落掌或抬手顶点。
        // 长时间持续施法和仪式素材留在 ArtSource，不压进当前短技能窗口。
        public static IReadOnlyList<Motion> All => motions ??= SpellMotions();
        private static IReadOnlyList<Motion> motions;
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => motions = null;

        private static IReadOnlyList<Motion> SpellMotions() => System.Array.AsReadOnly(GameConfig.SpellMotionCfg.Rows
            .Select(row => new Motion(row.Name, row.Source, row.Release)).ToArray());
    }
}
