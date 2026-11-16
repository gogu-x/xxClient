#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        private static void VerifyPoseContinuity(BattleView view, string actor)
        {
            var unit = Unit(view, actor);
            float time = Read<float>(view, "_presentationTime");
            var blend = Read<object>(unit, "PoseBlend");
            var bones = Read<Transform[]>(blend, "Bones");
            var rotations = new Quaternion[bones.Length];
            var positions = new Vector3[bones.Length];
            Action save = () => { for (int i = 0; i < bones.Length; i++) { rotations[i] = bones[i].localRotation; positions[i] = bones[i].localPosition; } };
            Action assertSame = () => {
                for (int i = 0; i < bones.Length; i++)
                    Check(Quaternion.Angle(rotations[i], bones[i].localRotation) < .12f &&
                        Vector3.Distance(positions[i], bones[i].localPosition) < .001f,
                        "Pose discontinuity on " + bones[i].name + ": chained/cancelled attacks must preserve every bone on their first frame.");
            };
            try
            {
                foreach (float duration in new[] { 1f, .12f })
                {
                    Invoke(view, "StopCharacterAttack", unit);
                    Write(view, "_presentationTime", time);
                    Write(unit, "IsBasicAttack", false);
                    Invoke(view, "PlayCharacterAttack", unit, duration * .4f, time + duration);
                    Write(view, "_presentationTime", time + duration * .3f);
                    Invoke(view, "UpdateCharacterAnimations"); save();
                    var cast = Read<Transform>(unit, "CastRoot");
                    var castRotation = cast.localRotation; var castPosition = cast.localPosition;
                    Invoke(view, "PlayCharacterAttack", unit, duration * .2f, time + duration * 1.3f);
                    Invoke(view, "UpdateCharacterAnimations"); assertSame();
                    Check(Quaternion.Angle(castRotation, cast.localRotation) < .1f &&
                        Vector3.Distance(castPosition, cast.localPosition) < .001f, "The cast transform must blend with the skeleton.");
                    Write(view, "_presentationTime", time + duration * .32f);
                    Invoke(view, "UpdateCharacterAnimations"); save();
                    Invoke(view, "UpdateCharacterAnimations"); assertSame();

                    float releaseAt = Read<float>(unit, "AttackReleaseAt");
                    const float epsilon = .0001f;
                    Write(view, "_presentationTime", releaseAt - epsilon);
                    float before = (float)Invoke(view, "AttackClipTime", unit);
                    Write(view, "_presentationTime", releaseAt);
                    float at = (float)Invoke(view, "AttackClipTime", unit);
                    Write(view, "_presentationTime", releaseAt + epsilon);
                    float after = (float)Invoke(view, "AttackClipTime", unit);
                    float speedBefore = (at - before) / epsilon, speedAfter = (after - at) / epsilon;
                    Check(speedBefore > 0 && speedAfter > 0 &&
                        Mathf.Abs(speedBefore - speedAfter) / Mathf.Max(speedBefore, speedAfter) < .12f,
                        "Clip speed must stay continuous at release, without a hitch or reversal.");
                    Invoke(view, "UpdateCharacterAnimations"); save();
                    Invoke(view, "FinishCharacterAttack", unit);
                    Invoke(view, "UpdateCharacterAnimations"); assertSame();
                }
            }
            finally { Invoke(view, "StopCharacterAttack", unit); Write(view, "_presentationTime", time); }
        }

        private static void VerifySkillReadability(BattleView view, string actor, string enemy)
        {
            var unit = Unit(view, actor);
            float time = Read<float>(view, "_presentationTime");
            try
            {
                foreach (var pair in new Dictionary<string, string> {
                    { "4", "Heal" }, { "5", "Attribute" }, { "6", "Stun" },
                    { "7", "Silence" }, { "8", "Dot" }, { "9", "Hot" }, { "unknown", "Unknown" } })
                    Check(Invoke(view, "ResolveSkillKind", pair.Key, 1).ToString() == pair.Value,
                        "Visual style must follow the exported effects: " + pair.Key);
                Check(Invoke(view, "SkillSummary", "7", 1).ToString() == "伤害·沉默",
                    "A multi-effect skill must explain both damage and silence.");
                Check(Invoke(view, "ResolveSkillKind", "2", 3).ToString() == "Area", "Multi-target damage must have an area style.");
                var action = new BattleEvent { Type = BattleEventType.SkillUsed, ActorId = actor, TargetId = enemy, SkillId = "7", Action = 991 };
                var targets = Invoke(view, "CollectActionTargets", action);
                Write(unit, "IsBasicAttack", false);
                Invoke(view, "PlayCharacterAttack", unit, .3f, time + .7f);
                Invoke(view, "BeginSkillCue", unit, action, targets, time + .4f, time + .7f);
                var cue = Read<object>(unit, "Cue");
                var label = Read<TMPro.TextMeshPro>(cue, "Label");
                Check(label.text == "蓄力·伤害·沉默" && Read<LineRenderer>(cue, "Progress").enabled,
                    "The caster must show the actual effect and cast progress.");
                var marks = Read<List<SpriteRenderer>>(cue, "Targets");
                Check(marks.Count == 1 && marks[0].enabled, "Only actual skill targets should be marked.");
                Invoke(view, "CancelSkillCue", unit, 999UL);
                Check(!Read<bool>(cue, "Cancelled"), "A previous action cannot cancel the current cue.");
                Write(view, "_presentationTime", time + .4f);
                Invoke(view, "UpdateSkillCues");
                Check(!marks[0].enabled && !Read<LineRenderer>(cue, "Progress").enabled,
                    "Target marks and progress must disappear at impact, without implying another pending hit.");
                Invoke(view, "CancelSkillCue", unit, 991UL);
                Check(label.text.StartsWith("中断·") && !marks[0].enabled, "Cancellation must immediately clear target marks.");
                Write(view, "_presentationTime", time + .8f);
                Invoke(view, "UpdateSkillCues");
                Check(!Read<GameObject>(cue, "Root").activeSelf, "Expired skill cues must hide instead of accumulating.");
                Invoke(view, "RecordReferenceEvent", action);
                var log = Read<TMPro.TMP_Text>(view, "_battleStatusText");
                log.ForceMeshUpdate(true);
                Check(log.text.Contains("伤害·沉默") && log.textInfo.characterCount > 0,
                    "Removing the decorative buttons must preserve meaningful skill feedback in the battle log.");
                // 颜色必须实际写入主符环，沉默用交叉封印；抵达后不得突然放大。
                var flight = (IEnumerator)Invoke(view, "AnimateSpiritOrb", unit, Unit(view, enemy), .2f, 9951UL, false, false);
                try
                {
                    Check(flight.MoveNext(), "A silence projectile must start.");
                    var effects = Read<HashSet<GameObject>>(view, "_transientEffects");
                    var root = effects.First(x => x != null && x.name == "SpiritOrb-9951-" + enemy);
                    var halo = root.transform.Find("OrbHalo").GetComponent<SpriteRenderer>();
                    Check(halo.color.b > halo.color.r && halo.color.r > halo.color.g &&
                        root.transform.Find("SilenceCrossA") != null && !root.transform.Find("OrbCore").GetComponent<SpriteRenderer>().enabled,
                        "Silence must have a purple halo and crossed seal, not the generic white orb.");
                    Vector3 scale = halo.transform.localScale;
                    Write(view, "_presentationTime", time + 1f);
                    Check(flight.MoveNext() && Vector3.Distance(scale, halo.transform.localScale) < .001f,
                        "The flight-to-fade transition must preserve its initial size.");
                }
                finally { (flight as IDisposable)?.Dispose(); }
            }
            finally { Invoke(view, "StopCharacterAttack", unit); Write(view, "_presentationTime", time); }
        }
    }
}
#endif
