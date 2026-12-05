using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private enum TransientPoolKind { Number, CriticalNumber, Impact, HeavyImpact, SweepImpact, Blood, HeavyBlood, BladeTrail }

        private sealed class PooledTransient
        {
            public GameObject Root;
            public TransientPoolKind Kind;
            public TextMeshPro Number;
            public UnitVisual NumberOwner;
            public int NumberRow;
            public SpriteRenderer Flash, Core;
            public TrailRenderer BladeTrail;
            public SpriteRenderer[] Pieces = System.Array.Empty<SpriteRenderer>();
            public Vector2[] Travel;
            public uint Lease;
            public bool InUse;
        }

        // Hard bounds include active effects. An exceptional burst can omit excess cosmetic
        // feedback, but cannot allocate without limit or evict a still-visible leased effect.
        private static readonly int[] TransientPoolCapacities = { 32, 16, 16, 12, 12, 16, 12, 12 };
        private readonly Dictionary<GameObject, PooledTransient> _pooledTransientEffects = new();
        private readonly Stack<PooledTransient>[] _transientPoolIdle = new Stack<PooledTransient>[System.Enum.GetValues(typeof(TransientPoolKind)).Length];
        [SerializeField, HideInInspector] private GameObject _transientPoolRoot;
        [SerializeField, HideInInspector] private Material[] _transientNumberMaterials = new Material[2];
        [System.NonSerialized] private bool _transientPoolReady, _transientPoolReleased;
        // Kept separately from active effects so isolated checks can count native creation.
        private int _transientPoolCreatedObjects, _transientPoolCreatedMaterials, _transientPoolMisses;

        private void WarmupTransientPool()
        {
            if (_transientPoolReleased || _worldRoot == null) return;
            if (_transientPoolReady && _transientPoolRoot != null &&
                _transientPoolIdle[0] != null && _pooledTransientEffects.Count > 0) return;
            // Hot reload retains native children and serialized material ownership, but not
            // the managed lease indexes. Retire that entire generation before rebuilding it.
            if (_transientPoolRoot != null) ReleaseTransientPool();
            _transientPoolReleased = false;
            if (_transientNumberMaterials == null || _transientNumberMaterials.Length != 2)
                _transientNumberMaterials = new Material[2];
            _transientPoolRoot = new GameObject("BattleFeedbackPool");
            _transientPoolRoot.transform.SetParent(_worldRoot.transform, false);
            _transientPoolCreatedObjects++;
            for (int kind = 0; kind < TransientPoolCapacities.Length; kind++)
            {
                var idle = _transientPoolIdle[kind] = new Stack<PooledTransient>(TransientPoolCapacities[kind]);
                for (int index = 0; index < TransientPoolCapacities[kind]; index++)
                {
                    var effect = CreatePooledTransient((TransientPoolKind)kind);
                    effect.Root.SetActive(false);
                    idle.Push(effect);
                }
            }
            _transientPoolReady = true;
        }

        private PooledTransient CreatePooledTransient(TransientPoolKind kind)
        {
            var root = new GameObject("PooledBattleFeedback");
            root.transform.SetParent(_transientPoolRoot.transform, false);
            var effect = new PooledTransient { Root = root, Kind = kind };
            if (kind == TransientPoolKind.Number || kind == TransientPoolKind.CriticalNumber)
            {
                bool critical = kind == TransientPoolKind.CriticalNumber;
                root.name = "DamageNumber";
                var label = effect.Number = root.AddComponent<TextMeshPro>();
                if (_uiFont != null) label.font = _uiFont;
                label.fontSharedMaterial = GetTransientNumberMaterial(label.fontSharedMaterial, critical);
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = critical ? 28f : 24f;
                label.fontStyle = FontStyles.Bold;
                label.color = critical ? Q.Gold : Q.Cinnabar;
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Overflow;
                label.sortingOrder = 120;
                // Reserve mesh capacity and warm every numeric glyph before the first hit.
                label.text = "暴击 -1,234,567,890,123,456,789万亿";
                label.ForceMeshUpdate();
                label.text = string.Empty;
            }
            else if (kind == TransientPoolKind.BladeTrail)
            {
                var trail = effect.BladeTrail = root.AddComponent<TrailRenderer>();
                trail.emitting = false;
                trail.sharedMaterial = GetOrCreateBeamMaterial();
                trail.sortingOrder = 90;
                trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
                trail.numCornerVertices = 4;
                trail.numCapVertices = 2;
            }
            else if (kind == TransientPoolKind.Blood || kind == TransientPoolKind.HeavyBlood)
            {
                root.name = "BloodSpray";
                int count = kind == TransientPoolKind.HeavyBlood ? 7 : 4;
                effect.Pieces = new SpriteRenderer[count];
                effect.Travel = new Vector2[count];
                for (int index = 0; index < count; index++)
                {
                    var drop = new GameObject("BloodDrop").AddComponent<SpriteRenderer>();
                    drop.transform.SetParent(root.transform, false);
                    drop.sprite = _bloodDrop;
                    drop.sortingOrder = 123;
                    effect.Pieces[index] = drop;
                }
            }
            else
            {
                bool sweep = kind == TransientPoolKind.SweepImpact;
                bool heavy = kind == TransientPoolKind.HeavyImpact;
                root.name = "DirectHitImpact";
                effect.Flash = CreateControlFx(root.transform, sweep ? "SweepContact" : heavy ? "FocusContact" : "ImpactFlash",
                    false, 1f, 121);
                if (sweep) effect.Flash.transform.localRotation = Quaternion.Euler(0f, 0f, 68f);
                if (heavy)
                {
                    effect.Core = CreateControlFx(root.transform, "ImpactCore", false, 1f, 122);
                    effect.Pieces = new SpriteRenderer[4];
                    for (int index = 0; index < effect.Pieces.Length; index++)
                    {
                        var shard = CreateControlFx(root.transform, "Spark", false, 1f, 120);
                        float angle = Mathf.Lerp(-26f, 28f, index / (effect.Pieces.Length - 1f));
                        shard.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                        effect.Pieces[index] = shard;
                    }
                }
            }
            _pooledTransientEffects.Add(root, effect);
            _transientPoolCreatedObjects += root.GetComponentsInChildren<Transform>(true).Length;
            return effect;
        }

        private Material GetTransientNumberMaterial(Material source, bool critical)
        {
            int index = critical ? 1 : 0;
            if (_transientNumberMaterials[index] != null) return _transientNumberMaterials[index];
            if (source == null) return null;
            var material = new Material(source)
            {
                name = critical ? "BattleCriticalNumber" : "BattleDamageNumber",
                hideFlags = HideFlags.DontSave
            };
            material.EnableKeyword("OUTLINE_ON");
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, .22f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(43, 38, 35, 255));
            _transientNumberMaterials[index] = material;
            _transientPoolCreatedMaterials++;
            return material;
        }

        private PooledTransient RentTransientEffect(TransientPoolKind kind, string name)
        {
            WarmupTransientPool();
            if (!_transientPoolReady || _transientPoolReleased) return null;
            var idle = _transientPoolIdle[(int)kind];
            if (idle.Count == 0)
            {
                _transientPoolMisses++;
                return null;
            }
            var effect = idle.Pop();
            effect.InUse = true;
            effect.Lease++;
            effect.Root.name = name;
            var root = effect.Root.transform;
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;
            _transientEffects.Add(effect.Root);
            effect.Root.SetActive(true);
            return effect;
        }

        private bool HasTransientLease(PooledTransient effect, uint lease) =>
            !_transientPoolReleased && effect != null && effect.InUse && effect.Lease == lease && effect.Root != null;

        private void ReturnTransientEffect(PooledTransient effect, uint lease)
        {
            if (!HasTransientLease(effect, lease)) return;
            if (effect.NumberOwner != null)
            {
                effect.NumberOwner.NumberRows[effect.NumberRow] = null;
                effect.NumberOwner = null;
            }
            effect.InUse = false;
            effect.Lease++;
            _transientEffects.Remove(effect.Root);
            effect.Root.SetActive(false);
            if (effect.BladeTrail != null)
            {
                effect.BladeTrail.emitting = false;
                effect.BladeTrail.Clear();
                effect.Root.transform.SetParent(_transientPoolRoot.transform, false);
            }
            _transientPoolIdle[(int)effect.Kind].Push(effect);
        }

        private void ReleaseTransientPool()
        {
            _transientPoolReleased = true;
            foreach (var effect in _pooledTransientEffects.Values)
            {
                effect.InUse = false;
                effect.Lease++;
                _transientEffects.Remove(effect.Root);
                if (effect.Root == null) continue;
                effect.Root.SetActive(false);
                if (_transientPoolRoot == null || effect.Root.transform.parent != _transientPoolRoot.transform)
                    Destroy(effect.Root);
            }
            _pooledTransientEffects.Clear();
            foreach (var idle in _transientPoolIdle) idle?.Clear();
            if (_transientPoolRoot != null)
            {
                _transientPoolRoot.SetActive(false);
                Destroy(_transientPoolRoot);
                _transientPoolRoot = null;
            }
            if (_transientNumberMaterials != null)
            {
                foreach (var material in _transientNumberMaterials)
                    if (material != null) Destroy(material);
                System.Array.Clear(_transientNumberMaterials, 0, _transientNumberMaterials.Length);
            }
            _transientPoolReady = false;
        }
    }
}
