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
        public static readonly IReadOnlyList<Motion> All = System.Array.AsReadOnly(new[] {
            new Motion("CastIdle", "standing idle", 0f),
            new Motion("CastForward", "Standing 1H Magic Attack 01", .95f),
            new Motion("CastSweep", "Standing 1H Magic Attack 02", .65f),
            new Motion("CastUpward", "Standing 1H Magic Attack 03", .90f),
            new Motion("CastPush", "Standing 2H Magic Attack 01", 1.35f),
            new Motion("CastPushTwist", "Standing 2H Magic Attack 02", 1.45f),
            new Motion("CastDrive", "Standing 2H Magic Attack 03", 1.13f),
            new Motion("CastLunge", "Standing 2H Magic Attack 04", 1.00f),
            new Motion("CastWeave", "Vampire A Lusth@Spell Casting", 1.40f),
            new Motion("CastSeal", "Standing 2H Magic Attack 05", 2.25f),
            new Motion("CastGround", "Standing 2H Magic Area Attack 01", 1.43f),
            new Motion("CastBurst", "Standing 2H Magic Area Attack 02", 1.88f),
            new Motion("CastBless", "standing 1H cast spell 01", .78f),
            new Motion("CastRestore", "Standing 2H Cast Spell 01", 1.43f),
            new Motion("CastHeal", "Vampire A Lusth@Magic Heal", 1f),
            new Motion("CastWard", "Vampire A Lusth@Wide Arm Spell Casting", 1.72f),
            new Motion("CastPower", "Vampire A Lusth@Sword And Shield Power Up", .72f)
        });
    }
}
