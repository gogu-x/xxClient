#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        private static void VerifyDamageNumberRows(BattleView view, string id)
        {
            var unit = Unit(view, id);
            var rows = Read<Array>(unit, "NumberRows");
            var hits = new List<IEnumerator>();
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    var hit = (IEnumerator)Invoke(view, "AnimateFloatingNumber", unit, 12000L, i == 2, i == 1, false);
                    hits.Add(hit);
                    Check(hit.MoveNext(), "Consecutive hits must be visible.");
                }
                Check(!hits[0].MoveNext(), "A superseded hit must release its row.");
                var lower = Read<TextMeshPro>(rows.GetValue(0), "Number");
                var upper = Read<TextMeshPro>(rows.GetValue(1), "Number");
                var cam = Read<Camera>(view, "_battleCamera");
                var a = cam.WorldToScreenPoint(lower.transform.position);
                var b = cam.WorldToScreenPoint(upper.transform.position);
                lower.ForceMeshUpdate();
                Check(lower.text == "+1.2万" && upper.text.Contains("暴击") &&
                    Mathf.Abs(a.x - b.x) < 1f && b.y - a.y > lower.textBounds.size.y * lower.transform.lossyScale.y *
                    cam.pixelHeight / (2f * cam.orthographicSize),
                    $"A target's healing and critical damage must occupy separate, aligned rows: {lower.text} at {a}, {upper.text} at {b}, glyph height {lower.textBounds.size.y * lower.transform.lossyScale.y * cam.pixelHeight / (2f * cam.orthographicSize)}.");
            }
            finally { foreach (var hit in hits) (hit as IDisposable)?.Dispose(); }
        }

        private static void VerifyTransientPoolLifecycle(BattleView view, object unit, HashSet<Material> ownedMaterials)
        {
            var effects = Read<HashSet<GameObject>>(view, "_transientEffects");
            var target = Read<Transform>(unit, "Sphere");
            var kindType = typeof(BattleView).GetNestedType("SkillKind", BindingFlags.NonPublic);
            object strike = Enum.Parse(kindType, "Strike"), area = Enum.Parse(kindType, "Area");
            Write(view, "_presentationTime", 1000f);

            IEnumerator Feedback(int kind, int revision)
            {
                Write(unit, "HeavyRecoil", kind == 3 || kind == 4 || kind == 6);
                if (kind < 2)
                    return (IEnumerator)Invoke(view, "AnimateFloatingNumber", unit, 111L + revision, false, kind == 1, false);
                var contact = target.position + Vector3.right * revision;
                if (kind < 5)
                    return (IEnumerator)Invoke(view, "AnimateDamageImpact", unit, contact, kind == 3, kind == 4 ? area : strike);
                return (IEnumerator)Invoke(view, "AnimateBloodSpray", unit, contact, (ulong)revision);
            }

            GameObject OnlyActive()
            {
                Check(effects.Count == 1, "The isolated lease check must have exactly one active effect.");
                foreach (var effect in effects) return effect;
                throw new InvalidOperationException("Missing active feedback.");
            }

            // Both the next MoveNext and a direct Dispose must be harmless after a clear/re-rent.
            for (int kind = 0; kind < 7; kind++)
            for (int disposeOnly = 0; disposeOnly < 2; disposeOnly++)
            {
                var first = Feedback(kind, 1);
                IEnumerator second = null;
                try
                {
                    Check(first.MoveNext(), "The initial pooled effect must start.");
                    var root = OnlyActive();
                    Invoke(view, "ClearTransientEffects");
                    Check(effects.Count == 0 && !root.activeSelf, "Clear must return and disable the active lease.");
                    second = Feedback(kind, 2);
                    Check(second.MoveNext() && OnlyActive() == root, "The next matching effect must reuse the returned root.");
                    var position = root.transform.position;
                    var scale = root.transform.localScale;
                    string text = root.GetComponent<TextMeshPro>()?.text;
                    if (disposeOnly == 0) Check(!first.MoveNext(), "A stale iterator must stop before writing a reused effect.");
                    (first as IDisposable)?.Dispose();
                    Check(effects.Contains(root) && root.activeSelf && root.transform.position == position &&
                        root.transform.localScale == scale && root.GetComponent<TextMeshPro>()?.text == text,
                        "An expired iterator must neither change nor return the new lease.");
                }
                finally
                {
                    (first as IDisposable)?.Dispose();
                    (second as IDisposable)?.Dispose();
                }
                Check(effects.Count == 0, "Disposing the current iterator must return its effect exactly once.");
            }

            // A faded damage number must become a fully opaque healing/periodic number on reuse.
            var fading = (IEnumerator)Invoke(view, "AnimateFloatingNumber", unit, long.MaxValue, false, false, false);
            Check(fading.MoveNext(), "A maximum-sized damage number must start.");
            var numberRoot = OnlyActive();
            var number = numberRoot.GetComponent<TextMeshPro>();
            var materialBefore = number.fontSharedMaterial;
            var verticesBefore = number.textInfo.meshInfo[0].vertices;
            number.ForceMeshUpdate();
            Check(ReferenceEquals(verticesBefore, number.textInfo.meshInfo[0].vertices),
                "The warmed mesh must already fit the largest formatted damage number.");
            Write(view, "_presentationTime", 1000.42f);
            Check(fading.MoveNext() && number.color.a < 1f, "The fixture must reach a faded number before reuse.");
            (fading as IDisposable)?.Dispose();
            var healing = (IEnumerator)Invoke(view, "AnimateFloatingNumber", unit, 1L, true, false, true);
            try
            {
                Check(healing.MoveNext() && OnlyActive() == numberRoot && numberRoot.name == "HealingNumber" &&
                    number.text.StartsWith("+") && Mathf.Approximately(number.fontSize, 20f) &&
                    Mathf.Approximately(number.color.a, 1f) && number.fontSharedMaterial == materialBefore,
                    "Reused periodic healing text must reset its name, text, size and opacity without a new material.");
            }
            finally { (healing as IDisposable)?.Dispose(); }

            var active = new[] { Feedback(0, 1), Feedback(2, 1), Feedback(5, 1) };
            try
            {
                foreach (var effect in active) Check(effect.MoveNext(), "Feedback must start before minimizing.");
                Write(view, "_hasBattleSession", true);
                Invoke(view, "SetScreenVisible", false);
                foreach (var effect in active) Check(!effect.MoveNext(), "Minimized feedback must finish and return to its pool.");
                Check(effects.Count == 0, "Minimizing must leave no leased one-shot effects.");
                var hidden = Feedback(0, 2);
                Check(!hidden.MoveNext(), "Hidden feedback must not rent a pooled object.");
                (hidden as IDisposable)?.Dispose();
            }
            finally
            {
                foreach (var effect in active) (effect as IDisposable)?.Dispose();
                Invoke(view, "SetScreenVisible", true);
                Write(view, "_hasBattleSession", false);
            }

            // Recreate Unity's hot-reload split: native ownership survives, managed indexes do not.
            var oldHolder = Read<GameObject>(view, "_transientPoolRoot");
            Read<IDictionary>(view, "_pooledTransientEffects").Clear();
            var stacks = Read<Array>(view, "_transientPoolIdle");
            for (int index = 0; index < stacks.Length; index++) stacks.SetValue(null, index);
            Write(view, "_transientPoolReady", true);
            Invoke(view, "WarmupTransientPool");
            Check(Read<GameObject>(view, "_transientPoolRoot") != oldHolder && !oldHolder.activeSelf,
                "Hot reload must retire the old native generation before rebuilding its missing indexes.");
            foreach (var material in Read<Material[]>(view, "_transientNumberMaterials"))
                if (material != null) ownedMaterials.Add(material);

            int createdObjects = Read<int>(view, "_transientPoolCreatedObjects");
            int createdMaterials = Read<int>(view, "_transientPoolCreatedMaterials");
            var poolKind = typeof(BattleView).GetNestedType("TransientPoolKind", BindingFlags.NonPublic);
            var capacities = (int[])typeof(BattleView).GetField("TransientPoolCapacities", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var leased = new List<object>(32);
            foreach (var kind in Enum.GetValues(poolKind))
            {
                int index = (int)Convert.ChangeType(kind, typeof(int));
                leased.Clear();
                for (int count = 0; count < capacities[index]; count++)
                {
                    var effect = Invoke(view, "RentTransientEffect", kind, "CapacityCheck");
                    Check(effect != null, "Every reserved pool slot must be rentable.");
                    leased.Add(effect);
                }
                Check(Invoke(view, "RentTransientEffect", kind, "OverflowCheck") == null &&
                    effects.Count == capacities[index] && Read<int>(view, "_transientPoolCreatedObjects") == createdObjects,
                    "An exhausted pool must stay bounded and preserve its active leases.");
                var first = leased[0];
                uint firstLease = Read<uint>(first, "Lease");
                Invoke(view, "ReturnTransientEffect", first, firstLease);
                Invoke(view, "ReturnTransientEffect", first, firstLease);
                Check(((ICollection)stacks.GetValue(index)).Count == 1,
                    "Returning the same lease twice must not duplicate an available slot.");
                Invoke(view, "ClearTransientEffects");
                Check(effects.Count == 0 && ((ICollection)stacks.GetValue(index)).Count == capacities[index],
                    "Clear must recover every active slot after an overflow.");
            }
            Check(Read<int>(view, "_transientPoolCreatedObjects") == createdObjects &&
                Read<int>(view, "_transientPoolCreatedMaterials") == createdMaterials,
                "Repeated rental and exhaustion must not create GameObjects or materials.");

            var interrupted = Feedback(0, 4);
            Check(interrupted.MoveNext(), "Feedback must start before disabling the view.");
            Invoke(view, "OnDisable");
            Check(effects.Count == 0 && !interrupted.MoveNext(), "OnDisable must explicitly return effects even without iterator disposal.");
            (interrupted as IDisposable)?.Dispose();
            Read<GameObject>(view, "_worldRoot").SetActive(true);

            var last = Feedback(0, 5);
            Check(last.MoveNext(), "A cleared pool must remain usable until destruction.");
            var holder = Read<GameObject>(view, "_transientPoolRoot");
            Invoke(view, "ReleaseTransientPool");
            Check(effects.Count == 0 && Read<IDictionary>(view, "_pooledTransientEffects").Count == 0 &&
                !holder.activeSelf && Read<GameObject>(view, "_transientPoolRoot") == null && !last.MoveNext(),
                "Release must retire active and idle effects and invalidate every outstanding lease.");
            (last as IDisposable)?.Dispose();
            foreach (ICollection idle in stacks) Check(idle.Count == 0, "Release must clear the idle stacks.");
            foreach (var material in Read<Material[]>(view, "_transientNumberMaterials"))
                Check(material == null, "Release must clear ownership of each explicitly destroyed number material.");
        }
    }
}
#endif
