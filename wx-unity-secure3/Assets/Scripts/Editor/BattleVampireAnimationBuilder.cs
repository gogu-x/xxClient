#if UNITY_EDITOR
using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEngine;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    public static class BattleVampireAnimationBuilder
    {
        public const string SourceFolder = "Assets/Art/Animations/Vampire/Source";
        public const string OutputFolder = "Assets/Resources/BattleAnimations/Vampire";
        public const string SpellSourceFolder = "Assets/Art/Animations/Vampire/SpellSource";
        [MenuItem("Tools/Battle/Bake Dreyar Right Hand Axe Drive")]
        public static void BakeRightHandAxeDrive()
        {
            using var file = File.OpenRead("ArtSource/AxeMotions/ChargedThrust.json.gz");
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);
            BattleLocomotionBuilder.BakeRetargeted("Characters/DreyarHero/Dreyar", reader.ReadToEnd(),
                "Assets/Resources/BattleAnimations/RightHandAxeDrive.anim", false, mirror: true);
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Battle/Bake Hero Axe Motions")]
        public static void BakeAxeMotions()
        {
            foreach (var name in new[] { "BasicAttack", "ChargedThrust", "OffensiveSkill", "AxeGuard" })
            {
                using var file = File.OpenRead("ArtSource/AxeMotions/" + name + ".json.gz");
                using var gzip = new GZipStream(file, CompressionMode.Decompress);
                using var reader = new StreamReader(gzip);
                BattleLocomotionBuilder.BakeRetargeted("Characters/Vampire A Lusth@Double Dagger Stab",
                    reader.ReadToEnd(), OutputFolder + "/" + name + ".anim", false);
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Battle/Rebuild Vampire Animations")]
        public static void Rebuild()
        {
            EnsureFolder("Assets/Resources/BattleAnimations");
            EnsureFolder(OutputFolder);
            BakeAxeMotions();
            Extract(SourceFolder + "/Vampire A Lusth@Standing Death Forward 01.fbx", "DeathForward", false, false);
            foreach (var motion in VampireSpellMotions.All)
                Extract(SpellSourceFolder + "/" + motion.Source + ".fbx", motion.Name,
                    motion.Name == "CastIdle", true);
            AssetDatabase.SaveAssets();
        }

        private static void Extract(string path, string name, bool loop, bool inPlace)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Missing motion source: " + path);
            if (importer.animationType != ModelImporterAnimationType.Generic ||
                importer.avatarSetup != ModelImporterAvatarSetup.NoAvatar)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                importer.SaveAndReimport();
            }
            var source = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
            if (source == null || source.humanMotion || source.legacy)
                throw new InvalidOperationException("Expected a Generic Vampire animation: " + path);
            // 独立曲线资源不引用 FBX 模型、材质或内嵌贴图，手机端只加载动作。
            var clip = UnityEngine.Object.Instantiate(source);
            clip.name = name;
            clip.hideFlags = HideFlags.None;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.loopBlend = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
            if (inPlace)
            {
                // 固定水平根位移，保留全身挥击和重心升降，避免越出阵型。
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                    if (binding.path == "mixamorig:Hips" &&
                        (binding.propertyName == "m_LocalPosition.x" || binding.propertyName == "m_LocalPosition.z"))
                    {
                        float origin = AnimationUtility.GetEditorCurve(clip, binding).Evaluate(0f);
                        AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, source.length, origin));
                    }
            }
            string output = OutputFolder + "/" + name + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(output);
            if (existing == null) AssetDatabase.CreateAsset(clip, output);
            else { EditorUtility.CopySerialized(clip, existing); EditorUtility.SetDirty(existing); UnityEngine.Object.DestroyImmediate(clip); }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }
    }
}
#endif
