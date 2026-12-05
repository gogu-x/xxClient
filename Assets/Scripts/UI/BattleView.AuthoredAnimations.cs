using XiuXian.Config;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using System.Collections.Generic;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        internal static string HeroModelPath => GameConfig.BattleVisualRuleCfg.Get(1).HeroModel;
        private static string StoneKingModelPath => GameConfig.BattleVisualRuleCfg.Get(1).StoneModel;
        private static string[] MonsterModels => GameConfig.BattleVisualRuleCfg.Get(1).MonsterModels;

        private static float SoloMonsterScale(string unitId)
        {
            // Battle names defenders monster-{config ID}-{slot}. In groups 1–20
            // the sole member occupies slot 1 and has the same config ID as the group.
            const string prefix = "monster-";
            if (!unitId.StartsWith(prefix, System.StringComparison.Ordinal) ||
                !unitId.EndsWith("-1", System.StringComparison.Ordinal)) return 1f;
            int length = unitId.Length - prefix.Length - 2;
            return length > 0 && int.TryParse(unitId.Substring(prefix.Length, length), out int id) ? GameConfig.BattleMonsterCfg.Find(id)?.SoloScale ?? 1f : 1f;
        }

        private static string MonsterModelPath(string unitId, int boss)
        {
            // On the trail the site owns the appearance; a direct tower battle uses its server unit ID.
            if (boss >= 0)
            {
                string named = Bosses[boss].MainModel;
                return "Characters/MixamoMonsters/" + named + "/" + named;
            }
            int index = boss;
            if (index < 0)
            {
                // Consecutive monster configurations and slots use different silhouettes.
                var parts = unitId.Split('-');
                if (parts.Length >= 3 && int.TryParse(parts[parts.Length - 2], out int floor) &&
                    int.TryParse(parts[parts.Length - 1], out int slot))
                {
                    var named = slot == 1 ? GameConfig.BattleMonsterCfg.Find(floor)?.SoloModel : null;
                    if (!string.IsNullOrEmpty(named)) return "Characters/MixamoMonsters/" + named + "/" + named;
                    index = (int)(((long)floor + slot) % MonsterModels.Length);
                }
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
            var clipsConfig = GameConfig.BattleRigCfg.Get(hero ? 1 : 2);
            unit.HasAuthoredAttacks = hero;
            unit.HasAuthoredIdle = true;
            unit.BasicMotion = Motion(clipsConfig.Basic);
            unit.SkillMotion = Motion(clipsConfig.Skill);
            unit.SupportMotion = hero ? Motion(clipsConfig.Bless) : unit.SkillMotion;
            unit.FollowUpMotion = hero ? CreateMotion(unit.AttackGraph,
                Resources.Load<AnimationClip>(clipsConfig.Followup)) : unit.BasicMotion;
            if (hero) unit.SweepMotion = Motion(clipsConfig.Sweep);
            unit.IdleClip = Motion(clipsConfig.Idle);
            unit.GuardMotion = Motion(clipsConfig.Guard);
            unit.DeathMotion = Motion(clipsConfig.Death);
            unit.Locomotion = Motion(walking ? clipsConfig.Walk : clipsConfig.Run);
            unit.AttackClip = unit.BasicMotion;
            unit.AttackClipDuration = unit.AttackClip.GetAnimationClip().length;
            unit.AttackClipReleaseNormalized = clipsConfig.BasicRelease;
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
            var timing = GameConfig.BattleRigCfg.Get(unit.HasAuthoredAttacks ? 1 : 2);
            if (support)
            {
                unit.AttackClip = unit.SupportMotion;
                unit.AttackClipReleaseNormalized = unit.SpellGesture
                    ? timing.BlessSeconds / unit.SupportMotion.GetAnimationClip().length : timing.SupportRelease;
            }
            else if (unit.HasAuthoredAttacks)
            {
                bool sweep = unit.IsBasicAttack ? unit.ComboBeat == 0 : unit.SweepAttack;
                bool thrust = unit.IsBasicAttack ? unit.ComboBeat == 1 : unit.UseAxeThrust;
                bool spin = sweep && !unit.IsBasicAttack;
                unit.AttackClip = spin ? unit.SweepMotion : sweep ? unit.BasicMotion : thrust ? unit.FollowUpMotion : unit.SkillMotion;
                // Contact frames of the retargeted axe sweep, thrust and leaping chop.
                unit.AttackClipReleaseNormalized = spin ? timing.SweepRelease : sweep ? timing.BasicRelease : thrust ? timing.FollowRelease : timing.SkillRelease;
            }
            else
            {
                unit.AttackClip = unit.IsBasicAttack ? unit.BasicMotion : unit.SkillMotion;
                // The hammer makes contact on frames 13/32 (strike) and 31/65 (heavy), counting from 1.
                if (unit.UsesStoneHammer)
                    unit.AttackClipReleaseNormalized = unit.IsBasicAttack ? timing.HammerStrike : timing.HammerHeavy;
                else
                    unit.AttackClipReleaseNormalized = unit.IsDefender ? timing.BasicRelease : timing.SupportRelease;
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
