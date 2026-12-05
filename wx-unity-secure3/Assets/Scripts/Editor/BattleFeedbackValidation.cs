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
        private static void VerifyMeleeContactShapes(BattleView view)
        {
            var effects = Read<HashSet<GameObject>>(view, "_transientEffects");
            const string left = "contact-left", right = "contact-right", untouched = "contact-outside";
            var leftRoot = Read<Transform>(Seed(view, left, true, 500, 500), "Sphere");
            var rightRoot = Read<Transform>(Seed(view, right, true, 500, 500), "Sphere");
            Seed(view, untouched, true, 500, 500);
            var hp = Read<Dictionary<string, long>>(view, "_unitHp");
            ulong id = 9100;
            void Strike(string skill, string marker, params string[] targets)
            {
                string actor = "contact-source-" + ++id;
                var unit = Seed(view, actor, false, 500, 500);
                var sphere = Read<Transform>(unit, "Sphere");
                leftRoot.position = sphere.position + Vector3.right * .05f;
                rightRoot.position = sphere.position + Vector3.left * .05f;
                var cast = new BattleEvent { Type = BattleEventType.SkillUsed, Action = id, ActorId = actor,
                    TargetId = targets[0], SkillId = skill, BasicAttack = skill == "1" };
                cast.TargetIds.Add(targets);
                var previous = new HashSet<GameObject>(effects);
                Invoke(view, "RecordTimelineMarker", cast);
                Invoke(view, "DispatchEvent", cast);
                Check(Read<bool>(unit, "SweepAttack") == (skill == "2"),
                    "Sweep selection must follow the skill rule even with only one remaining enemy.");
                float contactTime = Read<float>(view, "_presentationTime");
                var stroke = (IEnumerator)Invoke(view, "TraceMeleeStroke", unit, id, contactTime, contactTime + .2f);
                try
                {
                    bool tracing = stroke.MoveNext();
                    Check(tracing == !Read<bool>(unit, "SpellGesture"),
                        "Both basic and heavy axe swings must trace the equipped edge.");
                    if (tracing)
                    {
                        var tip = Read<Transform>(unit, "WeaponTip");
                        var edgeName = skill == "2" ? "SweepingEdge" : "WeaponEdge";
                        var trail = tip.GetComponentsInChildren<TrailRenderer>().FirstOrDefault(t => t.name == edgeName);
                        Check(trail != null && trail.emitting && trail.widthMultiplier > 0f,
                            "Expected the equipped blade tip to emit its " + edgeName + " trail.");
                    }
                }
                finally { (stroke as IDisposable)?.Dispose(); }
                foreach (string target in targets)
                {
                    long oldHp = hp[target];
                    Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Damage,
                        Action = id, ActorId = actor, TargetId = target, SkillId = skill, HpBefore = oldHp,
                        HpAfter = oldHp - 10, Amount = 10 });
                    Check(hp[target] == oldHp - 10, "Each server hit must update its target immediately.");
                }
                Invoke(view, "PresentLatchedHits", unit, id, true);
                var impacts = effects.Where(e => e != null && !previous.Contains(e) && e.name == "DirectHitImpact").ToArray();
                var sprays = effects.Where(e => e != null && !previous.Contains(e) && e.name == "BloodSpray").ToArray();
                Check(impacts.Length == targets.Length && impacts.All(e => e.transform.Find(marker) != null),
                    "Expected " + targets.Length + " " + marker + " contact effect(s) for skill " + skill + ".");
                bool blade = !Read<bool>(unit, "SpellGesture");
                Check(sprays.Length == (blade ? targets.Length : 0), "Only blade contact should spray blood.");
                var contactPoint = typeof(BattleView).GetMethod("MeleeContactPoint",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                foreach (string target in targets)
                {
                    var center = (Vector3)contactPoint.Invoke(null, new[] { unit, Unit(view, target) });
                    Check(impacts.Any(impact => Vector3.Distance(impact.transform.position, center) < .005f) &&
                        (!blade || sprays.Any(spray => Vector3.Distance(spray.transform.position, center) < .005f)),
                        "Both contact flash and blood must originate at the blade contact on each damaged unit.");
                }
                Check(hp[untouched] == 500, "A nearby unit outside the server target list must keep its HP.");
            }
            Strike("2", "SweepContact", left, right);
            Strike("2", "SweepContact", left);
            Strike("3", "FocusContact", right);
            Strike("1", "ImpactFlash", left);
        }

        private static void VerifyMeleeHitTiming(BattleView view, string actor)
        {
            const string targetId = "monster-contact-validation";
            var target = Seed(view, targetId, true, 100, 100);
            var effects = Read<HashSet<GameObject>>(view, "_transientEffects");
            var unit = Unit(view, actor);
            Read<Transform>(target, "Sphere").position = Read<Transform>(unit, "Sphere").position + Vector3.right * .12f;
            var hp = Read<Dictionary<string, long>>(view, "_unitHp");
            int CriticalImpacts() => effects.Count(effect => effect != null && effect.name == "CriticalImpact");
            const ulong actionId = 8901;
            var skill = new BattleEvent { Type = BattleEventType.SkillUsed, Action = actionId,
                ActorId = actor, TargetId = targetId, BasicAttack = true, SkillId = "1" };
            int before = CriticalImpacts();
            Invoke(view, "RecordTimelineMarker", skill);
            Invoke(view, "DispatchEvent", skill);
            long oldHp = hp[targetId];
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Damage, ActorId = actor,
                TargetId = targetId, Action = actionId, Critical = true, HpBefore = oldHp, HpAfter = oldHp - 1 });
            Check(hp[targetId] == oldHp - 1 && CriticalImpacts() == before,
                "The server HP must update during the windup; contact feedback must wait for the swing.");
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Damage, ActorId = actor,
                TargetId = targetId, Action = actionId, HpBefore = oldHp - 1, HpAfter = 0 });
            Check(hp[targetId] == 0 && !Read<bool>(Unit(view, targetId), "DeathStarted"),
                "A confirmed killing hit must preserve its victim's pose until weapon contact.");
            Invoke(view, "PresentLatchedHits", unit, actionId, true);
            Check(CriticalImpacts() == before + 1 && Read<bool>(Unit(view, targetId), "DeathStarted"),
                "The swing must present its hits and start the confirmed defeat at contact.");
            Invoke(view, "PresentLatchedHits", unit, actionId, false);
            Check(CriticalImpacts() == before + 1, "Revisiting contact must not replay a hit.");
            VerifyMissedMeleeContact(view, false);
            VerifyMissedMeleeContact(view, true);
        }

        private static void VerifyMissedMeleeContact(BattleView view, bool cancelWindup)
        {
            string actor = cancelWindup ? "interrupted-striker" : "unreached-striker";
            string victim = "monster-" + actor;
            ulong id = cancelWindup ? 8903UL : 8902UL;
            var source = Seed(view, actor, false, 100, 100);
            var target = Seed(view, victim, true, 100, 100);
            var sourceFeet = Read<Transform>(source, "Sphere");
            Read<Transform>(target, "Sphere").position = sourceFeet.position + Vector3.right * (cancelWindup ? .1f : 100f);
            var hit = new BattleEvent { Type = BattleEventType.Damage, ActorId = actor, Action = id,
                TargetId = victim, HpBefore = 100, HpAfter = 0, Critical = true };
            var attack = new BattleEvent { Type = BattleEventType.SkillUsed, ActorId = actor, Action = id,
                TargetId = victim, SkillId = "1", BasicAttack = true };
            var effects = Read<HashSet<GameObject>>(view, "_transientEffects");
            int Contacts() => effects.Count(e => e != null && (e.name == "BloodSpray" || e.name == "CriticalImpact"));
            float start = Read<float>(view, "_presentationTime");
            var track = (IEnumerator)Invoke(view, "PlayMotionTrack", actor);
            try
            {
                int before = Contacts();
                Invoke(view, "RecordTimelineMarker", attack);
                Read<UnitMotionQueue<BattleEvent>>(view, "_motionQueue").Enqueue(actor, attack);
                Read<Dictionary<ulong, List<BattleEvent>>>(source, "LatchedHits")[id] = new List<BattleEvent>();
                Check(track.MoveNext(), "The distant attack must enter the normal motion track.");
                var swing = (IEnumerator)track.Current;
                Check(swing.MoveNext(), "A swing should begin by approaching or winding up before contact.");
                Invoke(view, "DispatchEvent", hit);
                if (cancelWindup)
                    Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.ActionCancelled,
                        ActorId = actor, TargetId = victim, Action = id, Reason = BattleEventReason.Stunned });
                else
                    Write(view, "_presentationTime", start + 2f);
                Check(!swing.MoveNext() && !track.MoveNext(), "A blocked approach or cancelled windup must release its track.");
                Check(Read<Dictionary<string, long>>(view, "_unitHp")[victim] == 0 &&
                    Read<bool>(target, "DeathStarted") && Contacts() == before,
                    "A missed attack must settle confirmed HP and death without a contact flash or blood.");
            }
            finally
            {
                (track as IDisposable)?.Dispose();
                Write(view, "_presentationTime", start);
            }
        }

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
            int BloodSprays() => effects.Count(x => x != null && x.name == "BloodSpray");
            try
            {
                int initialSprays = BloodSprays();
                Read<Transform>(victim, "Sphere").position = Read<Transform>(unit, "Sphere").position + Vector3.right * .12f;
                Invoke(view, "PresentLatchedHits", unit, 882UL, true);
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Damage, ActorId = actor,
                    TargetId = victimId, HpBefore = 500, HpAfter = 475, Critical = true, Action = 882 });
                Check(BloodSprays() == initialSprays + 1, "An effective direct hit must emit blood exactly once.");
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
                Check(BloodSprays() == initialSprays + 1, "Zero damage, periodic damage and healing must not emit blood.");
                var existing = new HashSet<GameObject>(effects);
                var sprayAnimation = (IEnumerator)Invoke(view, "AnimateBloodSpray", victim, Vector3.zero, 71UL);
                try
                {
                    Check(sprayAnimation.MoveNext(), "A blood spray must render at the contact frame.");
                    var spray = effects.Single(x => x != null && x.name == "BloodSpray" && !existing.Contains(x));
                    var drops = spray.GetComponentsInChildren<SpriteRenderer>();
                    var drop = drops[0];
                    var origin = drop.transform.position;
                    Check(drops.Length >= 3 && drop.sprite != null && drop.color.a > .9f,
                        "Blood must be visible immediately on the struck body.");
                    Write(view, "_presentationTime", time + .21f);
                    Check(sprayAnimation.MoveNext() && Vector3.Distance(origin, drop.transform.position) > .02f &&
                        drop.color.a < 1f, "Drops must travel away from the contact and begin to fade.");
                    Write(view, "_presentationTime", time + .35f);
                    Check(!sprayAnimation.MoveNext() && !effects.Contains(spray), "The short-lived blood spray must clean itself up.");
                }
                finally { (sprayAnimation as IDisposable)?.Dispose(); Write(view, "_presentationTime", time); }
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
