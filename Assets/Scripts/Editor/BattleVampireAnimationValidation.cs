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
        private static void VerifyMonsterRoster(BattleView view)
        {
            var models = new System.Collections.Generic.HashSet<string>();
            var roster = (string[])typeof(BattleView).GetField("MonsterModels",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            Check(roster.Length >= 8, "The eight Mixamo enemies must all be available in the tower.");
            for (int slot = 1; slot <= roster.Length; slot++)
            {
                var unit = Seed(view, "monster-10-" + slot, true, 100, 100);
                var body = Read<Transform>(unit, "Body");
                var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
                Check(models.Add(AssetDatabase.GetAssetPath(skin.sharedMesh)), "Tower slots must select different monster meshes.");
                Check(body.GetComponentsInChildren<MeshRenderer>().Length == 0, "An exported helper mesh is visible.");
                foreach (var name in new[] { "IdleClip", "BasicMotion", "SkillMotion", "Locomotion", "DeathMotion" })
                {
                    var clip = Read<AnimationClipPlayable>(unit, name).GetAnimationClip();
                    Check(clip != null && clip.length > .1f && !clip.empty, "Missing monster action: " + name);
                }
            }
            var first = Seed(view, "monster-1-1", true, 100, 100);
            VerifyMonsterModel(first, "StoneKing");
            VerifyHammerContactFrames(view, first);
            VerifyMonsterModel(Seed(view, "monster-2-1", true, 100, 100), "Nightshade");
            VerifyHammerFacing(view, first);
        }

        private static void VerifyMonsterModel(object unit, string modelName)
        {
            string path = $"Assets/Resources/Characters/MixamoMonsters/{modelName}/{modelName}.fbx";
            var skins = Read<Transform>(unit, "Body").GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Check(skins.Length > 0 && skins.All(s => AssetDatabase.GetAssetPath(s.sharedMesh) == path),
                $"Expected {modelName} for {Read<string>(unit, "UnitId")}.");
            if (modelName != "StoneKing") return;
            Check(skins.Any(s => s.sharedMesh.name == "StoneKing_Hammer"),
                "The first monster needs its skinned stone hammer.");
            foreach (var material in skins.SelectMany(s => s.sharedMaterials))
                Check(material != null && material.mainTexture?.name == "StoneKing_BaseColor" &&
                    material.GetTexture("_BumpMap")?.name == "StoneKing_Normal" &&
                    material.HasProperty("_MetallicGlossMap") && material.GetTexture("_MetallicGlossMap")?.name == "StoneKing_Surface",
                    "The stone body and hammer must use the authored color, normal and metal/smoothness maps.");
        }

        private static void VerifyHammerContactFrames(BattleView view, object unit)
        {
            foreach (bool basic in new[] { true, false })
            {
                Write(unit, "IsBasicAttack", basic);
                Invoke(view, "SelectAttackMotion", unit);
                var clip = Read<AnimationClipPlayable>(unit, "AttackClip").GetAnimationClip();
                float contactFrame = Read<float>(unit, "AttackClipReleaseNormalized") * clip.length * clip.frameRate;
                Check(clip.name == (basic ? "Strike" : "Heavy") && Mathf.Abs(contactFrame - (basic ? 12 : 30)) < .02f,
                    "The selected hammer attack must release at its authored contact frame.");
            }
        }

        private static void VerifyHammerFacing(BattleView view, object unit)
        {
            const string targetId = "hammer-aim-target";
            var target = Read<Transform>(Seed(view, targetId, false, 100, 100), "Sphere");
            var sphere = Read<Transform>(unit, "Sphere");
            var facing = Read<Transform>(unit, "ModelFacing");
            var targets = Invoke(view, "CollectActionTargets", new BattleEvent { ActorId = "monster-1-1", TargetId = targetId });
            var aim = typeof(BattleView).GetMethod("AimCharacterAttack",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var start = target.position;
            float time = Read<float>(view, "_presentationTime");
            try
            {
                foreach (float x in new[] { -1f, 1f })
                {
                    Invoke(view, "StopCharacterAttack", unit);
                    var direction = new Vector3(x, 0f, -1f);
                    target.position = sphere.position + sphere.TransformDirection(direction);
                    Write(view, "_presentationTime", time);
                    Write(unit, "IsBasicAttack", false);
                    aim.Invoke(null, new[] { unit, targets });
                    Invoke(view, "PlayCharacterAttack", unit, .25f, time + 1f);
                    Write(view, "_presentationTime", time + .25f);
                    Invoke(view, "UpdateCharacterFacing", unit);
                    Check(Vector3.Angle(facing.localRotation * Vector3.forward, direction) < .1f,
                        "At contact the heavy hammer must face the target's ground position.");
                }
            }
            finally
            {
                target.position = start;
                Write(view, "_presentationTime", time);
                Invoke(view, "StopCharacterAttack", unit);
            }
        }

        private static void VerifyCombatantSurface(BattleView view, string id, bool monster)
        {
            var model = Read<Transform>(Unit(view, id), "ModelFacing").GetChild(0);
            var body = model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials)
                .Where(m => m != null && m.renderQueue < (int)UnityEngine.Rendering.RenderQueue.AlphaTest)
                .Distinct().ToArray();
            string meshPath = AssetDatabase.GetAssetPath(model.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh);
            string directory = meshPath.Substring(0, meshPath.LastIndexOf('/') + 1);
            Check(body.Length > 0 && body.All(m => m.shader.name == "XiuXian/Battle/CombatantSurface" &&
                m.mainTexture != null && AssetDatabase.GetAssetPath(m.mainTexture).StartsWith(directory)),
                "Characters must retain their own textures in combat: " + id);
        }

        private static void VerifyImportedVampireMotions(BattleView view, string actor)
        {
            var unit = Unit(view, actor);
            float time = Read<float>(view, "_presentationTime");
            var originalStyle = Read<object>(unit, "MotionStyle");
            bool originalBasic = Read<bool>(unit, "IsBasicAttack");
            var model = Read<Transform>(unit, "ModelFacing").GetChild(0);
            Check(Read<bool>(unit, "HasAuthoredAttacks"), "Vampire must use the supplied attacks.");
            Check(Read<AnimationClipPlayable>(unit, "GuardMotion").GetAnimationClip().name == "AxeGuard" &&
                Read<Transform>(unit, "WeaponGrip").name.StartsWith("Axe", StringComparison.Ordinal),
                "The hero must equip the axe and its retargeted raised guard.");
            var drive = Read<AnimationClipPlayable>(unit, "FollowUpMotion").GetAnimationClip();
            var clips = Resources.LoadAll<AnimationClip>("Characters/DreyarHero/Dreyar").Append(drive);
            foreach (var name in new[] { "BasicAttack", "OffensiveSkill", "RightHandAxeDrive", "SpinSweep",
                "AxeGuard", "HeroWalk", "HeroRun", "DeathForward", "CastIdle", "CastBless" })
            {
                var clip = clips.Single(c => c.name == name);
                Check(clip.length > .15f && clip.isLooping == (name == "CastIdle" || name == "HeroWalk" || name == "HeroRun"),
                    "Wrong loop or empty Dreyar motion: " + name);
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                    Check(string.IsNullOrEmpty(binding.path) || model.Find(binding.path) != null,
                        "Unmapped Dreyar bone: " + binding.path);
            }
            try
            {
                var leftHand = model.GetComponentsInChildren<Transform>().Single(b => b.name == "mixamorig:LeftHand");
                var rightHand = Read<Transform>(unit, "StrikeHand");
                var modelFacing = Read<Transform>(unit, "ModelFacing");
                foreach (int frame in new[] { 21, 24, 27 })
                {
                    drive.SampleAnimation(model.gameObject, frame / drive.frameRate);
                    var lead = modelFacing.InverseTransformVector(rightHand.position - leftHand.position);
                    Check(lead.z > .3f, "The authored drive must lead with the axe hand before contact correction.");
                }
                Invoke(view, "UpdateCharacterAnimations");
                Read<System.Collections.Generic.HashSet<string>>(unit, "AlternateGestures").Clear();
                foreach (bool basic in new[] { true, false })
                {
                    var action = new BattleEvent { ActorId = actor, TargetId = "monster-validation-first",
                        SkillId = "3", BasicAttack = basic };
                    Invoke(view, "ConfigureSkillMotion", unit, action, Invoke(view, "CollectActionTargets", action));
                    Write(unit, "IsBasicAttack", basic);
                    Invoke(view, "PlayCharacterAttack", unit, .4f, time + 1f);
                    Check(Read<AnimationClipPlayable>(unit, "AttackClip").GetAnimationClip().name ==
                        (basic ? "BasicAttack" : "OffensiveSkill"), "Basic and offensive skills must select different supplied clips.");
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
                Read<System.Collections.Generic.HashSet<string>>(unit, "AlternateGestures").Clear();
                var catalog = JsonUtility.FromJson<BattleStatusPresentationCatalog.CatalogData>(
                    Resources.Load<TextAsset>(BattleStatusPresentationCatalog.ResourcePath).text);
                foreach (var entry in catalog.skills.Where(s =>
                    (s.effects & (int)BattleStatusPresentationCatalog.SkillEffects.Damage) != 0))
                for (int use = 0; use < 2; use++)
                {
                    string skill = entry.id.ToString();
                    bool sweep = entry.targetRule == (int)TargetRule.EnemyAll;
                    string expectedClip = sweep ? "SpinSweep" : use == 0 ? "OffensiveSkill" : "RightHandAxeDrive";
                    var action = new BattleEvent { ActorId = actor, TargetId = "monster-validation-first", SkillId = skill };
                    Invoke(view, "ConfigureSkillMotion", unit, action, Invoke(view, "CollectActionTargets", action));
                    Invoke(view, "PlayCharacterAttack", unit, .4f, time + 1f);
                    var clip = Read<AnimationClipPlayable>(unit, "AttackClip").GetAnimationClip();
                    Check(clip.name == expectedClip, "Wrong attack animation for skill " + skill);
                    float release = (sweep ? 42 : use == 0 ? 59 : 24) / 30f;
                    Check(!Read<bool>(unit, "SpellGesture"), "Damaging skills must use weapon contact: " + skill);
                    Check(Mathf.Abs(Read<float>(unit, "AttackClipReleaseNormalized") * clip.length - release) < .001f,
                        "Skill contact must coincide with its authored release frame.");
                    var hand = Read<Transform>(unit, "StrikeHand");
                    var axe = Read<Transform>(unit, "WeaponGrip");
                    var fingers = Read<(Transform Bone, Quaternion Rotation)[]>(unit, "AxeGripFingers");
                    foreach (float elapsed in new[] { .12f, .4f, .85f })
                    {
                        Write(view, "_presentationTime", time + elapsed);
                        Invoke(view, "UpdateCharacterAnimations");
                        Check(axe.parent == hand && Read<Renderer>(unit, "WeaponRenderer").enabled &&
                            Vector3.Distance(axe.localPosition, Read<Vector3>(unit, "WeaponHandPosition")) < .0001f &&
                            fingers.Length > 0 && fingers.All(f => Quaternion.Angle(f.Bone.localRotation, f.Rotation) < .12f),
                            "The casting hand must keep its closed axe grip throughout skill " + skill);
                    }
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
            var hips = Read<Transform>(victim, "Pelvis");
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
                const float fall = .56f;
                Write(view, "_presentationTime", start + fall * .6f);
                Check(death.MoveNext() && Math.Abs(playable.GetTime() - length * .6f) < .002f,
                    "Death must progress on the presentation clock.");
                Write(view, "_presentationTime", start + fall + .001f);
                Check(death.MoveNext() && Math.Abs(playable.GetTime() - length) < .002f && hips.localPosition.y < initialHeight - .4f,
                    "The complete death clip must reach its fallen final pose before fade.");
                var hold = death.Current as IEnumerator;
                Check(hold != null && hold.MoveNext(), "The fallen pose must briefly remain visible.");
                Check(hold.MoveNext(), "Repeated advancement in one frame must not shorten the fallen-pose hold.");
                Write(view, "_presentationTime", start + fall + .065f);
                Check(!hold.MoveNext() && death.MoveNext(), "Fade follows the full death and hold.");
                Write(view, "_presentationTime", start + fall + .165f);
                Check(death.MoveNext(), "Corpse should remain visible during fade.");
                var block = new MaterialPropertyBlock();
                foreach (var renderer in Read<Renderer[]>(victim, "ModelRenderers"))
                {
                    if (renderer == Read<Renderer>(victim, "WeaponRenderer"))
                    {
                        for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                        {
                            renderer.GetPropertyBlock(block, i);
                            float bladeAlpha = block.GetColor("_Color").a;
                            Check(bladeAlpha > .2f && bladeAlpha < .8f, "Each weapon material must fade with its wielder.");
                        }
                    }
                    else
                    {
                        renderer.GetPropertyBlock(block);
                        float alpha = block.GetColor("_Color").a;
                        Check(alpha > .2f && alpha < .8f, "All corpse meshes must fade together.");
                    }
                }
                Write(view, "_presentationTime", start + fall + .27f);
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
