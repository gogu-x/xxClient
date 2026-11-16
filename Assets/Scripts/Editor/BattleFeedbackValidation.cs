#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        private static void VerifyDetailedFeedback(BattleView view, string actor, string enemy)
        {
            var unit = Unit(view, actor);
            float time = Read<float>(view, "_presentationTime");
            var effects = Read<HashSet<GameObject>>(view, "_transientEffects");
            var support = new BattleEvent { ActorId = actor, TargetId = actor, Action = 881 };
            var targetList = Invoke(view, "CollectActionTargets", support);
            Check(Invoke(view, "ClassifyAttackStyle", unit, support, targetList).ToString() == "Support",
                "An unclassified friendly/self skill must retain non-hostile fallback feedback.");
            support.BasicAttack = true;
            Check(Invoke(view, "ClassifyAttackStyle", unit, support, targetList).ToString() == "Basic", "Basic attacks keep their own style.");
            support.BasicAttack = false;
            var link = (IEnumerator)Invoke(view, "AnimateSupportLinks", unit, targetList, time + .2f, 881UL);
            try
            {
                Check(link.MoveNext() && effects.Any(x => x != null && x.name == "SupportCast-881"), "Support casts need a visible gathering seal.");
                Write(view, "_presentationTime", time + .2f);
                Check(!link.MoveNext(), "Support links must end at the authoritative impact deadline.");
            }
            finally { (link as IDisposable)?.Dispose(); Write(view, "_presentationTime", time); }

            var victim = Seed(view, "monster-feedback-only", true, 500, 500);
            const string victimId = "monster-feedback-only";
            try
            {
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Damage, ActorId = actor,
                    TargetId = victimId, HpBefore = 500, HpAfter = 475, Critical = true, Action = 882 });
                Check(effects.Any(x => x != null && x.name == "CriticalImpact") &&
                    effects.Any(x => x != null && x.GetComponent<TMP_Text>() != null && x.GetComponent<TMP_Text>().text.Contains("暴击")),
                    "A critical event must create distinct damage text and an impact in the same dispatch.");
                var number = effects.Where(x => x != null).Select(x => x.GetComponent<TMP_Text>())
                    .First(x => x != null && x.text.Contains("暴击"));
                Check(number.color.a > .95f, "Damage text must appear fully opaque before its final fade.");
                int before = effects.Count;
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Damage, ActorId = actor,
                    TargetId = victimId, HpBefore = 475, HpAfter = 475, Action = 882 });
                Check(effects.Count == before, "Zero damage must not manufacture hit feedback.");
                int impacts = effects.Count(x => x != null && (x.name == "CriticalImpact" || x.name == "DirectHitImpact"));
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Damage, ActorId = actor,
                    TargetId = victimId, HpBefore = 475, HpAfter = 470, StatusInstanceId = 333 });
                Check(effects.Count(x => x != null && (x.name == "CriticalImpact" || x.name == "DirectHitImpact")) == impacts,
                    "Periodic damage must not replay an impact or direct-hit reaction.");
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Heal, ActorId = victimId,
                    TargetId = victimId, HpBefore = 470, HpAfter = 490 });
                Check(effects.Any(x => x != null && x.name == "HealingBloom"), "Healing must have its own visual feedback.");
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.ActionCancelled,
                    ActorId = victimId, Action = 883, Reason = BattleEventReason.Stunned });
                Check(effects.Any(x => x != null && x.GetComponentInChildren<TMP_Text>() != null &&
                    x.GetComponentInChildren<TMP_Text>().text == "招式中断"), "Only authoritative cancellation should show an interruption caption.");
                var captionRoot = effects.First(x => x != null && x.GetComponentInChildren<TMP_Text>() != null &&
                    x.GetComponentInChildren<TMP_Text>().text == "招式中断");
                Check(captionRoot.GetComponent<TMP_Text>() == null &&
                    captionRoot.GetComponentInChildren<TMP_Text>().color.a > .95f,
                    "Caption movement must be local to the impact root and start opaque.");

                // 在同一渲染帧反复推进协程，弹道不能提前前进；只由演出时钟决定位置。
                var target = Unit(view, enemy);
                var flight = (IEnumerator)Invoke(view, "AnimateBlueBeam", unit, target, .2f, .1f, 884UL, false, true, false);
                try
                {
                    Check(flight.MoveNext(), "The basic projectile must start.");
                    var root = effects.First(x => x != null && x.name == "SkillFx-" + actor + "-" + enemy);
                    var core = root.GetComponentsInChildren<LineRenderer>().First(x => x.name == "CoreTrail");
                    Vector3 initial = core.GetPosition(core.positionCount - 1);
                    Check(flight.MoveNext() && Vector3.Distance(initial, core.GetPosition(core.positionCount - 1)) < .001f,
                        "Repeated coroutine advancement at the same timestamp must not advance a projectile.");
                    Write(view, "_presentationTime", time + .2f);
                    Check(flight.MoveNext(), "A projectile may retain a short visual tail after impact.");
                    var getTarget = typeof(BattleView).GetMethod("GetBeamTarget", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                    Check(Vector3.Distance(core.GetPosition(core.positionCount - 1), (Vector3)getTarget.Invoke(null, new[] { target })) < .001f,
                        "The projectile must reach the target at the server impact deadline.");
                }
                finally { (flight as IDisposable)?.Dispose(); Write(view, "_presentationTime", time); }
                Check(Read<AudioClip[]>(view, "_feedbackSounds").All(x => x != null && x.length <= .4f),
                    "All six short audio cues must be available before combat.");
                Check(Read<Shader>(view, "_characterFadeShader") != null, "The death shader must be included as a build resource.");
            }
            finally
            {
                Write(view, "_presentationTime", time);
                // 实际对象和协程由 Run 的统一 finally 销毁，不留下另一套独立清理路径。
            }
        }
    }
}
#endif
