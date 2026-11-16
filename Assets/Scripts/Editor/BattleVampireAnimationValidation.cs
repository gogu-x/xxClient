#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        private static void VerifyImportedVampireMotions(BattleView view, string actor)
        {
            var unit = Unit(view, actor);
            float time = Read<float>(view, "_presentationTime");
            var originalStyle = Read<object>(unit, "MotionStyle");
            bool originalBasic = Read<bool>(unit, "IsBasicAttack");
            var model = Read<Transform>(unit, "ModelFacing").GetChild(0);
            Check(Read<bool>(unit, "HasAuthoredAttacks"), "Vampire must use the supplied attacks.");
            foreach (var name in new[] { "BasicAttack", "OffensiveSkill", "DeathForward" }
                .Concat(VampireSpellMotions.All.Select(m => m.Name)))
            {
                string path = BattleVampireAnimationBuilder.OutputFolder + "/" + name + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                Check(clip != null && clip.isLooping == (name == "CastIdle") && clip.length > 1f,
                    "Only idle may loop; action clips must remain complete: " + name);
                Check(!AssetDatabase.GetDependencies(path).Any(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)),
                    "Animation resources must not pull duplicate FBX meshes/textures into the mobile build.");
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    Check(string.IsNullOrEmpty(binding.path) || model.Find(binding.path) != null,
                        "Unmapped animation bone: " + binding.path);
                    if (name != "DeathForward" && binding.path == "mixamorig:Hips" &&
                        (binding.propertyName == "m_LocalPosition.x" || binding.propertyName == "m_LocalPosition.z"))
                    {
                        var curve = AnimationUtility.GetEditorCurve(clip, binding);
                        Check(curve.keys.All(k => Mathf.Abs(k.value - curve.keys[0].value) < .0001f),
                            "An attack must stay inside its formation slot.");
                    }
                }
            }
            try
            {
                foreach (bool basic in new[] { true, false })
                {
                    var action = new BattleEvent { ActorId = actor, TargetId = "monster-validation-first",
                        SkillId = "3", BasicAttack = basic };
                    Invoke(view, "ConfigureSkillMotion", unit, action, Invoke(view, "CollectActionTargets", action));
                    Write(unit, "IsBasicAttack", basic);
                    Invoke(view, "PlayCharacterAttack", unit, .4f, time + 1f);
                    Check(Read<AnimationClipPlayable>(unit, "AttackClip").GetAnimationClip().name ==
                        (basic ? "BasicAttack" : "CastForward"), "Basic and offensive skills must select different supplied clips.");
                    Write(view, "_presentationTime", time + .3f);
                    Invoke(view, "UpdateCharacterAnimations");
                    // 从普攻切技能时，在同一时刻检查全身姿态连续。
                    var bones = model.GetComponentsInChildren<Transform>();
                    var rotations = bones.Select(b => b.localRotation).ToArray();
                    Write(unit, "IsBasicAttack", !basic);
                    Invoke(view, "PlayCharacterAttack", unit, .3f, time + 1.3f);
                    Invoke(view, "UpdateCharacterAnimations");
                    for (int i = 0; i < bones.Length; i++)
                        Check(Quaternion.Angle(rotations[i], bones[i].localRotation) < .12f,
                            "Switching supplied attack clips must preserve the current pose.");
                    Write(view, "_presentationTime", time);
                }
                var activeClip = Read<AnimationClipPlayable>(unit, "AttackClip");
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.SkillUsed,
                    ActorId = actor, TargetId = actor, SkillId = "4" });
                Check(Read<AnimationClipPlayable>(unit, "AttackClip").Equals(activeClip),
                    "Healing must preserve the current offensive motion.");
            }
            finally
            {
                Invoke(view, "StopCharacterAttack", unit);
                Write(unit, "MotionStyle", originalStyle);
                Write(unit, "IsBasicAttack", originalBasic);
                Write(view, "_presentationTime", time);
            }

            var victim = Seed(view, "vampire-death-validation", false, 500, 500);
            Write(victim, "IsBasicAttack", true);
            Invoke(view, "PlayCharacterAttack", victim, .3f, time + 1f);
            Write(view, "_presentationTime", time + .2f);
            Invoke(view, "UpdateCharacterAnimations");
            var deathModel = Read<Transform>(victim, "ModelFacing").GetChild(0);
            var deathBones = deathModel.GetComponentsInChildren<Transform>();
            var before = deathBones.Select(b => b.localRotation).ToArray();
            var hips = deathModel.Find("mixamorig:Hips");
            float initialHeight = hips.localPosition.y;
            Write(victim, "DeathStarted", true);
            Invoke(view, "FreezeCharacterForDeath", victim);
            var death = (IEnumerator)Invoke(view, "AnimateUnitDeath", victim);
            float start = Read<float>(view, "_presentationTime");
            var playable = Read<AnimationClipPlayable>(victim, "DeathMotion");
            float length = playable.GetAnimationClip().length;
            try
            {
                Check(death.MoveNext(), "Authored death must start before fading.");
                for (int i = 0; i < deathBones.Length; i++)
                    Check(Quaternion.Angle(before[i], deathBones[i].localRotation) < .12f,
                        "Death must blend from the interrupted pose.");
                Write(view, "_presentationTime", start + length * .6f);
                Check(death.MoveNext() && Math.Abs(playable.GetTime() - length * .6f) < .002f,
                    "Death must progress on the presentation clock.");
                Write(view, "_presentationTime", start + length);
                Check(death.MoveNext() && Math.Abs(playable.GetTime() - length) < .002f && hips.localPosition.y < initialHeight - .4f,
                    "The complete death clip must reach its fallen final pose before fade.");
                var hold = death.Current as IEnumerator;
                Check(hold != null && hold.MoveNext(), "The fallen pose must briefly remain visible.");
                Check(hold.MoveNext(), "Repeated advancement in one frame must not shorten the fallen-pose hold.");
                Write(view, "_presentationTime", start + length + .23f);
                Check(!hold.MoveNext() && death.MoveNext(), "Fade follows the full death and hold.");
                Write(view, "_presentationTime", start + length + .48f);
                Check(death.MoveNext(), "Corpse should remain visible during fade.");
                var block = new MaterialPropertyBlock();
                foreach (var renderer in Read<Renderer[]>(victim, "ModelRenderers"))
                {
                    renderer.GetPropertyBlock(block);
                    float alpha = block.GetColor("_Color").a;
                    Check(alpha > .2f && alpha < .8f, "All corpse meshes must fade together.");
                }
                Write(view, "_presentationTime", start + length + .8f);
                Check(!death.MoveNext() && !Read<Transform>(victim, "Sphere").gameObject.activeSelf,
                    "Death cleanup must hide the corpse after its full playback.");
                Invoke(view, "UpdateHealth", "vampire-death-validation", 500L, 500L);
                Check(!Read<bool>(victim, "DeathStarted") && Read<Transform>(victim, "Sphere").gameObject.activeSelf,
                    "Reviving/reusing a unit must restore its live pose and visibility.");
            }
            finally { (death as IDisposable)?.Dispose(); Write(view, "_presentationTime", time); }
        }
    }
}
#endif
