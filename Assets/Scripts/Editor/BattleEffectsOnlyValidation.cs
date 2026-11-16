#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        private static void VerifyEffectsOnlySkills(BattleView view)
        {
            float time = Read<float>(view, "_presentationTime");
            float epoch = Read<float>(view, "_timelineEpoch");
            ulong actionId = 9200;
            var effects = Read<HashSet<GameObject>>(view, "_transientEffects");
            try
            {
                foreach (bool enemy in new[] { false, true })
                {
                    string actor = enemy ? "monster-effects-only" : "effects-only-actor";
                    var unit = Seed(view, actor, enemy, 300, 500);
                    var bones = Read<Transform[]>(Read<object>(unit, "PoseBlend"), "Bones");
                    foreach (bool attacking in new[] { false, true })
                    {
                        Write(view, "_presentationTime", time);
                        Write(view, "_timelineEpoch", time);
                        Invoke(view, "StopCharacterAttack", unit);
                        Invoke(view, "UpdateHealth", actor, 300L, 500L);
                        if (attacking)
                        {
                            Write(unit, "IsBasicAttack", true);
                            Invoke(view, "PlayCharacterAttack", unit, .3f, time + 1f);
                            Write(view, "_presentationTime", time + .15f);
                        }
                        Invoke(view, "UpdateCharacterAnimations");
                        var clip = Read<AnimationClipPlayable>(unit, "AttackClip");
                        double clipTime = clip.GetTime();
                        float start = Read<float>(unit, "AttackBlendStart");
                        var rotations = bones.Select(b => b.localRotation).ToArray();
                        var positions = bones.Select(b => b.localPosition).ToArray();
                        Action unchanged = () =>
                        {
                            Check(Read<bool>(unit, "AttackPlaying") == attacking &&
                                Read<AnimationClipPlayable>(unit, "AttackClip").Equals(clip) &&
                                Math.Abs(clip.GetTime() - clipTime) < .00001 &&
                                Read<float>(unit, "AttackBlendStart") == start,
                                "Healing/buffs must not start, replace, rewind or cancel a character action.");
                            for (int i = 0; i < bones.Length; i++)
                                Check(Quaternion.Angle(rotations[i], bones[i].localRotation) < .12f &&
                                    Vector3.Distance(positions[i], bones[i].localPosition) < .001f,
                                    "Healing/buffs must leave the current skeleton pose intact.");
                        };
                        foreach (int duration in new[] { 0, 10 })
                        foreach (string skill in new[] { "4", "5", "9", "20" })
                        {
                            var action = new BattleEvent { Type = BattleEventType.SkillUsed,
                                ActorId = actor, TargetId = actor, SkillId = skill, Action = ++actionId,
                                Tick = 50, StartTick = 50, ImpactTick = 50 + duration / 2, EndTick = 50 + duration };
                            Invoke(view, "RecordTimelineMarker", action);
                            var planner = Read<BattleTimelinePlanner>(view, "_timelinePlanner");
                            Check(planner.TryGetActionWindow(actionId, out var window) &&
                                window.StartTick == action.StartTick && window.ImpactTick == action.ImpactTick &&
                                window.EndTick == action.EndTick,
                                "Instant support must produce a complete window without waiting for an attack slot.");
                            Invoke(view, "RecordTimelineMarker", new BattleEvent { Type = BattleEventType.ActionEnded,
                                ActorId = actor, SkillId = skill, Action = actionId, Tick = action.EndTick });
                            int running = Read<int>(view, "_runningAnimations");
                            int effectCount = effects.Count;
                            Invoke(view, "DispatchEvent", action);
                            var routine = (IEnumerator)Invoke(view, "AnimateAction", action);
                            try { Check(!routine.MoveNext(), "Pure support skills must not enter the motion track."); }
                            finally { (routine as IDisposable)?.Dispose(); }
                            Check(Read<int>(view, "_runningAnimations") == running && effects.Count == effectCount,
                                "SkillUsed must not create a cast pose, windup effect or projectile for pure support.");
                            unchanged();
                        }

                        int blooms = effects.Count(e => e != null && e.name == "HealingBloom");
                        int numbers = effects.Count(e => e != null && e.name == "HealingNumber");
                        Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Heal,
                            ActorId = actor, TargetId = actor, SkillId = "4", HpBefore = 300, HpAfter = 350 });
                        Check(Read<Dictionary<string, long>>(view, "_unitHp")[actor] == 350 &&
                            effects.Count(e => e != null && e.name == "HealingBloom") == blooms + 1 &&
                            effects.Count(e => e != null && e.name == "HealingNumber") == numbers + 1,
                            "Healing must still update HP and create its bloom and floating number.");
                        unchanged();
                        Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusApplied,
                            ActorId = actor, TargetId = actor, SkillId = "5", StatusType = StatusType.AttributeModifier,
                            StatusInstanceId = ++actionId, StatusVersion = 1 });
                        Check(Read<IDictionary>(view, "_statusMarkers").Contains(actionId),
                            "A buff must still create its persistent status marker.");
                        unchanged();
                        Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusRemoved,
                            TargetId = actor, StatusInstanceId = actionId, StatusVersion = 1 });
                        Invoke(view, "StopCharacterAttack", unit);
                    }
                }
            }
            finally
            {
                Write(view, "_presentationTime", time);
                Write(view, "_timelineEpoch", epoch);
            }
        }
    }
}
#endif
