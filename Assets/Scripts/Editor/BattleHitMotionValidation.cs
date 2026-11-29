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
        private static void VerifyHeroDamageOverlay(BattleView view)
        {
            const string hero = "screen-blood-hero", ally = "screen-blood-ally";
            Seed(view, hero, false, 1000, 1000);
            Seed(view, ally, false, 1000, 1000);
            var snapshot = new BattleCreatedNtf();
            snapshot.Controls.Add(new BattleControl { UnitId = hero, BasicSkill = "1" });
            Invoke(view, "RestoreInputSnapshot", snapshot);
            Invoke(view, "ClearHeroDamageOverlay");
            void Damage(string target, long before, long after, bool dot = false)
            {
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Damage, TargetId = target,
                    ActorId = ally, HpBefore = before, HpAfter = after, StatusInstanceId = dot ? 1UL : 0UL });
            }
            bool Visible() => Read<RectTransform>(view, "_heroDamageOverlay")?.gameObject.activeSelf == true;
            Invoke(view, "ApplyUnitSnapshot", new BattleUnitResult { InstanceId = hero, Team = BattleTeam.Attacker,
                Hp = 800, MaxHp = 1000, Alive = true });
            Damage(ally, 1000, 850);
            Damage(hero, 800, 800);
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Heal, ActorId = ally,
                TargetId = hero, HpBefore = 800, HpAfter = 840 });
            Check(!Visible(), "Snapshots, healing, zero damage and other players' hits must leave the screen clear.");
            // 结算消息会先关闭操作栏，随后队列中最后几击仍属于本地角色。
            Invoke(view, "ResetBattleInput");
            Damage(hero, 840, 670);
            var layer = Read<RectTransform>(view, "_heroDamageOverlay");
            Check(Visible() && layer.childCount == 4, "Confirmed local HP loss must show the reusable screen splatter.");
            var marks = layer.GetComponentsInChildren<UnityEngine.UI.Image>();
            Check(marks.All(mark => mark.sprite != null && !mark.raycastTarget &&
                (mark.rectTransform.anchorMin.x == 0f || mark.rectTransform.anchorMin.x == 1f)),
                "Screen blood must stay on the edges and let taps pass through.");
            float heavy = marks.Where(mark => mark.enabled).Max(mark => mark.color.a);
            Invoke(view, "ClearHeroDamageOverlay");
            Damage(hero, 670, 660, true);
            Damage(hero, 660, 650, true);
            Check(marks.Count(mark => mark.enabled) == 1 && marks.First(mark => mark.enabled).color.a < heavy,
                "Closely spaced periodic ticks must share one weaker screen mark.");
            float time = Read<float>(view, "_presentationTime");
            Write(view, "_presentationTime", time + 2f);
            Invoke(view, "UpdateHeroDamageOverlay");
            Check(!Visible(), "Screen blood must disappear after its fade.");
            Write(view, "_presentationTime", time);
        }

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
            var oldDirection = Read<Vector2>(unit, "RecoilDirection");
            var oldHeavy = Read<bool>(unit, "HeavyRecoil");
            var oldRevision = Read<uint>(unit, "RecoilRevision");
            float neutralTravel = 0f, neutralTurn = 0f;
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
                        float peakTravel = 0f, peakTurn = 0f;
                        for (int frame = 1; frame <= 15; frame++)
                        {
                            Write(view, "_presentationTime", time + frame / 60f);
                            if (!reaction.MoveNext()) break;
                            peakTravel = Mathf.Max(peakTravel, hit.localPosition.magnitude);
                            peakTurn = Mathf.Max(peakTurn, Quaternion.Angle(hit.localRotation, Quaternion.identity));
                        }
                        Check(peakTravel > .001f && peakTravel < .1f && peakTurn > .2f && peakTurn < 9f,
                            "A direct hit needs visible, bounded whole-body recoil.");
                        if (!casting) { neutralTravel = peakTravel; neutralTurn = peakTurn; }
                        else Check(peakTravel < neutralTravel && peakTurn < neutralTurn,
                            "A fighter already swinging must absorb the hit with less recoil.");
                        for (int i = 0; i < bones.Length; i++)
                            Check(Quaternion.Angle(rotations[i], bones[i].localRotation) < .1f,
                                "Being hit must not replace or rewind the casting skeleton pose.");
                    }
                    finally { (reaction as IDisposable)?.Dispose(); }
                    Check(hit.localPosition == Vector3.zero && Quaternion.Angle(hit.localRotation, Quaternion.identity) < .01f,
                        "Cancelling hit feedback must restore its transform immediately.");
                }
                VerifyUpperBodyImpact(view, unit, time);
                var queues = Read<IDictionary>(view, "_reactionQueues");
                int pending = queues.Contains(actor) ? ((ICollection)queues[actor]).Count : 0;
                active.Add(actor);
                Invoke(view, "StopCharacterAttack", unit);
                Write(view, "_presentationTime", time);
                Write(unit, "HeavyRecoil", false);
                Write(unit, "RecoilDirection", Vector2.right);
                var repeated = (IEnumerator)Invoke(view, "FlashHit", unit);
                try
                {
                    Check(repeated.MoveNext(), "The initial hit must begin to push the fighter.");
                    Write(view, "_presentationTime", time + .035f);
                    Check(repeated.MoveNext() && hit.localPosition.x > .005f, "Expected a rightward impulse.");
                    var previousPose = hit.localPosition;
                    var previousRotation = hit.localRotation;
                    Write(unit, "HeavyRecoil", true);
                    Write(unit, "RecoilDirection", Vector2.left);
                    Invoke(view, "EnqueueHitReaction", unit);
                    Check(repeated.MoveNext() && Vector3.Distance(previousPose, hit.localPosition) < .001f &&
                        Quaternion.Angle(previousRotation, hit.localRotation) < .1f,
                        "A second impact must start from the interrupted recoil pose.");
                    float leftTravel = 0f;
                    for (int f = 1; f <= 15; f++)
                    {
                        Write(view, "_presentationTime", time + .035f + f / 60f);
                        if (!repeated.MoveNext()) break;
                        leftTravel = Mathf.Max(leftTravel, -hit.localPosition.x);
                    }
                    Check(leftTravel > previousPose.x && hit.localPosition == Vector3.zero &&
                        Quaternion.Angle(hit.localRotation, Quaternion.identity) < .01f,
                        "The heavier return hit must redirect recoil, then fully recover.");
                }
                finally { (repeated as IDisposable)?.Dispose(); }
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
                Write(unit, "RecoilDirection", oldDirection);
                Write(unit, "HeavyRecoil", oldHeavy);
                Write(unit, "RecoilRevision", oldRevision);
                Invoke(view, "UpdateUnitControlVisuals");
                Write(view, "_presentationTime", time);
            }
        }

        private static void VerifyUpperBodyImpact(BattleView view, object unit, float start)
        {
            Invoke(view, "StopCharacterAttack", unit);
            var chest = Read<Transform>(unit, "Chest");
            var head = Read<Transform>(unit, "HeadTop").parent;
            var body = Read<Transform>(unit, "ReactionRoot");
            Quaternion HeadFacing() => Quaternion.Inverse(body.rotation) * head.rotation;
            // Sample the same authored idle at the same times to isolate the reaction on each bone.
            const int samples = 33;
            var idleChest = new Quaternion[samples];
            var idleHead = new Quaternion[samples];
            void SetTime(int i) => Write(view, "_presentationTime", start + i * .01f);
            for (int i = 0; i < samples; i++)
            {
                SetTime(i);
                Invoke(view, "UpdateCharacterAnimations");
                idleChest[i] = chest.localRotation;
                idleHead[i] = HeadFacing();
            }
            float lightPeak = 0f;
            Write(unit, "RecoilDirection", Vector2.right);
            foreach (bool heavy in new[] { false, true })
            {
                SetTime(0);
                Write(unit, "HeavyRecoil", heavy);
                var recoil = (IEnumerator)Invoke(view, "FlashHit", unit);
                var torsoBend = new float[samples];
                var headBend = new float[samples];
                try
                {
                    for (int i = 0; i < samples; i++)
                    {
                        SetTime(i);
                        recoil.MoveNext();
                        Invoke(view, "UpdateCharacterAnimations");
                        torsoBend[i] = Quaternion.Angle(idleChest[i], chest.localRotation);
                        headBend[i] = Quaternion.Angle(idleHead[i], HeadFacing());
                    }
                }
                finally { (recoil as IDisposable)?.Dispose(); }
                float peak = torsoBend.Max(), headPeak = headBend.Max();
                Check(peak > 1f && headPeak > .5f,
                    "A hit must bend the animated chest and head independently of their idle motion.");
                Check(Array.FindIndex(torsoBend, v => v >= peak * .5f) < Array.FindIndex(headBend, v => v >= headPeak * .5f),
                    "The chest must absorb contact before the head catches up.");
                if (heavy) Check(peak > lightPeak, "A heavy impact must bend the torso farther than a basic hit.");
                else lightPeak = peak;
                Check(torsoBend[samples - 1] < .12f && headBend[samples - 1] < .12f,
                    "Both bones must return to their current animated pose after impact.");
            }
        }
    }
}
#endif
