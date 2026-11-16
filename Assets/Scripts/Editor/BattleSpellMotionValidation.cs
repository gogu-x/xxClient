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
        private static void VerifySpellMotions(BattleView view, string actor, string first, string second)
        {
            var unit = Unit(view, actor);
            float time = Read<float>(view, "_presentationTime");
            float epoch = Read<float>(view, "_timelineEpoch");
            float tick = Read<float>(view, "_tickDurationSeconds");
            var bones = Read<Transform[]>(Read<object>(unit, "PoseBlend"), "Bones");
            var seen = new HashSet<string>();
            ulong id = 7000;
            var reference = UnityEngine.Object.Instantiate(Resources.Load<GameObject>(
                "Characters/Vampire A Lusth@Double Dagger Stab"));
            reference.hideFlags = HideFlags.HideAndDontSave;
            reference.SetActive(false);
            var referenceBones = reference.GetComponentsInChildren<Transform>(true);
            var model = Read<Transform>(unit, "ModelFacing").GetChild(0);
            var actualHip = bones.First(b => b.name == "mixamorig:Hips");
            var sourceHip = referenceBones.First(b => b.name == "mixamorig:Hips");
            try
            {
                // 通过真实 AnimateAction 入口验证分类在动画选取之前完成，防止沿用上一招。
                var cases = new[] {
                    ("6", new[] { second }, "CastSeal"),
                    ("7", new[] { second }, "CastSweep"),
                    ("8", new[] { second }, "CastUpward"),
                    ("10", new[] { second }, "CastBless"),
                    ("3", new[] { second }, "CastForward"),
                    ("1", new[] { second }, "CastPush"),
                    ("2", new[] { second }, "CastPushTwist"),
                    ("2", new[] { first, second }, "CastGround"),
                    ("3", new[] { first, second }, "CastBurst")
                };
                foreach (float tickSeconds in new[] { .1f, .015f })
                foreach (var scenario in cases)
                {
                    Write(view, "_presentationTime", time);
                    Write(view, "_timelineEpoch", time);
                    Write(view, "_tickDurationSeconds", tickSeconds);
                    var action = new BattleEvent { Type = BattleEventType.SkillUsed, ActorId = actor,
                        TargetId = scenario.Item2[0], SkillId = scenario.Item1, Action = ++id,
                        StartTick = 0, ImpactTick = 5, EndTick = 8 };
                    action.TargetIds.Add(scenario.Item2);
                    Invoke(view, "RecordTimelineMarker", action);
                    var before = bones.Select(b => b.localRotation).ToArray();
                    var routine = (IEnumerator)Invoke(view, "AnimateAction", action);
                    try { Check(routine.MoveNext(), "A valid server action must start its animation."); }
                    finally { (routine as IDisposable)?.Dispose(); }
                    var playable = Read<AnimationClipPlayable>(unit, "AttackClip");
                    var clip = playable.GetAnimationClip();
                    Check(clip.name == scenario.Item3, "Skill " + scenario.Item1 + " must use " + scenario.Item3 + ", got " + clip.name);
                    seen.Add(clip.name);
                    Invoke(view, "UpdateCharacterAnimations");
                    for (int i = 0; i < bones.Length; i++)
                        Check(Quaternion.Angle(before[i], bones[i].localRotation) < .12f,
                            "Changing skill category must blend from the current skeleton pose.");
                    float release = Read<float>(unit, "AttackReleaseAt");
                    float end = Read<float>(unit, "AttackBlendEnd");
                    Check(Mathf.Abs(end - time - 8 * tickSeconds) < .0001f, "Motion selection must preserve server deadlines.");
                    var profile = VampireSpellMotions.All.First(m => m.Name == clip.name);
                    Write(view, "_presentationTime", release);
                    Invoke(view, "UpdateCharacterAnimations");
                    Check(Math.Abs(playable.GetTime() - profile.Release) < .002,
                        "The hand gesture must coincide with release at either playback speed.");
                    Check(Read<AnimationMixerPlayable>(unit, "AttackMixer").GetInputWeight(1) > .99f,
                        "Authored attacks must retain their full skeleton pose.");
                    // 核对实际骨骼，而不仅是节点名称和播放时间；避免片段选中但没驱动角色。
                    clip.SampleAnimation(reference, profile.Release);
                    foreach (var handName in new[] { "mixamorig:RightHand", "mixamorig:LeftHand" })
                    {
                        var actual = bones.First(b => b.name == handName);
                        var source = referenceBones.First(b => b.name == handName);
                        Vector3 actualPose = model.InverseTransformVector(actual.position - actualHip.position);
                        Vector3 sourcePose = reference.transform.InverseTransformVector(source.position - sourceHip.position);
                        Check(Vector3.Distance(actualPose, sourcePose) < .002f,
                            "The rendered hand must match the selected authored spell: " + clip.name + "/" + handName);
                    }
                    Check(Mathf.Abs(Mathf.DeltaAngle(Read<float>(unit, "AttackWindupYaw"),
                        Read<float>(unit, "AttackTargetYaw"))) <= 4.1f,
                        "An authored spell must not receive a large additional body turn.");
                    Write(view, "_presentationTime", end);
                    Invoke(view, "UpdateCharacterAnimations");
                    Check(Math.Abs(playable.GetTime() - clip.length) < .002, "Every selected spell must finish its follow-through.");
                    Invoke(view, "FinishCharacterAttack", unit);
                }
                Check(seen.Count == 9, "All nine offensive spell variants must remain reachable; pure support skills use effects only.");
                Check(Read<IDictionary>(unit, "SpellMotions").Count == seen.Count,
                    "Repeating a skill must reuse its playable instead of allocating another node.");

                Invoke(view, "StopCharacterAttack", unit);
                var idle = Read<AnimationClipPlayable>(unit, "IdleClip");
                Check(idle.GetAnimationClip().name == "CastIdle" && idle.GetAnimationClip().isLooping, "Vampire needs a real looping idle.");
                Write(view, "_presentationTime", time);
                Invoke(view, "UpdateCharacterAnimations");
                var start = bones.Select(b => b.localRotation).ToArray();
                Write(view, "_presentationTime", time + .5f);
                Invoke(view, "UpdateCharacterAnimations");
                Check(bones.Where((bone, index) => Quaternion.Angle(start[index], bone.localRotation) > .2f).Any(),
                    "Idle must animate the skeleton instead of holding a static attack pose.");
                Write(view, "_presentationTime", time + idle.GetAnimationClip().length);
                Invoke(view, "UpdateCharacterAnimations");
                for (int i = 0; i < bones.Length; i++)
                    Check(Quaternion.Angle(start[i], bones[i].localRotation) < .12f, "Idle must loop without a pose jump.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(reference);
                Invoke(view, "StopCharacterAttack", unit);
                Invoke(view, "ClearSkillCues");
                Write(view, "_presentationTime", time);
                Write(view, "_timelineEpoch", epoch);
                Write(view, "_tickDurationSeconds", tick);
            }
        }
    }
}
#endif
