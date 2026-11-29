#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using XiuXian.Core;
using XiuXian.Network;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        /// <summary>
        /// Fixed synchronous before/after sample. Includes iterator/reflection/inspection overhead;
        /// this is a repeatable hit-creation comparison, not a replacement for frame profiling.
        /// </summary>
        public static string RunHitPerformanceSample() => RunHitPerformanceSampleCore(false);

        public static string RunHitPoolRegression() => RunHitPerformanceSampleCore(true);

        private static string RunHitPerformanceSampleCore(bool verifyPool)
        {
            Check(Application.isPlaying, "Enter Play Mode before sampling hit feedback.");
            var previous = (BattleView)InstanceField.GetValue(null);
            RequireIdle(previous);
            var network = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Check(network != null, "Run in the initialized Bootstrap scene.");
            var saved = new SavedView(previous, network);
            GameObject root = null, world = null;
            BattleView view = null;
            var ownedMaterials = new HashSet<Material>();
            try
            {
                saved.Suspend();
                root = new GameObject("HitPerformanceSample", typeof(RectTransform), typeof(Canvas));
                root.hideFlags = HideFlags.HideAndDontSave;
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                root.GetComponent<Canvas>().enabled = false;
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(Screen.width, Screen.height);
                var page = new GameObject("IsolatedHitSample", typeof(RectTransform));
                page.transform.SetParent(root.transform, false);
                view = page.AddComponent<BattleView>();
                Invoke(view, "UnregisterNetworkHandlers");
                world = Read<GameObject>(view, "_worldRoot");
                world.hideFlags = HideFlags.HideAndDontSave;
                foreach (var camera in world.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                foreach (var light in world.GetComponentsInChildren<Light>(true)) light.enabled = false;
                world.transform.position = new Vector3(50000f, 50000f, 0f);

                var unit = Activator.CreateInstance(typeof(BattleView).GetNestedType("UnitVisual", BindingFlags.NonPublic), true);
                var target = new GameObject("HitSampleTarget").transform;
                target.SetParent(world.transform, false);
                Write(unit, "Sphere", target);
                Write(unit, "UnitId", "hit-performance-sample");
                Write(unit, "BaseScale", Vector3.one);
                Write(unit, "RecoilDirection", Vector2.up);
                var kind = typeof(BattleView).GetNestedType("SkillKind", BindingFlags.NonPublic);
                object strike = Enum.Parse(kind, "Strike"), area = Enum.Parse(kind, "Area");
                var effects = Read<HashSet<GameObject>>(view, "_transientEffects");
                var existingObjects = new HashSet<EntityId>();
                var existingMaterials = new HashSet<EntityId>();
                foreach (var item in world.GetComponentsInChildren<Transform>(true)) existingObjects.Add(item.gameObject.GetEntityId());
                foreach (var label in world.GetComponentsInChildren<TextMeshPro>(true))
                    if (label.fontSharedMaterial != null)
                    {
                        existingMaterials.Add(label.fontSharedMaterial.GetEntityId());
                        if (!UnityEditor.EditorUtility.IsPersistent(label.fontSharedMaterial))
                            ownedMaterials.Add(label.fontSharedMaterial);
                    }
                var createdObjects = new HashSet<EntityId>(2048);
                var createdMaterials = new HashSet<EntityId>(256);
                var hitRoots = new List<GameObject>(3);
                var hitMaterials = new List<Material>(3);
                const int hits = 120;
                long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
                var timer = System.Diagnostics.Stopwatch.StartNew();
                for (int index = 0; index < hits; index++)
                {
                    int mode = index % 3;
                    Write(unit, "HeavyRecoil", mode != 0);
                    float time = index * 2f;
                    Write(view, "_presentationTime", time);
                    var number = (IEnumerator)Invoke(view, "AnimateFloatingNumber", unit, 12345L, false, mode == 1, false);
                    var impact = (IEnumerator)Invoke(view, "AnimateDamageImpact", unit, target.position, mode == 1, mode == 2 ? area : strike);
                    var blood = (IEnumerator)Invoke(view, "AnimateBloodSpray", unit, target.position, (ulong)index);
                    try
                    {
                        Check(number.MoveNext() && impact.MoveNext() && blood.MoveNext(), "All three hit effects must start.");
                        hitRoots.Clear();
                        hitMaterials.Clear();
                        foreach (var effect in effects)
                        {
                            hitRoots.Add(effect);
                            foreach (var child in effect.GetComponentsInChildren<Transform>(true))
                            {
                                var id = child.gameObject.GetEntityId();
                                if (!existingObjects.Contains(id)) createdObjects.Add(id);
                            }
                            foreach (var label in effect.GetComponentsInChildren<TextMeshPro>(true))
                            {
                                label.ForceMeshUpdate();
                                var material = label.fontSharedMaterial;
                                if (material == null || UnityEditor.EditorUtility.IsPersistent(material)) continue;
                                ownedMaterials.Add(material);
                                var id = material.GetEntityId();
                                if (!existingMaterials.Contains(id)) createdMaterials.Add(id);
                            }
                        }
                        Write(view, "_presentationTime", time + 1f);
                        Check(!number.MoveNext() && !impact.MoveNext() && !blood.MoveNext(), "All hit effects must finish by one second.");
                        Check(effects.Count == 0, "Completed hits must leave no active effects.");
                    }
                    finally
                    {
                        (number as IDisposable)?.Dispose();
                        (impact as IDisposable)?.Dispose();
                        (blood as IDisposable)?.Dispose();
                        // Old effects schedule Destroy; pool returns instead disable their roots.
                        // Flush only the former so pending destruction cannot skew the next hit.
                        hitMaterials.Clear();
                        foreach (var effect in hitRoots)
                        {
                            if (effect == null || !effect.activeSelf) continue;
                            foreach (var label in effect.GetComponentsInChildren<TextMeshPro>(true))
                            {
                                var material = label.fontSharedMaterial;
                                if (material != null && !UnityEditor.EditorUtility.IsPersistent(material) &&
                                    !existingMaterials.Contains(material.GetEntityId())) hitMaterials.Add(material);
                            }
                            UnityEngine.Object.DestroyImmediate(effect);
                        }
                        foreach (var material in hitMaterials)
                            if (material != null && !UnityEditor.EditorUtility.IsPersistent(material))
                            {
                                ownedMaterials.Remove(material);
                                UnityEngine.Object.DestroyImmediate(material);
                            }
                    }
                }
                timer.Stop();
                long bytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
                if (verifyPool)
                {
                    Check(createdObjects.Count == 0 && createdMaterials.Count == 0,
                        "Warmed hit feedback must reuse its GameObjects and TMP materials.");
                    VerifyTransientPoolLifecycle(view, unit, ownedMaterials);
                }
                return (verifyPool ? "PASS: reuse, lease safety, capacity, minimize, disable, reload and release. " : string.Empty) +
                    $"HIT SAMPLE: {hits} hits (40 normal, 40 heavy, 40 sweep); " +
                    $"new GameObjects={createdObjects.Count}, new TMP materials={createdMaterials.Count}, " +
                    $"managed bytes={(bytes > 0 ? bytes.ToString() : "unavailable")}, synchronous CPU={timer.Elapsed.TotalMilliseconds:F2} ms. " +
                    "Includes harness/mesh preparation; no gameplay requests or player data changes.";
            }
            finally
            {
                try
                {
                    if (view != null)
                    {
                        view.gameObject.SetActive(false);
                        Invoke(view, "UnregisterNetworkHandlers");
                        Invoke(view, "ClearUnitVisuals");
                    }
                    if (root != null) UnityEngine.Object.DestroyImmediate(root);
                    if (world != null) UnityEngine.Object.DestroyImmediate(world);
                    foreach (var material in ownedMaterials)
                        if (material != null && !UnityEditor.EditorUtility.IsPersistent(material))
                            UnityEngine.Object.DestroyImmediate(material);
                }
                finally { saved.Restore(); }
            }
        }
    }
}
#endif
