#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        private static void VerifyMotionPacing(BattleView view, string actor, string enemy)
        {
            var unit = Unit(view, actor);
            var target = Unit(view, enemy);
            float time = Read<float>(view, "_presentationTime");
            try
            {
                foreach (string motion in new[] { "BasicAttack" }.Concat(VampireSpellMotions.All
                    .Where(m => m.Name != "CastIdle").Select(m => m.Name)))
                foreach (float duration in new[] { .12f, .6f, 1.2f })
                {
                    Write(view, "_presentationTime", time);
                    Write(unit, "IsBasicAttack", motion == "BasicAttack");
                    Write(unit, "SpellMotionName", motion);
                    Invoke(view, "PlayCharacterAttack", unit, duration * .375f, time + duration);
                    Invoke(view, "Update");
                    Check(Mathf.Abs(Read<float>(view, "_presentationTime") - time -
                        Mathf.Clamp(Time.unscaledDeltaTime, 0f, .05f) * .8f) < .00001f,
                        "Clip length and attack speed must not slow down the shared combat clock.");
                    float previous = 0f;
                    // 加速播放仍须单向覆盖完整动作，不回退、不截断片段。
                    for (int i = 1; i <= 240; i++)
                    {
                        Write(view, "_presentationTime", time + duration * i / 240f);
                        float current = (float)Invoke(view, "AttackClipTime", unit);
                        Check(current >= previous - .00001f && current <=
                            Read<AnimationClipPlayable>(unit, "AttackClip").GetAnimationClip().length + .0001f,
                            motion + " must advance continuously through the action window.");
                        previous = current;
                    }
                    Check(Mathf.Abs(previous - Read<AnimationClipPlayable>(unit, "AttackClip").GetAnimationClip().length) < .002f,
                        "Pacing must preserve the complete clip and the logical action endpoint.");
                    Invoke(view, "FinishCharacterAttack", unit);
                }

                Write(view, "_presentationTime", time);
                Write(unit, "IsBasicAttack", false);
                Write(unit, "SpellMotionName", "CastGround");
                Write(unit, "AttackTargetYaw", -30f);
                Invoke(view, "PlayCharacterAttack", unit, .225f, time + .6f);
                Write(target, "IsBasicAttack", true);
                Invoke(view, "PlayCharacterAttack", target, .04f, time + .12f);
                Invoke(view, "Update");
                Check(Mathf.Abs(Read<float>(view, "_presentationTime") - time -
                    Mathf.Clamp(Time.unscaledDeltaTime, 0f, .05f) * .8f) < .00001f,
                    "Overlapping actors must not slow the combat clock either.");
                foreach (float elapsed in new[] { .225f, .35f, .59f })
                {
                    Write(view, "_presentationTime", time + elapsed);
                    Invoke(view, "UpdateCharacterAnimations");
                    Check(Mathf.Abs(Mathf.DeltaAngle(Read<float>(unit, "FacingYaw"), -30f)) < .1f,
                        "The caster must keep facing its target through follow-through without rocking back.");
                    var cast = Read<Transform>(unit, "CastRoot");
                    Check(cast.localPosition.sqrMagnitude < .000001f &&
                        Quaternion.Angle(cast.localRotation, Quaternion.identity) < .1f,
                        "An authored motion must not have a second procedural bouncing layer.");
                }
                Invoke(view, "StopCharacterAttack", unit);
                Invoke(view, "StopCharacterAttack", target);
            }
            finally
            {
                Invoke(view, "StopCharacterAttack", unit);
                Invoke(view, "StopCharacterAttack", target);
                Write(view, "_presentationTime", time);
            }
        }
    }
}
#endif
