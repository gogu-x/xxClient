using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        // The server assigns a battle-wide instance ID and increments its version on refresh.
        private readonly Dictionary<ulong, (string Target, ulong Version)> _activeStuns = new();

        private bool HasActiveStun(string target)
        {
            foreach (var status in _activeStuns.Values)
                if (status.Target == target) return true;
            return false;
        }

        private void ApplyStunStatus(global::BattleEvent battleEvent, UnitVisual target)
        {
            if (battleEvent.StatusInstanceId != 0)
            {
                if (_activeStuns.TryGetValue(battleEvent.StatusInstanceId, out var previous) &&
                    previous.Version > battleEvent.StatusVersion) return;
                _activeStuns[battleEvent.StatusInstanceId] = (battleEvent.TargetId, battleEvent.StatusVersion);
            }
            SetUnitStunned(target, true);
        }

        private void RemoveStunStatus(global::BattleEvent battleEvent)
        {
            if (!_activeStuns.TryGetValue(battleEvent.StatusInstanceId, out var status) ||
                status.Version != battleEvent.StatusVersion) return;
            _activeStuns.Remove(battleEvent.StatusInstanceId);
            SetUnitStunned(EnsureUnitVisual(status.Target), HasActiveStun(status.Target));
        }

        private readonly Dictionary<ulong, (string Target, ulong Version, global::StatusType Kind, long StartMs, long EndMs)> _statusMarkers = new();

        private static global::StatusType StatusKind(global::BattleEvent e) =>
            e.StatusType != global::StatusType.Unspecified ? e.StatusType :
                (global::StatusType)BattleStatusPresentationCatalog.GetStatusKind(e.StatusId);

        private bool ApplyStatusMarker(global::BattleEvent e, UnitVisual visual)
        {
            if (e.StatusInstanceId == 0 || visual?.Sphere == null) return false;
            bool refresh = _statusMarkers.TryGetValue(e.StatusInstanceId, out var previous);
            if (refresh && previous.Version >= e.StatusVersion) return false;
            var kind = StatusKind(e);
            _statusMarkers[e.StatusInstanceId] = (e.TargetId, e.StatusVersion, kind, e.ElapsedMs, e.StatusExpireMs);
            if (kind == global::StatusType.Silence && e.TargetId == _control?.UnitId) RefreshCommandSelection();
            return !refresh;
        }

        private bool HasSilence(string target)
        {
            foreach (var status in _statusMarkers.Values)
                if (status.Target == target && status.Kind == global::StatusType.Silence) return true;
            return false;
        }

        private void RemoveStatusMarker(global::BattleEvent e)
        {
            if (!_statusMarkers.TryGetValue(e.StatusInstanceId, out var status) || status.Version != e.StatusVersion) return;
            _statusMarkers.Remove(e.StatusInstanceId);
            if (status.Kind == global::StatusType.Silence && status.Target == _control?.UnitId) RefreshCommandSelection();
        }

        private void ClearStatusMarkers() => _statusMarkers.Clear();

        private static readonly Color StunTint = QuietInkUI.Gold;
        private readonly Sprite[] _controlFxSprites = new Sprite[2];

        private void WarmupControlFx()
        {
            // 进入战斗时生成，两种纹理都不留到第一次控制命中再上传。
            for (int index = 0; index < _controlFxSprites.Length; index++)
            {
                if (_controlFxSprites[index] != null) continue;
                bool sigil = index == 1;
                // 白色几何星纹用颜色着色，避免蓝色技能图集乘金色后变成绿色。
                const int size = 128;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { name = sigil ? "StunSigil" : "StunStar", filterMode = FilterMode.Bilinear };
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2f - 1f;
                    float dy = (y + .5f) / size * 2f - 1f;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float contour = Mathf.Pow(Mathf.Abs(dx), .55f) + Mathf.Pow(Mathf.Abs(dy), .55f);
                    float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.94f, 1.05f, contour));
                    if (sigil)
                    {
                        float ring = Mathf.Min(Mathf.Abs(radius - .68f), Mathf.Abs(radius - .84f));
                        alpha = Mathf.Max(alpha, 1f - Mathf.SmoothStep(0f, 1f,
                            Mathf.InverseLerp(.008f, .028f, ring)));
                    }
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                _controlFxSprites[index] = Sprite.Create(texture, new Rect(0, 0, size, size),
                    new Vector2(.5f, .5f), size);
            }
        }

        private SpriteRenderer CreateControlFx(Transform parent, string name, bool sigil, float scale, int order)
        {
            int index = sigil ? 1 : 0;
            if (_controlFxSprites[index] == null) WarmupControlFx();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = _controlFxSprites[index];
            renderer.color = StunTint;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void PrepareUnitControlVisuals(UnitVisual unit)
        {
            if (unit?.Sphere == null || unit.StunStars != null) return;
            // 随单位一起预建，状态切换只启用/隐藏，避免第一次眩晕时创建组件。
            unit.StunStars = new SpriteRenderer[3];
            for (int i = 0; i < unit.StunStars.Length; i++)
            {
                var star = CreateControlFx(unit.Sphere, "StunStar" + i, false, .085f, 102);
                star.enabled = false;
                unit.StunStars[i] = star;
            }
        }

        private void ReleaseControlFx()
        {
            for (int i = 0; i < _controlFxSprites.Length; i++)
            {
                var sprite = _controlFxSprites[i];
                _controlFxSprites[i] = null;
                if (sprite == null) continue;
                Destroy(sprite.texture);
                Destroy(sprite);
            }
        }

        private void SetUnitStunned(UnitVisual unit, bool stunned)
        {
            if (unit == null || unit.DeathStarted || unit.IsStunned == stunned) return;
            unit.IsStunned = stunned;
            // 状态施加和移除均按服务端事件的逻辑时间播放。
            AppendReferenceLog(ReferenceUnitName(unit.UnitId) + (stunned
                ? "<color=#A17B35>眩晕</color>"
                : "<color=#347F78>恢复行动</color>"));
        }

        private IEnumerator AnimateStunCharge(UnitVisual caster, UnitVisual target, float duration, ulong action)
        {
            var root = new GameObject("StunCastCharge");
            root.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(root);
            var seal = CreateControlFx(root.transform, "GatheringSigil", true, .25f, 88);
            float elapsed = 0f;
            while (elapsed < duration && !IsActionAborted(action, caster.UnitId))
            {
                elapsed += PresentationDelta;
                float progress = Mathf.Clamp01(elapsed / duration);
                if (seal != null)
                {
                    seal.transform.position = GetBeamOrigin(caster, target);
                    seal.transform.localScale = Vector3.one * Mathf.Lerp(.22f, .65f, progress);
                    seal.transform.localRotation = Quaternion.Euler(0f, 0f, -80f * progress);
                    seal.color = new Color(StunTint.r, StunTint.g, StunTint.b,
                        Mathf.Clamp01(progress * 4f));
                }
                yield return null;
            }
            DestroyTransientEffect(root);
        }

        private void UpdateUnitControlVisuals()
        {

            foreach (var unit in _unitVisuals.Values)
            {
                bool visible = unit.IsStunned && !unit.DeathStarted && _resultPage == null;
                // 眩晕只阻止下一次行动，不能中断服务端已经允许、尚未结束的出手。
                bool completingCast = unit.AttackPlaying && PresentationTime < unit.AttackBlendEnd;
                float targetWeight = visible && !completingCast ? 1f : 0f;
                unit.StunPoseWeight = Mathf.MoveTowards(unit.StunPoseWeight, targetWeight,
                    PresentationDelta / .22f);
                float weight = Mathf.SmoothStep(0f, 1f, unit.StunPoseWeight);
                if (unit.ControlRoot != null)
                {
                    float phase = PresentationTime * 2.1f + Mathf.Abs(unit.UnitId.GetHashCode() % 628) * .01f;
                    float sway = Mathf.Sin(phase);
                    float floatOffset = Mathf.Sin(phase * .73f + .6f);
                    // 在原有受控倾斜上轻摆；逐帧绝对赋值，不累积偏移，也不改骨骼动画速度。
                    unit.ControlRoot.localPosition = new Vector3(sway * .004f,
                        -.025f + floatOffset * .003f, 0f) * weight;
                    unit.ControlRoot.localRotation = Quaternion.Euler(0f, 0f,
                        ((unit.IsDefender ? -2.5f : 2.5f) + sway * .4f) * weight);
                }
            }
        }

        private void UpdateUnitControlStars()
        {
            // 骨骼与飞行位置本帧更新完成后再定位，星环不滞后一帧。
            foreach (var unit in _unitVisuals.Values)
            {
                bool visible = unit.IsStunned && !unit.DeathStarted && _resultPage == null;
                if (unit.StunStars == null) continue;
                // 星环独立于受击节点与骨骼，死亡/离开时随单位一起清理，不占用战斗完成计数。
                Vector3 center = UnitHeadPosition(unit) + Vector3.up * .16f;
                center.z = -.65f;
                for (int i = 0; i < unit.StunStars.Length; i++)
                {
                    var star = unit.StunStars[i];
                    if (star == null) continue;
                    star.enabled = visible;
                    if (!visible) continue;
                    float angle = PresentationTime * 2.8f + i * Mathf.PI * 2f / unit.StunStars.Length;
                    star.transform.position = center + new Vector3(Mathf.Cos(angle) * .27f,
                        Mathf.Sin(angle) * .075f, 0f);
                    star.transform.rotation = Quaternion.Euler(0f, 0f, -PresentationTime * 50f);
                    star.color = StunTint;
                }
            }
        }

        private static void ClearUnitControlVisual(UnitVisual unit)
        {
            unit.IsStunned = false;
            unit.StunPoseWeight = 0f;
            if (unit.ControlRoot != null)
            {
                unit.ControlRoot.localPosition = Vector3.zero;
                unit.ControlRoot.localRotation = Quaternion.identity;
            }
            if (unit.StunStars != null)
                foreach (var star in unit.StunStars)
                    if (star != null) star.enabled = false;
        }

        private sealed class StatusBadge
        {
            public RectTransform Root;
            public UnityEngine.UI.Image Timer;
            public bool Visible;
            public long StartMs, EndMs;
        }

        private const float BadgeWidth = 134f, BadgeHeight = 40f, BadgeGap = 4f;

        private StatusBadge CreateStatusBadge(ReferenceUnitHud hud, global::StatusType type)
        {
            var kind = StatusSkillKind(type);
            var tint = Color.Lerp(SkillKindColor(kind), Color.white, .32f);
            string label = kind == SkillKind.Unknown ? "状态" : SkillKindLabel(kind);
            float width = label.Length <= 2 ? 96f : BadgeWidth;
            var plate = HudBlock(hud.StatusRoot, type.ToString(), 0, 0, width, BadgeHeight,
                Color.Lerp(new Color(.065f, .09f, .10f), tint, .15f));
            plate.sprite = GetRoundedBarSprite(.1f);
            plate.type = UnityEngine.UI.Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = .25f;
            var face = SkillFace(kind);
            ArtLayer(plate.transform, "Icon", HudArt(face.art), 3, 2, 35, 35);
            var text = QuietInkUI.Text(plate.transform, "Name", label, 40, 0, width - 42, 35, 22, tint,
                TextAlignmentOptions.MidlineLeft);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var timer = HudBlock(plate.transform, "TimeLeft", 41, 33, width - 52, 3, tint);
            timer.type = UnityEngine.UI.Image.Type.Filled;
            timer.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            timer.sprite = plate.sprite;
            return new StatusBadge { Root = plate.rectTransform, Timer = timer };
        }

        private void RefreshUnitControlHud(UnitVisual unit, ReferenceUnitHud hud)
        {
            foreach (var badge in hud.Badges)
                if (badge != null) { badge.Visible = false; badge.EndMs = 0; }
            if (!unit.DeathStarted && _resultPage == null)
            {
                foreach (var status in _statusMarkers.Values)
                {
                    if (status.Target != unit.UnitId) continue;
                    int index = (int)status.Kind;
                    if (index < 0 || index >= hud.Badges.Length) index = 0;
                    var badge = hud.Badges[index] ??= CreateStatusBadge(hud, (global::StatusType)index);
                    badge.Visible = true;
                    if (status.EndMs > badge.EndMs)
                    {
                        badge.StartMs = status.StartMs;
                        badge.EndMs = status.EndMs;
                    }
                }
                if (unit.IsStunned)
                    (hud.Badges[1] ??= CreateStatusBadge(hud, global::StatusType.Stun)).Visible = true;
            }
            int count = 0;
            foreach (var badge in hud.Badges) if (badge != null && badge.Visible) count++;
            int columns = count > 2 ? 2 : 1;
            hud.StatusWidth = count == 0 ? 0 : columns * (BadgeWidth + BadgeGap) - BadgeGap;
            hud.StatusHeight = ((count + columns - 1) / columns) * (BadgeHeight + BadgeGap);
            hud.StatusRoot.gameObject.SetActive(count != 0);
            int place = 0;
            // Start beside the HP bar with controls; unknown effects come last.
            for (int i = 1; i <= hud.Badges.Length; i++)
            {
                var badge = hud.Badges[i % hud.Badges.Length];
                if (badge == null) continue;
                badge.Root.gameObject.SetActive(badge.Visible);
                if (!badge.Visible) continue;
                int row = place / columns;
                int cells = Mathf.Min(columns, count - row * columns);
                float left = (UnitHudWidth - cells * (BadgeWidth + BadgeGap) + BadgeGap) * .5f;
                badge.Root.anchoredPosition = new Vector2(left + place % columns * (BadgeWidth + BadgeGap) +
                    (BadgeWidth - badge.Root.sizeDelta.x) * .5f,
                    (row + 1) * (BadgeHeight + BadgeGap));
                badge.Timer.enabled = badge.EndMs > badge.StartMs;
                if (badge.Timer.enabled)
                {
                    double nowMs = (PresentationTime - _timelineEpoch) / _tickDurationSeconds;
                    badge.Timer.fillAmount = Mathf.Clamp01((float)((badge.EndMs - nowMs) / (badge.EndMs - badge.StartMs)));
                }
                place++;
            }
        }

        private IEnumerator AnimateStatusImpact(UnitVisual target, SkillKind kind)
        {
            if (!CanShowTransientFeedback || target?.Sphere == null || target.DeathStarted) yield break;
            var root = new GameObject("StatusImpact-" + kind);
            root.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(root);
            var face = root.AddComponent<SpriteRenderer>();
            face.sprite = HudArt(SkillFace(kind).art);
            face.sortingOrder = 125;
            var ring = CreateControlFx(root.transform, "Imprint", true, 1f, 124);
            var tint = SkillKindColor(kind);
            var left = kind == SkillKind.Silence ? CreateControlFx(root.transform, "LeftSeal", false, 1f, 126) : null;
            var right = left != null ? CreateControlFx(root.transform, "RightSeal", false, 1f, 126) : null;
            float start = PresentationTime;
            try
            {
                while (root != null && target.Sphere != null && !target.DeathStarted && CanShowTransientFeedback)
                {
                    float t = (PresentationTime - start) / .44f;
                    if (t >= 1f) break;
                    var camera = _battleCamera.transform;
                    float height = CharacterNormalizedHeight * target.BaseScale.y;
                    var center = target.Chest != null ? target.Chest.position : target.Sphere.position + Vector3.up * height * .65f;
                    float travel = kind == SkillKind.Hot ? .23f : kind == SkillKind.Dot ? -.18f :
                        kind == SkillKind.Attribute ? .12f : 0f;
                    root.transform.SetPositionAndRotation(center + camera.up * (height * travel * t) -
                        camera.forward * height * .35f, camera.rotation);
                    float size = height * Mathf.Lerp(.27f, .20f, Mathf.SmoothStep(0, 1, t * 3f));
                    float spriteWidth = face.sprite != null ? face.sprite.bounds.size.x : 1f;
                    root.transform.localScale = Vector3.one * (size / Mathf.Max(.01f, spriteWidth));
                    float alpha = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.50f, 1f, t));
                    face.color = new Color(1, 1, 1, alpha);
                    float radius = kind == SkillKind.Silence ? Mathf.Lerp(2.15f, 1.1f, Mathf.Clamp01(t * 2.5f)) :
                        Mathf.Lerp(1.4f, 1.95f, t);
                    ring.transform.localScale = Vector3.one * (spriteWidth * radius);
                    ring.color = new Color(tint.r, tint.g, tint.b, alpha * .65f);
                    if (left != null)
                    {
                        float separation = spriteWidth * Mathf.Lerp(.88f, .32f, Mathf.SmoothStep(0, 1, t * 3f));
                        left.transform.localPosition = Vector3.left * separation;
                        right.transform.localPosition = Vector3.right * separation;
                        left.transform.localRotation = Quaternion.Euler(0, 0, -32);
                        right.transform.localRotation = Quaternion.Euler(0, 0, 32);
                        left.transform.localScale = right.transform.localScale = new Vector3(.14f, 1.05f, 1f) * spriteWidth;
                        left.color = right.color = new Color(tint.r, tint.g, tint.b, alpha);
                    }
                    yield return null;
                }
            }
            finally { DestroyTransientEffect(root); }
        }
    }
}
