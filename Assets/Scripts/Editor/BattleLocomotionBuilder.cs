using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace XiuXian.EditorTools
{
    public static class BattleLocomotionBuilder
    {
        [Serializable] private class Take { public string[] bones; public Frame[] frames; }
        [Serializable] private class Frame { public float time; public Vector3 hips; public Quaternion[] rotations; }

        [MenuItem("Tools/Battle/Bake Locomotion")]
        public static void Bake()
        {
            const string hero = "Characters/Vampire A Lusth@Double Dagger Stab";
            BakeClip(hero, "walk", "HeroWalk");
            BakeClip(hero, "run", "HeroRun");
            BakeClip("Characters/Maw J Laygo@Standing Melee Attack Downward", "run", "MonsterRun");
            AssetDatabase.SaveAssets();
        }

        private static void BakeClip(string model, string motion, string name)
        {
            var json = Path.Combine(Path.GetTempPath(), "g1-locomotion-" + motion + ".json");
            BakeRetargeted(model, File.ReadAllText(json), "Assets/Resources/BattleAnimations/" + name + ".anim", true);
        }

        internal static void BakeRetargeted(string model, string json, string output, bool loop, bool mirror = false)
        {
            var take = JsonUtility.FromJson<Take>(json);
            if (mirror)
            {
                // These are rotation deltas in model space. Reflect them before mapping
                // onto the opposite limb's own bind axes, including the fingers and feet.
                for (int i = 0; i < take.bones.Length; i++)
                {
                    string name = take.bones[i];
                    take.bones[i] = name.Contains("Left") ? name.Replace("Left", "Right") : name.Replace("Right", "Left");
                }
                foreach (var frame in take.frames)
                {
                    frame.hips.x = -frame.hips.x;
                    for (int i = 0; i < frame.rotations.Length; i++)
                    {
                        var q = frame.rotations[i];
                        frame.rotations[i] = new Quaternion(q.x, -q.y, -q.z, q.w);
                    }
                }
            }
            var indices = take.bones.Select((bone, i) => (bone, i)).ToDictionary(p => p.bone, p => p.i);
            var root = Resources.Load<GameObject>(model).transform;
            var bind = new Dictionary<Transform, Matrix4x4>();
            foreach (var mesh in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var poses = mesh.sharedMesh.bindposes;
                var bones = mesh.bones;
                for (int j = 0; j < bones.Length; j++)
                    bind[bones[j]] = root.worldToLocalMatrix * mesh.transform.localToWorldMatrix * poses[j].inverse;
            }
            var clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(output), frameRate = 30 };
            foreach (var pair in bind)
            {
                var bone = pair.Key;
                if (!indices.TryGetValue(bone.name, out int joint)) continue;
                bool isHip = bone.name == "mixamorig:Hips";
                var parent = bone.parent;
                var parentBind = bind.TryGetValue(parent, out var matrix) ? matrix :
                    root.worldToLocalMatrix * parent.localToWorldMatrix;
                bool hasParent = indices.TryGetValue(parent.name, out int parentJoint);
                var path = AnimationUtility.CalculateTransformPath(bone, root);
                var curves = Enumerable.Range(0, isHip ? 7 : 4).Select(_ => new AnimationCurve()).ToArray();
                Quaternion previous = Quaternion.identity;
                foreach (var frame in take.frames)
                {
                    var parentRotation = (hasParent ? frame.rotations[parentJoint] : Quaternion.identity) * parentBind.rotation;
                    Quaternion q = (Quaternion.Inverse(parentRotation) * frame.rotations[joint] * pair.Value.rotation).normalized;
                    if (Quaternion.Dot(previous, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    previous = q;
                    for (int c = 0; c < 4; c++) curves[c].AddKey(frame.time, q[c]);
                    if (!isHip) continue;
                    Vector3 origin = pair.Value.GetColumn(3);
                    Vector3 hip = parentBind.inverse.MultiplyPoint3x4(origin + frame.hips * origin.y);
                    for (int c = 0; c < 3; c++) curves[4+c].AddKey(frame.time, hip[c]);
                }
                for (int c = 0; c < curves.Length; c++)
                    clip.SetCurve(path, typeof(Transform), c < 4 ? "localRotation." + "xyzw"[c] :
                        "localPosition." + "xyz"[c-4], curves[c]);
            }
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            var old = AssetDatabase.LoadAssetAtPath<AnimationClip>(output);
            if (old == null) AssetDatabase.CreateAsset(clip, output);
            else { EditorUtility.CopySerialized(clip, old); EditorUtility.SetDirty(old); UnityEngine.Object.DestroyImmediate(clip); }
        }
    }
}
