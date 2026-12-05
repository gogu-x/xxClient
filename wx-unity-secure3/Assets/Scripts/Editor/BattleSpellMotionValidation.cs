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
        private static void VerifyDuelCamera(BattleView view, string actor, string enemy)
        {
            var camera = Read<Camera>(view, "_battleCamera");
            var ui = Read<RectTransform>(view, "_referenceDesign");
            var exit = Read<RectTransform>(view, "_exitControl");
            var source = Unit(view, actor);
            var target = Unit(view, enemy);
            var foot = Read<Transform>(target, "Sphere");
            var huds = Read<IDictionary>(view, "_referenceUnitHuds");
            var label = Read<RectTransform>(huds[enemy], "Root");
            var headPosition = typeof(BattleView).GetMethod("UnitHeadPosition",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Vector2 ScreenHead() => camera.WorldToScreenPoint((Vector3)headPosition.Invoke(null, new[] { target }));
            Vector2 ScreenLabel() => RectTransformUtility.WorldToScreenPoint(null, label.position);
            var start = Read<float>(view, "_presentationTime");
            var cameraPos = camera.transform.localPosition;
            float size = camera.orthographicSize;
            var framing = Read<Vector2>(view, "_framingOffset");
            var kick = Read<Vector2>(view, "_contactKick");
            var kickAt = Read<float>(view, "_contactKickAt");
            var kickAction = Read<ulong>(view, "_contactKickAction");
            var local = Read<string>(view, "_localDamageUnitId");
            var live = Read<bool>(view, "_hasBattleSession");
            var heavy = Read<bool>(target, "HeavyRecoil");
            void Frame(float t, Vector2 impulse)
            {
                // The framing interpolation gets the same inputs in both samples, isolating the contact impulse.
                camera.orthographicSize = 4.25f;
                Write(view, "_framingOffset", Vector2.zero);
                Write(view, "_presentationTime", t);
                Write(view, "_contactKick", impulse);
                Invoke(view, "UpdateDuelCamera");
                Invoke(view, "RefreshReferenceHealth");
            }
            try
            {
                Check(camera.transform.forward.y < -.1f && Mathf.Abs(camera.transform.forward.x) > .04f,
                    "The battle camera should look down at the floor from a three-quarter angle.");
                camera.orthographicSize = 5f;
                camera.transform.localPosition = Read<Vector3>(view, "_cameraHomePosition");
                foreach (var fraction in new[] { new Vector2(.35f, .42f), new Vector2(.66f, .70f) })
                {
                    float x = ui.rect.width * fraction.x, y = ui.rect.height * fraction.y;
                    var floor = (Vector3)Invoke(view, "ReferenceWorld", x, y);
                    var anchored = ui.TransformPoint(new Vector3(ui.rect.xMin + x, ui.rect.yMax - y));
                    var screen = RectTransformUtility.WorldToScreenPoint(null, anchored);
                    Check(Vector2.Distance(camera.WorldToScreenPoint(floor), screen) < 1f,
                        "Back and front formation anchors must project to their intended screen coordinates.");
                }
                Write(view, "_hasBattleSession", true);
                Write(view, "_localDamageUnitId", actor);
                Write(target, "HeavyRecoil", true);
                var impact = new BattleEvent { Action = 7931, ActorId = actor, TargetId = enemy, Critical = true };
                Invoke(view, "AccentMeleeContact", source, target, impact);
                Vector2 impulse = Read<Vector2>(view, "_contactKick");
                Check(impulse.magnitude > .001f && impulse.magnitude < camera.orthographicSize * .02f,
                    "A local heavy contact should move the camera by a bounded amount.");
                var originalFoot = foot.position;
                var originalControl = exit.position;
                Frame(start + .03f, Vector2.zero);
                Vector3 neutral = camera.transform.localPosition;
                Vector2 head = ScreenHead(), bar = ScreenLabel();
                Frame(start + .03f, impulse);
                Check(Vector3.Distance(camera.transform.localPosition, neutral) > .001f &&
                    Vector2.Distance(ScreenHead() - head, ScreenLabel() - bar) < 1f,
                    "A contact push must move the projected health bar with its fighter's head.");
                Frame(start + .2f, impulse);
                Check(Vector3.Distance(camera.transform.localPosition, neutral) < .001f &&
                    foot.position == originalFoot && exit.position == originalControl,
                    "After the impulse the framing must settle, with unchanged footing and command HUD.");
            }
            finally
            {
                camera.transform.localPosition = cameraPos;
                camera.orthographicSize = size;
                Write(view, "_framingOffset", framing);
                Write(view, "_contactKick", kick);
                Write(view, "_contactKickAt", kickAt);
                Write(view, "_contactKickAction", kickAction);
                Write(view, "_localDamageUnitId", local);
                Write(view, "_hasBattleSession", live);
                Write(view, "_presentationTime", start);
                Write(target, "HeavyRecoil", heavy);
                Invoke(view, "RefreshReferenceHealth");
            }
        }

        private static void VerifyEnemiesAttackStunnedTarget(BattleView view)
        {
            const string player = "stationary-player";
            var victim = Seed(view, player, false, 1000, 1000);
            var enemies = Enumerable.Range(1, 3)
                .Select(i => Seed(view, "monster-surround-" + i, true, 100, 100)).ToArray();
            Invoke(view, "LayoutReferenceFormation");
            foreach (var fighter in enemies.Append(victim))
                Read<Transform>(fighter, "Sphere").position = Read<Vector3>(fighter, "Home");
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusApplied,
                ActorId = "monster-surround-1", TargetId = player, StatusType = StatusType.Stun,
                StatusInstanceId = 67001, StatusVersion = 1 });
            float start = Read<float>(view, "_presentationTime");
            var feet = Read<Transform>(victim, "Sphere");
            Vector3 stopped = feet.position;
            const float dt = 1f / 60f;
            float time = start;
            long hp = 1000;
            try
            {
                for (int wave = 0; wave < 3; wave++)
                {
                    var swings = new IEnumerator[enemies.Length];
                    ulong first = (ulong)(67010 + wave * 3);
                    for (int i = 0; i < enemies.Length; i++)
                    {
                        var attack = new BattleEvent { Type = BattleEventType.SkillUsed, ActorId = Read<string>(enemies[i], "UnitId"),
                            TargetId = player, SkillId = "11", BasicAttack = true, Action = first + (ulong)i };
                        Invoke(view, "RecordTimelineMarker", attack);
                        swings[i] = (IEnumerator)Invoke(view, "AnimateAction", attack);
                        Read<Dictionary<ulong, List<BattleEvent>>>(enemies[i], "LatchedHits")[attack.Action] = new List<BattleEvent>();
                        Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.Damage,
                            ActorId = attack.ActorId, TargetId = player, Action = attack.Action,
                            SkillId = attack.SkillId, HpBefore = hp, HpAfter = hp - 10 });
                        hp -= 10;
                    }
                    for (int frame = 0; frame < 180; frame++)
                    {
                        time += dt;
                        Write(view, "_presentationTime", time);
                        for (int i = 0; i < swings.Length; i++)
                            if (swings[i] != null && !swings[i].MoveNext()) swings[i] = null;
                        Invoke(view, "UpdateMeleeMovement", dt);
                        Invoke(view, "UpdateCharacterAnimations");
                    }
                    for (int i = 0; i < enemies.Length; i++)
                    {
                        float gap = Vector3.Distance(feet.position, Read<Transform>(enemies[i], "Sphere").position);
                        ulong action = first + (ulong)i;
                        Check(Read<ulong>(enemies[i], "LastBladeContact") == action &&
                            !Read<Dictionary<ulong, List<BattleEvent>>>(enemies[i], "LatchedHits").ContainsKey(action),
                            $"Enemy {i + 1} missed contact or damage in wave {wave + 1} (distance {gap:F3}).");
                    }
                    Check(Read<bool>(victim, "IsStunned") && feet.position == stopped,
                        "Surrounding attacks must keep the stunned target stationary.");
                }
            }
            finally
            {
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusRemoved,
                    TargetId = player, StatusInstanceId = 67001, StatusVersion = 1 });
                Write(view, "_presentationTime", start);
            }
        }

        private static void VerifyPartyMeleeFooting(BattleView view)
        {
            var allies = new[] { Seed(view, "footing-lead", false, 500, 500), Seed(view, "footing-wing", false, 500, 500) };
            var enemies = new[] { Seed(view, "monster-footing-lead", true, 500, 500), Seed(view, "monster-footing-wing", true, 500, 500) };
            var fighters = allies.Concat(enemies).ToArray();
            var feet = fighters.Select(fighter => Read<Transform>(fighter, "Sphere")).ToArray();
            float openingGap = Vector3.Distance(feet[0].position, feet[2].position);
            var inReach = typeof(BattleView).GetMethod("InStrikingDistance",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            // 双方同时集火前排，然后改点后排，连续检查落脚点和实际攻击距离。
            for (int focus = 0; focus < 2; focus++)
            {
                foreach (var ally in allies) Write(ally, "MeleeTarget", enemies[focus]);
                foreach (var enemy in enemies) Write(enemy, "MeleeTarget", allies[focus]);
                for (int frame = 0; frame < 120; frame++) Invoke(view, "UpdateMeleeMovement", 1f / 30f);
                var engaged = feet.Select(foot => foot.position).ToArray();
                if (!Read<bool>(view, "_wideBattleLayout"))
                {
                    // 两翼同时集火时，都在范围内也不能站到同一处。
                    int wing = 1 - focus;
                    var gap = engaged[wing] - engaged[wing + 2];
                    gap.y *= .78f;
                    float height = Read<Vector3>(allies[wing], "BaseScale").y * 1.105f;
                    Check(gap.magnitude > height * .32f,
                        "In portrait, the two fighters flanking separate targets must not occupy the same footprint.");
                }
                for (int frame = 0; frame < 180; frame++)
                {
                    Invoke(view, "UpdateMeleeMovement", 1f / 30f);
                    for (int i = 0; i < fighters.Length; i++)
                    {
                        Check(Vector3.Distance(feet[i].position, engaged[i]) < openingGap * .03f,
                            "A fighter in a sustained 2v2 engagement must keep its footing.");
                    }
                }
                foreach (var fighter in fighters)
                    Check((bool)inReach.Invoke(null, new[] { fighter, Read<object>(fighter, "MeleeTarget") }),
                        "Both teammates must finish in striking distance of the designated enemy.");
            }
        }

        private static void VerifySpellMotions(BattleView view, string actor, string first, string second)
        {
            var unit = Unit(view, actor);
            float time = Read<float>(view, "_presentationTime");
            var bones = Read<Transform[]>(Read<object>(unit, "PoseBlend"), "Bones");
            var sphere = Read<Transform>(unit, "Sphere");
            var hp = Read<Dictionary<string, long>>(view, "_unitHp");
            var roster = Read<IDictionary>(view, "_unitVisuals");
            var saved = hp.Keys.ToDictionary(id => id, id => (
                hp: hp[id],
                dead: Read<bool>(roster[id], "DeathStarted"),
                target: Read<object>(roster[id], "MeleeTarget"),
                strideWeight: Read<float>(roster[id], "StrideWeight"),
                stepPhase: Read<float>(roster[id], "StepPhase"),
                velocity: Read<Vector3>(roster[id], "MoveVelocity"),
                stunned: Read<bool>(roster[id], "IsStunned"),
                position: Read<Transform>(roster[id], "Sphere").position));
            var target = Read<Transform>(Unit(view, second), "Sphere");
            float now = time;
            int heavyCount = 0;
            Read<HashSet<string>>(unit, "AlternateGestures").Clear();
            const float dt = 1f / 60f;
            void Advance()
            {
                now += dt;
                Write(view, "_presentationTime", now);
                Invoke(view, "UpdateMeleeMovement", dt);
                Invoke(view, "UpdateCharacterAnimations");
            }

            ulong id = 7000;
            float Attack(string targetId, bool basic, int expectedBeat, bool stunDuringWindup = false)
            {
                bool thrust = !basic && ++heavyCount % 2 == 0;
                var action = new BattleEvent { Type = BattleEventType.SkillUsed, ActorId = actor,
                    TargetId = targetId, SkillId = basic ? "1" : "3", BasicAttack = basic, Action = ++id };
                Invoke(view, "RecordTimelineMarker", action);
                var routine = (IEnumerator)Invoke(view, "AnimateAction", action);
                try
                {
                    bool swung = false;
                    var hand = Read<Transform>(unit, "StrikeHand");
                    var tip = Read<Transform>(unit, "WeaponTip");
                    Check(hand != null && tip != null && tip.IsChildOf(hand), "The blade tip must follow the striking hand.");
                    var grip = Read<Transform>(unit, "WeaponGrip");
                    var contactFor = typeof(BattleView).GetMethod("MeleeContactPoint",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    float impactGap = float.PositiveInfinity;
                    Vector3 attachment = hand.InverseTransformPoint(tip.position);
                    Vector3 firstSample = Vector3.zero;
                    float tipTravel = 0f;
                    int steps = 0;
                    while (routine.MoveNext())
                    {
                        Check(++steps < 180, "Melee action must finish.");
                        if (stunDuringWindup && Read<ulong>(unit, "SwingAction") == action.Action &&
                            !Read<bool>(unit, "IsStunned"))
                            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.ActionSkipped,
                                ActorId = actor, Action = action.Action + 1000, Reason = BattleEventReason.Stunned });
                        Advance();
                        if (!Read<bool>(unit, "AttackPlaying") || Read<bool>(unit, "AttackRecovering") ||
                            Read<ulong>(unit, "SwingAction") != action.Action) continue;
                        var clip = Read<AnimationClipPlayable>(unit, "AttackClip").GetAnimationClip();
                        Check(Read<int>(unit, "ComboBeat") == expectedBeat,
                            "Unexpected combo beat for " + targetId + "; expected " + expectedBeat + ".");
                        string motion = !basic || expectedBeat == 2 ? "SkillMotion" :
                            expectedBeat == 1 ? "FollowUpMotion" : "BasicMotion";
                        var expectedMotion = Read<AnimationClipPlayable>(unit, motion);
                        Check(thrust ? clip.name == "RightHandAxeDrive" : clip == expectedMotion.GetAnimationClip(),
                            "The selected clip must match the combo beat or the alternating heavy thrust.");
                        Check(Vector3.Distance(hand.InverseTransformPoint(tip.position), attachment) < .005f,
                            "Weapon geometry must remain attached during impact and recovery.");
                        var tipHere = sphere.InverseTransformPoint(tip.position);
                        float afterImpact = now - Read<float>(unit, "AttackReleaseAt");
                        if (afterImpact >= 0f && afterImpact <= .025f)
                        {
                            var contact = (Vector3)contactFor.Invoke(null, new[] { unit, Unit(view, targetId) });
                            impactGap = Mathf.Min(impactGap, Vector3.Distance(tip.position, contact));
                            if (afterImpact < dt)
                            {
                                var facing = Read<Transform>(unit, "ModelFacing");
                                if (clip.name == "RightHandAxeDrive")
                                {
                                    var offHand = bones.Single(b => b.name == "mixamorig:LeftHand");
                                    Check(Vector3.Distance(offHand.position, contact) >
                                        Vector3.Distance(tip.position, contact) + Read<Vector3>(unit, "BaseScale").y * .12f,
                                        "The axe edge must reach the target ahead of the empty left hand.");
                                }
                                var stroke = clip.name == "RightHandAxeDrive" ? facing.forward :
                                    facing.right * Read<float>(unit, "AttackTurnSign") -
                                    facing.up * (clip.name == "OffensiveSkill" ? 2.4f : .95f);
                                var cuttingEdge = Vector3.ProjectOnPlane(tip.position - grip.position, grip.up);
                                Check(Vector3.Dot(cuttingEdge.normalized, stroke.normalized) > 0f,
                                    clip.name + " must present its sharpened edge at contact.");
                            }
                        }
                        if (!swung)
                        {
                            firstSample = tipHere;
                            VerifyMeleeClipTempo(view, unit, clip.length);
                        }
                        tipTravel = Mathf.Max(tipTravel, Vector3.Distance(tipHere, firstSample));
                        swung = true;
                    }
                    Check(swung, "A reachable server-selected target must receive a melee swing.");
                    float queuedEnd = (float)Invoke(view, "AttackClipTime", unit);
                    Check(!Read<bool>(unit, "AttackRecovering") && Read<float>(unit, "AttackBlendEnd") > now &&
                        queuedEnd < Read<float>(unit, "AttackClipDuration"), "Freeing the queue must leave the recovery playing.");
                    Advance();
                    Check((float)Invoke(view, "AttackClipTime", unit) > queuedEnd,
                        "The outgoing clip must continue sampling new poses after its action window.");
                    if (stunDuringWindup)
                        Check(Read<bool>(unit, "IsStunned") && Read<ulong>(unit, "LastBladeContact") == action.Action,
                            "A later skipped action must not truncate an already confirmed swing before contact.");
                    Check(tipTravel > .025f, "Weapon contact must include real movement of the equipped blade.");
                    Check(impactGap < Read<Vector3>(unit, "BaseScale").y * .055f,
                        "The actual blade must cross the selected torso on impact. Gap: " + impactGap);
                    return Read<float>(unit, "AttackReleaseAt") - Read<float>(unit, "AttackBlendStart");
                }
                finally { (routine as IDisposable)?.Dispose(); }
            }

            try
            {
                foreach (var idToHide in saved.Keys.Where(k => k != actor && k != second))
                {
                    hp[idToHide] = 0;
                    Write(roster[idToHide], "DeathStarted", true);
                }
                float openingGap = Vector3.Distance(sphere.position, target.position);
                var mixer = Read<AnimationMixerPlayable>(unit, "AttackMixer");
                for (int frame = 0; frame < 90; frame++)
                {
                    Advance();
                    if (Vector3.Distance(sphere.position, target.position) > openingGap * .9f)
                        Check(mixer.GetInputWeight(1) == 0f && mixer.GetInputWeight(2) == 0f,
                            "Approaching a distant opponent must not raise or swing the axe.");
                }
                float combatGap = Vector3.Distance(sphere.position, target.position);
                Check(combatGap > .001f && combatGap < openingGap * .55f,
                    "Opponents must close into striking range before their first input.");
                Check(mixer.GetInputWeight(2) > .5f && mixer.GetInputWeight(0) > .1f,
                    "A fighter in reach must hold a ready blade while the breathing motion continues.");

                var engaged = sphere.position;
                Invoke(view, "LayoutReferenceFormation");
                Check(Vector3.Distance(sphere.position, engaged) < .001f,
                    "Refreshing the formation must preserve an engaged fighter's position.");
                float lightWindup = Attack(second, true, 0);
                float followUpWindup = Attack(second, true, 1);
                Check(followUpWindup < lightWindup, "The follow-up stab must reach contact sooner than the opener.");
                Attack(second, true, 2);
                float heavyWindup = Attack(second, false, 0);
                Check(lightWindup > 0f && heavyWindup > lightWindup + dt,
                    "Heavy attacks must telegraph contact later than light attacks.");
                var body = Read<Transform>(unit, "CastRoot");
                float attackEnd = Read<float>(unit, "AttackBlendEnd");
                for (int frame = 0; frame < 45; frame++)
                {
                    var prior = body.localRotation;
                    Advance();
                    if (now >= attackEnd - dt && now <= attackEnd + .2f)
                        Check(Quaternion.Angle(prior, body.localRotation) < 2f,
                            "Returning to guard must not switch the entire body angle in one frame.");
                }
                Check(Vector3.Distance(sphere.position, engaged) < openingGap * .2f &&
                    Vector3.Distance(sphere.position, target.position) < openingGap * .55f,
                    "A completed swing and the idle interval must both preserve engagement.");
                for (int frame = 0; frame < 60; frame++) Advance();
                Attack(second, true, 0, stunDuringWindup: true);
                Advance();
                Invoke(view, "SetUnitStunned", unit, false);
                Attack(second, true, 0);

                var next = Read<Transform>(Unit(view, first), "Sphere");
                next.position = sphere.position + Vector3.right * (combatGap + openingGap * .32f);
                hp[first] = saved[first].hp;
                Write(roster[first], "DeathStarted", false);
                float before = Vector3.Distance(sphere.position, next.position);
                Attack(first, false, 0);
                Check(Vector3.Distance(sphere.position, next.position) < before &&
                    Vector3.Distance(sphere.position, engaged) > openingGap * .04f,
                    "Changing the server target must move the fighter from its current position.");
                target.position = sphere.position - Vector3.right * (combatGap + openingGap * .32f);
                Attack(second, true, 0);
                Attack(second, true, 1);
                // Force a reversal while running, with stationary opponents on either side.
                Write(roster[first], "IsStunned", true);
                Write(roster[second], "IsStunned", true);
                Vector3 origin = sphere.position;
                float runDistance = Mathf.Max(openingGap * 2f, 2f);
                next.position = origin + Vector3.right * runDistance;
                target.position = origin - Vector3.right * runDistance;
                Write(unit, "MeleeTarget", roster[first]);
                for (int frame = 0; frame < 10; frame++) Advance();
                float running = Read<Vector3>(unit, "MoveVelocity").x;
                Check(running > .01f, "Expected rightward pursuit before reversing target.");
                Write(unit, "MeleeTarget", roster[second]);
                Advance();
                float braking = Read<Vector3>(unit, "MoveVelocity").x;
                Check(braking >= 0f && braking < running, "Retargeting while running must brake before reversing.");
                for (int frame = 0; frame < 25; frame++) Advance();
                Check(Read<Vector3>(unit, "MoveVelocity").x < -.01f,
                    "After braking, the fighter must pursue the new opponent.");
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
                foreach (var pair in saved)
                {
                    hp[pair.Key] = pair.Value.hp;
                    Write(roster[pair.Key], "DeathStarted", pair.Value.dead);
                    Write(roster[pair.Key], "MeleeTarget", pair.Value.target);
                    Write(roster[pair.Key], "StrideWeight", pair.Value.strideWeight);
                    Write(roster[pair.Key], "StepPhase", pair.Value.stepPhase);
                    Write(roster[pair.Key], "MoveVelocity", pair.Value.velocity);
                    Write(roster[pair.Key], "IsStunned", pair.Value.stunned);
                    Read<Transform>(roster[pair.Key], "Sphere").position = pair.Value.position;
                }
                Invoke(view, "StopCharacterAttack", unit);
                Invoke(view, "ClearSkillCues");
                Write(view, "_presentationTime", time);
            }
        }

        private static void VerifyMeleeClipTempo(BattleView view, object unit, float clipLength)
        {
            float previousTime = Read<float>(view, "_presentationTime");
            float start = Read<float>(unit, "AttackBlendStart");
            float contact = Read<float>(unit, "AttackReleaseAt");
            float end = Read<float>(unit, "AttackBlendEnd");
            float Sample(float t)
            {
                Write(view, "_presentationTime", t);
                return (float)Invoke(view, "AttackClipTime", unit);
            }
            try
            {
                float load = Sample(Mathf.Lerp(start, contact, .15f)) - Sample(start);
                float strike = Sample(contact) - Sample(Mathf.Lerp(start, contact, .85f));
                float follow = Sample(Mathf.Lerp(contact, end, .15f)) - Sample(contact);
                float settle = Sample(end) - Sample(Mathf.Lerp(contact, end, .85f));
                Check(strike > load * 1.25f && follow > settle * 1.25f,
                    "The blade must accelerate into contact and slow through the end of the follow-through.");
                float authoredContact = clipLength * Read<float>(unit, "AttackClipReleaseNormalized");
                Check(Mathf.Abs(Sample(contact) - authoredContact) < .002f && Mathf.Abs(Sample(end) - clipLength) < .002f,
                    "Melee timing must retain the authored contact pose and complete the recovery on schedule.");
            }
            finally { Write(view, "_presentationTime", previousTime); }
        }
    }
}
#endif
