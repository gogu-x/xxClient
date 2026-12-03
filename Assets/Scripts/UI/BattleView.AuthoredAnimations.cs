using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using System.Collections.Generic;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        internal const string HeroModelPath = "Characters/DreyarHero/Dreyar";
        private const string StoneKingModelPath = "Characters/MixamoMonsters/StoneKing/StoneKing";
        private static readonly string[] MonsterModels =
            { "Goblin", "Parasite", "Brute", "Nightshade", "Zombiegirl", "Copzombie", "Maw", "Vampire" };

        private static float SoloMonsterScale(string unitId)
        {
            // Battle names defenders monster-{config ID}-{slot}. In groups 1–20
            // the sole member occupies slot 1 and has the same config ID as the group.
            const string prefix = "monster-";
            if (!unitId.StartsWith(prefix, System.StringComparison.Ordinal) ||
                !unitId.EndsWith("-1", System.StringComparison.Ordinal)) return 1f;
            int length = unitId.Length - prefix.Length - 2;
            return length > 0 && int.TryParse(unitId.Substring(prefix.Length, length), out int id) &&
                id >= 1 && id <= 20 ? 1.2f : 1f;
        }

        private static string MonsterModelPath(string unitId, int boss)
        {
            // On the trail the site owns the appearance; a direct tower battle uses its server unit ID.
            if (boss == 0 || (boss < 0 && unitId == "monster-1-1")) return StoneKingModelPath;
            int index = boss;
            if (index < 0)
            {
                // Consecutive monster configurations and slots use different silhouettes.
                var parts = unitId.Split('-');
                if (parts.Length >= 3 && int.TryParse(parts[parts.Length - 2], out int floor) &&
                    int.TryParse(parts[parts.Length - 1], out int slot))
                    index = (int)(((long)floor + slot) % MonsterModels.Length);
                else
                {
                    uint hash = 0;
                    foreach (char c in unitId) hash = unchecked(hash * 31 + c);
                    index = (int)(hash % MonsterModels.Length);
                }
            }
            string model = MonsterModels[Mathf.Abs(index) % MonsterModels.Length];
            return "Characters/MixamoMonsters/" + model + "/" + model;
        }

        private static AnimationClipPlayable CreateMotion(PlayableGraph graph, AnimationClip clip)
        {
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            playable.SetApplyPlayableIK(false);
            return playable;
        }

        private static void PrepareAuthoredAnimations(UnitVisual unit, AnimationClip[] clips, bool walking)
        {
            AnimationClipPlayable Motion(string name)
            {
                var clip = System.Array.Find(clips, candidate => candidate.name == name);
                if (clip == null) throw new System.InvalidOperationException("Missing battle animation " + name + " for " + unit.UnitId);
                return CreateMotion(unit.AttackGraph, clip);
            }

            bool hero = !unit.IsDefender;
            unit.HasAuthoredAttacks = hero;
            unit.HasAuthoredIdle = true;
            unit.BasicMotion = Motion(hero ? "BasicAttack" : "Strike");
            unit.SkillMotion = Motion(hero ? "OffensiveSkill" : "Heavy");
            unit.SupportMotion = hero ? Motion("CastBless") : unit.SkillMotion;
            unit.FollowUpMotion = hero ? CreateMotion(unit.AttackGraph,
                Resources.Load<AnimationClip>("BattleAnimations/RightHandAxeDrive")) : unit.BasicMotion;
            if (hero) unit.SweepMotion = Motion("SpinSweep");
            unit.IdleClip = Motion(hero ? "CastIdle" : "Idle");
            unit.GuardMotion = Motion(hero ? "AxeGuard" : "Idle");
            unit.DeathMotion = Motion(hero ? "DeathForward" : "Death");
            unit.Locomotion = Motion(hero ? (walking ? "HeroWalk" : "HeroRun") : "Move");
            unit.AttackClip = unit.BasicMotion;
            unit.AttackClipDuration = unit.AttackClip.GetAnimationClip().length;
            unit.AttackClipReleaseNormalized = hero ? 26f / 56f : .42f;
        }

        private static void ConnectActionMotion(UnitVisual unit, AnimationClipPlayable clip)
        {
            unit.AttackMixer.DisconnectInput(1);
            unit.AttackGraph.Connect(clip, 0, unit.AttackMixer, 1);
        }

        private static bool RequiresAttackMotion(global::BattleEvent action)
        {
            if (action.BasicAttack) return true;
            var effects = BattleStatusPresentationCatalog.GetSkillEffects(action.SkillId);
            // 未收录的技能保留原有出招；已知纯回血/加状态只显示生效反馈。
            return effects == BattleStatusPresentationCatalog.SkillEffects.None ||
                (effects & BattleStatusPresentationCatalog.SkillEffects.Damage) != 0;
        }

        private void ConfigureSkillMotion(UnitVisual unit, global::BattleEvent action, List<UnitVisual> targets)
        {
            unit.IsBasicAttack = action.BasicAttack;
            unit.SwingAction = action.Action;
            unit.SweepAttack = !action.BasicAttack && (targets.Count > 1 || action.TargetIds.Count > 1 ||
                BattleStatusPresentationCatalog.GetSkillTargetRule(action.SkillId) == (int)global::TargetRule.EnemyAll);
            unit.MotionStyle = ClassifyAttackStyle(unit, action, targets);
            unit.SkillKind = ResolveSkillKind(action.SkillId, targets.Count);
            unit.UseAxeThrust = false;
            if (unit.HasAuthoredAttacks && !action.BasicAttack && !unit.SweepAttack &&
                unit.MotionStyle != AttackStyle.Support && !unit.AlternateGestures.Add(action.SkillId))
            {
                unit.AlternateGestures.Remove(action.SkillId);
                unit.UseAxeThrust = true;
            }
        }

        private void SelectAttackMotion(UnitVisual unit)
        {
            if (!unit.AttackGraph.IsValid()) return;
            bool support = !unit.IsBasicAttack && unit.MotionStyle == AttackStyle.Support;
            unit.EdgeRoll = 0f;
            unit.SpellGesture = support && unit.HasAuthoredAttacks;
            unit.HasAuthoredAction = true;
            if (support)
            {
                unit.AttackClip = unit.SupportMotion;
                unit.AttackClipReleaseNormalized = unit.SpellGesture
                    ? .78f / unit.SupportMotion.GetAnimationClip().length : .40f;
            }
            else if (unit.HasAuthoredAttacks)
            {
                bool sweep = unit.IsBasicAttack ? unit.ComboBeat == 0 : unit.SweepAttack;
                bool thrust = unit.IsBasicAttack ? unit.ComboBeat == 1 : unit.UseAxeThrust;
                bool spin = sweep && !unit.IsBasicAttack;
                unit.AttackClip = spin ? unit.SweepMotion : sweep ? unit.BasicMotion : thrust ? unit.FollowUpMotion : unit.SkillMotion;
                // Contact frames of the retargeted axe sweep, thrust and leaping chop.
                unit.AttackClipReleaseNormalized = spin ? 42f / 86f : sweep ? 26f / 56f : thrust ? 24f / 80f : 59f / 128f;
            }
            else
            {
                unit.AttackClip = unit.IsBasicAttack ? unit.BasicMotion : unit.SkillMotion;
                // The hammer makes contact on frames 13/32 (strike) and 31/65 (heavy), counting from 1.
                if (unit.UsesStoneHammer)
                    unit.AttackClipReleaseNormalized = unit.IsBasicAttack ? 12f / 31f : 30f / 64f;
                else
                    unit.AttackClipReleaseNormalized = unit.IsDefender ? .42f : .40f;
            }
            ConnectActionMotion(unit, unit.AttackClip);
            unit.AttackClipDuration = unit.AttackClip.GetAnimationClip().length;
        }

        private void SampleAuthoredDeath(UnitVisual unit, float elapsed)
        {
            unit.IdleClip.SetTime(0f);
            unit.DeathMotion.SetTime(Mathf.Clamp(elapsed, 0f, unit.DeathMotion.GetAnimationClip().length));
            unit.AttackMixer.SetInputWeight(0, 0f);
            unit.AttackMixer.SetInputWeight(1, 1f);
            unit.AttackMixer.SetInputWeight(2, 0f);
            unit.AttackMixer.SetInputWeight(3, 0f);
            unit.AttackGraph.Evaluate(0f);
            unit.CastRoot.localPosition = Vector3.zero;
            unit.CastRoot.localRotation = Quaternion.identity;
            ApplyPoseTransition(unit);
        }
    }
}
