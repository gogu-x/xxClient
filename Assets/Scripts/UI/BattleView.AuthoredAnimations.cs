using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using System.Collections.Generic;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private AnimationClip _vampireBasic, _vampireSkill, _vampireDeath, _vampireIdle;
        private readonly Dictionary<string, AnimationClip> _vampireSpells = new();

        private void LoadAuthoredAnimations()
        {
            _vampireBasic = Resources.Load<AnimationClip>("BattleAnimations/Vampire/BasicAttack");
            _vampireSkill = Resources.Load<AnimationClip>("BattleAnimations/Vampire/OffensiveSkill");
            _vampireDeath = Resources.Load<AnimationClip>("BattleAnimations/Vampire/DeathForward");
            _vampireIdle = LoadSpellMotion("CastIdle");
        }

        private AnimationClip LoadSpellMotion(string name)
        {
            if (!_vampireSpells.TryGetValue(name, out var clip))
                _vampireSpells[name] = clip = Resources.Load<AnimationClip>("BattleAnimations/Vampire/" + name);
            return clip;
        }

        private static AnimationClipPlayable CreateMotion(PlayableGraph graph, AnimationClip clip)
        {
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            playable.SetApplyPlayableIK(false);
            return playable;
        }

        private void PrepareAuthoredAnimations(UnitVisual unit, AnimationClip fallback)
        {
            bool vampire = !unit.IsDefender && _vampireBasic != null && _vampireSkill != null;
            unit.BasicMotion = CreateMotion(unit.AttackGraph, vampire ? _vampireBasic : fallback);
            unit.SkillMotion = CreateMotion(unit.AttackGraph, vampire ? _vampireSkill : fallback);
            unit.SupportMotion = CreateMotion(unit.AttackGraph, fallback);
            unit.HasAuthoredAttacks = vampire;
            unit.HasAuthoredIdle = vampire && _vampireIdle != null;
            unit.IdleClip = CreateMotion(unit.AttackGraph, unit.HasAuthoredIdle ? _vampireIdle : fallback);
            if (!unit.IsDefender && _vampireDeath != null)
                unit.DeathMotion = CreateMotion(unit.AttackGraph, _vampireDeath);
            unit.AttackClip = unit.BasicMotion;
            unit.AttackClipDuration = unit.AttackClip.GetAnimationClip().length;
            unit.AttackClipReleaseNormalized = vampire ? .44f : unit.IsDefender ? .35f : .40f;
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
            unit.MotionStyle = ClassifyAttackStyle(unit, action, targets);
            unit.SkillKind = ResolveSkillKind(action.SkillId, targets.Count);
            // 每个技能固定选型，不因回合数随机换动作；切换目标数量只影响范围施法。
            uint.TryParse(action.SkillId, out uint skill);
            unit.SpellMotionName = unit.SkillKind switch
            {
                SkillKind.Stun => "CastSeal",
                SkillKind.Silence => "CastSweep",
                SkillKind.Dot => "CastUpward",
                SkillKind.Area => skill % 2 == 0 ? "CastGround" : "CastBurst",
                SkillKind.Strike => skill % 3 == 0 ? "CastForward" : skill % 3 == 1 ? "CastPush" : "CastPushTwist",
                SkillKind.Attribute => "CastBless",
                _ => null
            };
        }

        private void SelectAttackMotion(UnitVisual unit)
        {
            if (!unit.AttackGraph.IsValid()) return;
            bool support = !unit.IsBasicAttack && unit.MotionStyle == AttackStyle.Support;
            unit.AttackClip = support ? unit.SupportMotion : unit.IsBasicAttack ? unit.BasicMotion : unit.SkillMotion;
            unit.HasAuthoredAction = unit.HasAuthoredAttacks && !support;
            // 由右手相对髋部的前挥帧采样标定：剑盾约 0.76 秒，大剑约 0.91 秒。
            unit.AttackClipReleaseNormalized = unit.HasAuthoredAttacks && !support
                ? unit.IsBasicAttack ? .44f : .50f : unit.IsDefender ? .35f : .40f;
            if (unit.HasAuthoredAttacks && !unit.IsBasicAttack)
            {
                string name = unit.SpellMotionName ?? (support ? "CastBless" : null);
                if (name != null)
                {
                    var clip = LoadSpellMotion(name);
                    if (clip != null)
                    {
                        // 片段在视图内共享；每个角色只为实际用过的技能建立播放节点。
                        if (!unit.SpellMotions.TryGetValue(name, out var playable))
                            unit.SpellMotions[name] = playable = CreateMotion(unit.AttackGraph, clip);
                        unit.AttackClip = playable;
                        unit.HasAuthoredAction = true;
                        foreach (var motion in VampireSpellMotions.All)
                            if (motion.Name == name)
                            { unit.AttackClipReleaseNormalized = motion.Release / clip.length; break; }
                    }
                }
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
            unit.AttackGraph.Evaluate(0f);
            unit.CastRoot.localPosition = Vector3.zero;
            unit.CastRoot.localRotation = Quaternion.identity;
            ApplyPoseTransition(unit);
        }
    }
}
