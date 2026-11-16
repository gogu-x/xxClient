#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        private static void VerifyRestrainedHitMotion(BattleView view, string actor)
        {
            var deltaMethod = typeof(BattleView).GetMethod("CombatFrameDelta", BindingFlags.Static | BindingFlags.NonPublic);
            Func<float, float> delta = real => (float)deltaMethod.Invoke(null, new object[] { real });
            Check(delta(30f) <= .05f && delta(0f) == 0 && delta(-1f) == 0,
                "Loading or resuming the game must not skip an entire action in one frame.");
            Check(Mathf.Abs(delta(1f / 30f) * 30f - delta(1f / 60f) * 60f) < .0001f,
                "Normal playback speed must be independent of frame rate.");
            var unit = Unit(view, actor);
            var hit = Read<Transform>(unit, "ReactionRoot");
            var control = Read<Transform>(unit, "ControlRoot");
            var bones = Read<Transform[]>(Read<object>(unit, "PoseBlend"), "Bones");
            float time = Read<float>(view, "_presentationTime");
            bool stunned = Read<bool>(unit, "IsStunned");
            float stunWeight = Read<float>(unit, "StunPoseWeight");
            var active = Read<HashSet<string>>(view, "_reactionActive");
            try
            {
                foreach (bool casting in new[] { false, true })
                {
                    Write(view, "_presentationTime", time);
                    Invoke(view, "StopCharacterAttack", unit);
                    if (casting) Invoke(view, "PlayCharacterAttack", unit, .3f, time + .7f);
                    var rotations = bones.Select(b => b.localRotation).ToArray();
                    var reaction = (IEnumerator)Invoke(view, "FlashHit", unit);
                    try
                    {
                        Check(reaction.MoveNext(), "A living target must show brief hit feedback.");
                        Write(view, "_presentationTime", time + .03f);
                        Check(reaction.MoveNext(), "The hit impulse should still be visible at its peak.");
                        Check(hit.localPosition.magnitude <= (casting ? .0013f : .0041f) &&
                            Quaternion.Angle(hit.localRotation, Quaternion.identity) <= (casting ? .12f : .32f),
                            "Hit motion must stay small, especially during a spell.");
                        for (int i = 0; i < bones.Length; i++)
                            Check(Quaternion.Angle(rotations[i], bones[i].localRotation) < .1f,
                                "Being hit must not replace or rewind the casting skeleton pose.");
                    }
                    finally { (reaction as IDisposable)?.Dispose(); }
                    Check(hit.localPosition == Vector3.zero && Quaternion.Angle(hit.localRotation, Quaternion.identity) < .01f,
                        "Cancelling hit feedback must restore its transform immediately.");
                }
                var queues = Read<IDictionary>(view, "_reactionQueues");
                int pending = queues.Contains(actor) ? ((ICollection)queues[actor]).Count : 0;
                active.Add(actor);
                for (int i = 0; i < 5; i++) Invoke(view, "EnqueueHitReaction", unit);
                Check((queues.Contains(actor) ? ((ICollection)queues[actor]).Count : 0) == pending,
                    "Rapid hits must not build a queue of delayed body shakes.");
                active.Remove(actor);
                Invoke(view, "StopCharacterAttack", unit);
                Write(unit, "IsStunned", true);
                Write(unit, "StunPoseWeight", 1f);
                Invoke(view, "UpdateUnitControlVisuals");
                Check(control.localPosition.magnitude < .035f &&
                    Quaternion.Angle(control.localRotation, Quaternion.identity) < 3.1f,
                    "A stun must not turn a small hit into an exaggerated whole-body lean.");
            }
            finally
            {
                active.Remove(actor);
                Invoke(view, "StopCharacterAttack", unit);
                Write(unit, "IsStunned", stunned);
                Write(unit, "StunPoseWeight", stunWeight);
                Invoke(view, "UpdateUnitControlVisuals");
                Write(view, "_presentationTime", time);
            }
        }
    }
}
#endif
