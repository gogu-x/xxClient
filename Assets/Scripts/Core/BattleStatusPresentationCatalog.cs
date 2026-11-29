using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// Only classifies presentation from the exported battle configuration. It does not
    /// infer control duration or change authoritative combat events.
    /// </summary>
    public static class BattleStatusPresentationCatalog
    {
        public const int SchemaVersion = 5;
        public const string ResourcePath = "BattleStatusPresentationCatalog";

        [Flags]
        public enum SkillEffects { None = 0, Damage = 1, Heal = 2, Stun = 4, Silence = 8, Dot = 16, Hot = 32, Attribute = 64 }

        [Serializable]
        public sealed class SkillEntry { public int id; public int effects; public int targetRule; public int cooldown; }

        [Serializable]
        public sealed class StatusEntry { public int id; public int kind; }

        [Serializable]
        public sealed class CatalogData
        {
            public int schemaVersion;
            public string sourceFingerprint;
            public int statusCount;
            public int skillCount;
            public int[] stunStatusIds;
            public int[] stunSkillIds;
            public StatusEntry[] statuses;
            public SkillEntry[] skills;
        }

        private static bool _loaded;
        private static readonly HashSet<int> StunStatuses = new();
        private static readonly HashSet<int> StunSkills = new();
        private static readonly Dictionary<int, SkillEntry> Skills = new();
        private static readonly Dictionary<int, int> StatusKinds = new();

        public static int GetStatusKind(string statusId)
        {
            EnsureLoaded();
            return TryConfigId(statusId, out int id) && StatusKinds.TryGetValue(id, out int kind) ? kind : 0;
        }

        public static SkillEffects GetSkillEffects(string skillId)
        {
            EnsureLoaded();
            return TryConfigId(skillId, out int id) && Skills.TryGetValue(id, out var skill) ? (SkillEffects)skill.effects : SkillEffects.None;
        }

        public static int GetSkillTargetRule(string skillId)
        {
            EnsureLoaded();
            return TryConfigId(skillId, out int id) && Skills.TryGetValue(id, out var skill) ? skill.targetRule : 0;
        }

        public static int GetSkillCooldown(string skillId)
        {
            EnsureLoaded();
            return TryConfigId(skillId, out int id) && Skills.TryGetValue(id, out var skill) ? skill.cooldown : 0;
        }

        public static bool IsStunStatus(string statusId)
        {
            EnsureLoaded();
            return TryConfigId(statusId, out int id) && StunStatuses.Contains(id);
        }

        public static bool SkillAppliesStun(string skillId)
        {
            EnsureLoaded();
            return TryConfigId(skillId, out int id) && StunSkills.Contains(id);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _loaded = false;
            StatusKinds.Clear();
            StunStatuses.Clear();
            StunSkills.Clear();
            Skills.Clear();
        }

        private static bool TryConfigId(string value, out int id) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                var asset = Resources.Load<TextAsset>(ResourcePath);
                if (asset == null) throw new InvalidOperationException("exported resource is missing");
                var data = JsonUtility.FromJson<CatalogData>(asset.text);
                if (data == null || data.schemaVersion != SchemaVersion ||
                    string.IsNullOrEmpty(data.sourceFingerprint) || data.statusCount <= 0 ||
                    data.skillCount <= 0 || data.stunStatusIds == null || data.stunSkillIds == null ||
                    data.statuses == null || data.statuses.Length != data.statusCount ||
                    data.skills == null || data.skills.Length != data.skillCount)
                {
                    throw new InvalidOperationException("exported resource has an invalid schema");
                }
                foreach (var entry in data.statuses)
                {
                    if (entry == null || entry.id <= 0 || entry.kind < 1 || entry.kind > 5 || StatusKinds.ContainsKey(entry.id))
                        throw new InvalidOperationException("invalid status presentation entry");
                    StatusKinds.Add(entry.id, entry.kind);
                }
                foreach (int id in data.stunStatusIds)
                {
                    if (id <= 0 || !StunStatuses.Add(id))
                        throw new InvalidOperationException("invalid or duplicate stun status ID");
                }
                foreach (int id in data.stunSkillIds)
                {
                    if (id <= 0 || !StunSkills.Add(id))
                        throw new InvalidOperationException("invalid or duplicate stun skill ID");
                }
                foreach (var skill in data.skills)
                {
                    if (skill == null || skill.id <= 0 || skill.effects <= 0 || (skill.effects & ~127) != 0 || skill.targetRule <= 0 || skill.cooldown < 0 || Skills.ContainsKey(skill.id))
                        throw new InvalidOperationException("invalid or duplicate skill presentation entry");
                    Skills.Add(skill.id, skill);
                }
            }
            catch (Exception exception)
            {
                StatusKinds.Clear();
                StunStatuses.Clear();
                StunSkills.Clear();
                Skills.Clear();
                Debug.LogError("[BattleStatusPresentationCatalog] " + exception.Message +
                    "; regenerate with Tools/XiuXian/更新战斗状态表现配置. Control classification is disabled.");
            }
        }
    }
}
