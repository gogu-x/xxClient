using XiuXian.Config;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        // All three frames share their authored canvas and pivot, including the intentional empty space.
        private readonly struct EffectFrames
        {
            private static readonly Dictionary<string, EffectFrames> Cached = new();
            public readonly Sprite Start, Burst, Tail;
            internal static EffectFrames For(string key)
            {
                if (!Cached.TryGetValue(key, out var frames)) Cached[key] = frames = new EffectFrames(key);
                return frames;
            }
            private EffectFrames(string key)
            {
                if (key == "Shield")
                {
                    Start = Burst = Tail = HudArt("CloudGate/Health/Shield");
                    return;
                }
                string prefix = "CloudGate/Effects/" + key;
                Start = HudArt(prefix + "Start");
                Burst = HudArt(prefix + "Burst");
                Tail = HudArt(prefix + "Tail");
            }
        }

        private IEnumerator AnimateChargedEffect(UnitVisual visual, XiuXian.Config.Rows.BattleProcDisplayCfgRow proc) =>
            AnimatePaintedImpact(visual, proc.Art,
                proc.Name, proc.Duration, true);

        private IEnumerator AnimateSwingCharge(UnitVisual unit, float impact)
        {
            if (!CanShowTransientFeedback || impact <= PresentationTime || unit.StrikeHand == null) yield break;
            var frames = EffectFrames.For(unit.SweepAttack ? "Gale" : "Slash");
            var root = new GameObject("SwingCharge");
            root.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(root);
            try
            {
                var ink = root.AddComponent<SpriteRenderer>();
                ink.sprite = frames.Start;
                ink.sortingOrder = 119;
                float begin = PresentationTime;
                while (PresentationTime < impact && CanShowTransientFeedback && unit.AttackPlaying &&
                       !unit.DeathStarted && !IsActionAborted(unit.SwingAction, unit.UnitId))
                {
                    float charge = Mathf.InverseLerp(begin, impact, PresentationTime);
                    var cam = _battleCamera.transform;
                    float height = unit.BaseScale.y * CharacterNormalizedHeight;
                    root.transform.SetPositionAndRotation(unit.StrikeHand.position - cam.forward * (.15f * height), cam.rotation);
                    root.transform.localScale = Vector3.one * (height * Mathf.Lerp(.14f, .39f, charge) / frames.Start.bounds.size.x);
                    ink.color = new Color(1f, 1f, 1f, charge);
                    yield return null;
                }
            }
            finally { DestroyTransientEffect(root); }
        }

        private IEnumerator AnimatePaintedImpact(UnitVisual unit, string key, string name, float duration, bool jade = false)
        {
            if (!CanShowTransientFeedback || unit?.Sphere == null || unit.DeathStarted) yield break;
            var frames = EffectFrames.For(key);
            if (frames.Burst == null) yield break;

            var root = new GameObject(name);
            root.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(root);
            try
            {
                var front = root.AddComponent<SpriteRenderer>();
                front.sortingOrder = 125;
                var blend = new GameObject("Transition").AddComponent<SpriteRenderer>();
                blend.transform.SetParent(root.transform, false);
                blend.sortingOrder = 126;
                if (jade)
                {
                    var badge = new GameObject("TriggeredSoulJade").AddComponent<SpriteRenderer>();
                    badge.transform.SetParent(root.transform, false);
                    badge.sprite = HudArt("CloudGate/Keys/" + key);
                    badge.sortingOrder = 127;
                    badge.transform.localScale = Vector3.one * .39f;
                    badge.transform.localPosition = new Vector3(1.55f, 1.55f, 0);
                }
                float height = unit.BaseScale.y * CharacterNormalizedHeight;
                float started = PresentationTime;
                while (CanShowTransientFeedback && unit.Sphere != null && !unit.DeathStarted)
                {
                    float t = (PresentationTime - started) / duration;
                    if (t >= 1f) break;
                    var cam = _battleCamera.transform;
                    Vector3 center = unit.Chest != null ? unit.Chest.position : GetBeamTarget(unit);
                    root.transform.SetPositionAndRotation(center - cam.forward * (height * .38f), cam.rotation);
                    root.transform.localScale = Vector3.one * (height * (jade ? .91f : .67f) / frames.Burst.bounds.size.x);
                    float segment = t < .32f ? t / .32f : (t - .32f) / .68f;
                    float cross = Mathf.SmoothStep(0f, 1f, segment);
                    float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.77f, 1f, t));
                    front.sprite = t < .32f ? frames.Start : frames.Burst;
                    blend.sprite = t < .32f ? frames.Burst : frames.Tail;
                    front.color = new Color(1, 1, 1, (1f - cross) * alpha);
                    blend.color = new Color(1, 1, 1, cross * alpha);
                    yield return null;
                }
            }
            finally { DestroyTransientEffect(root); }
        }
    }
}
