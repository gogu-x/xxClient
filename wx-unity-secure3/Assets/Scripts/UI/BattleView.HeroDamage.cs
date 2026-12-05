using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private sealed class ScreenSpatter
        {
            public Image Image;
            public float Started, Duration, Peak, Size;
        }

        private string _localDamageUnitId;
        private RectTransform _heroDamageOverlay;
        private readonly ScreenSpatter[] _screenSpatter = new ScreenSpatter[4];
        private float _nextPeriodicSpatter;

        private void RestoreHeroDamageOverlay()
        {
            // 编辑器热重载会留下 Canvas 节点，普通 C# 实例中的时间和强度已经失效。
            if (_screenSpatter[0]?.Image != null) return;
            _heroDamageOverlay = transform.Find("HeroDamageOverlay") as RectTransform;
            if (_heroDamageOverlay == null) return;
            for (int i = 0; i < _screenSpatter.Length; i++)
                _screenSpatter[i] = new ScreenSpatter { Image = _heroDamageOverlay.GetChild(i).GetComponent<Image>() };
            ClearHeroDamageOverlay();
        }

        private void ShowHeroDamage(global::BattleEvent hit)
        {
            if (hit.HpBefore <= hit.HpAfter || hit.TargetId != _localDamageUnitId ||
                !CanShowTransientFeedback || _battleIsFinished) return;
            bool periodic = hit.StatusInstanceId != 0;
            if (periodic && PresentationTime < _nextPeriodicSpatter) return;
            if (periodic) _nextPeriodicSpatter = PresentationTime + .36f;
            if (_heroDamageOverlay == null) CreateHeroDamageOverlay();

            _unitMaxHp.TryGetValue(hit.TargetId, out var maxHp);
            float fraction = (float)(hit.HpBefore - hit.HpAfter) / System.Math.Max(1L, System.Math.Max(maxHp, hit.HpBefore));
            float strength = Mathf.Clamp01(.40f + 1.65f * Mathf.Sqrt(fraction) + (hit.Critical ? .12f : 0f));
            if (periodic) strength *= .55f;

            bool right = (hit.Sequence & 1UL) != 0;
            if (_unitVisuals.TryGetValue(hit.ActorId, out var source) && _unitVisuals.TryGetValue(hit.TargetId, out var target))
                right = Vector3.Dot(source.Sphere.position - target.Sphere.position, _battleCamera.transform.right) > 0f;
            _heroDamageOverlay.gameObject.SetActive(true);
            StampScreenEdge(right ? 2 : 0, strength);
            if (!periodic && (hit.Critical || fraction >= .12f)) StampScreenEdge(right ? 0 : 2, strength * .65f);
            UpdateHeroDamageOverlay();
        }

        private void CreateHeroDamageOverlay()
        {
            _heroDamageOverlay = new GameObject("HeroDamageOverlay", typeof(RectTransform)).GetComponent<RectTransform>();
            _heroDamageOverlay.SetParent(transform, false);
            _heroDamageOverlay.SetAsFirstSibling();
            _heroDamageOverlay.anchorMin = Vector2.zero;
            _heroDamageOverlay.anchorMax = Vector2.one;
            _heroDamageOverlay.offsetMin = _heroDamageOverlay.offsetMax = Vector2.zero;
            var sprite = Resources.Load<Sprite>("BattleVfx/HeroBloodSpatter");
            for (int i = 0; i < _screenSpatter.Length; i++)
            {
                var image = new GameObject("BloodSpatter" + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.sprite = sprite;
                image.raycastTarget = false;
                var rect = image.rectTransform;
                rect.SetParent(_heroDamageOverlay, false);
                bool right = i >= 2;
                float y = i % 2 == 0 ? .72f : .29f;
                rect.anchorMin = rect.anchorMax = new Vector2(right ? 1f : 0f, y + (right ? -.06f : .04f));
                rect.pivot = new Vector2(.055f, .5f);
                rect.localScale = new Vector3(right ? -1f : 1f, 1f, 1f);
                rect.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? -14f : 19f) * (right ? -1f : 1f));
                image.enabled = false;
                _screenSpatter[i] = new ScreenSpatter { Image = image };
            }
        }

        private void StampScreenEdge(int side, float strength)
        {
            var first = _screenSpatter[side];
            var second = _screenSpatter[side + 1];
            var patch = first.Image.enabled && (!second.Image.enabled || first.Started > second.Started) ? second : first;
            patch.Started = PresentationTime;
            patch.Duration = Mathf.Lerp(.65f, 1.4f, strength);
            patch.Peak = Mathf.Max(patch.Image.enabled ? patch.Image.color.a : 0f, strength);
            patch.Size = Mathf.Lerp(.20f, .34f, strength);
            patch.Image.enabled = true;
        }

        private void UpdateHeroDamageOverlay()
        {
            if (_heroDamageOverlay == null || !_heroDamageOverlay.gameObject.activeSelf) return;
            bool visible = false;
            float edge = Mathf.Min(_heroDamageOverlay.rect.width, _heroDamageOverlay.rect.height);
            foreach (var patch in _screenSpatter)
            {
                if (!patch.Image.enabled) continue;
                float t = (PresentationTime - patch.Started) / patch.Duration;
                if (t >= 1f) { patch.Image.enabled = false; continue; }
                visible = true;
                float width = patch.Size * edge;
                var rect = patch.Image.rectTransform;
                rect.sizeDelta = new Vector2(width, width * .75f);
                rect.anchoredPosition = Vector2.down * (width * .07f * t * t);
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.26f, 1f, t));
                patch.Image.color = new Color(1f, 1f, 1f, patch.Peak * (1f - fade));
            }
            if (!visible) _heroDamageOverlay.gameObject.SetActive(false);
        }

        private void ClearHeroDamageOverlay()
        {
            _nextPeriodicSpatter = 0f;
            if (_heroDamageOverlay == null) return;
            foreach (var patch in _screenSpatter) patch.Image.enabled = false;
            _heroDamageOverlay.gameObject.SetActive(false);
        }
    }
}
