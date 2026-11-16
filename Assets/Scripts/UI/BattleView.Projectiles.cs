using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private SpriteRenderer CreateBattleArt(Transform parent, string name, string resource,
            int cacheKey, float scale, int order)
        {
            if (!_skillFxSprites.TryGetValue(cacheKey, out var sprite) || sprite == null)
            {
                var texture = Resources.Load<Texture2D>(resource);
                if (texture == null) return null;
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f, .5f), Mathf.Max(texture.width, texture.height));
                sprite.name = name + "-sprite";
                _skillFxSprites[cacheKey] = sprite;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private List<UnitVisual> CollectActionTargets(global::BattleEvent skillEvent)
        {
            var targets = new List<UnitVisual>();
            var ids = new HashSet<string>(System.StringComparer.Ordinal);
            void AddTarget(string id)
            {
                if (string.IsNullOrEmpty(id) || !ids.Add(id) ||
                    IsTargetActionAborted(skillEvent.Action, skillEvent.ActorId, id)) return;
                var unit = EnsureUnitVisual(id);
                if (unit != null) targets.Add(unit);
            }
            if (skillEvent.TargetIds.Count > 0)
                foreach (string id in skillEvent.TargetIds) AddTarget(id);
            else
                AddTarget(skillEvent.TargetId);
            return targets;
        }

        private IEnumerator AnimateSkillProjectiles(UnitVisual attacker, List<UnitVisual> targets,
            float travelDuration, float fadeDuration, ulong action, bool stunSkill, bool basicAttack)
        {
            // 同一次施法的弹道逐帧并行推进，共用命中时刻；不串行攻击，也不重播角色出手。
            var projectiles = new List<IEnumerator>(targets.Count);
            foreach (var target in targets)
                if (!IsTargetActionAborted(action, attacker.UnitId, target.UnitId))
                    projectiles.Add(basicAttack
                        ? AnimateBlueBeam(attacker, target, travelDuration, fadeDuration, action, false, true, false)
                        : AnimateSpiritOrb(attacker, target, travelDuration, action, stunSkill, targets.Count > 1));
            if (targets.Count > 1)
                projectiles.Add(AnimateAreaImpact(attacker, targets, travelDuration, fadeDuration, action));
            try
            {
                while (projectiles.Count > 0)
                {
                    for (int i = projectiles.Count - 1; i >= 0; i--)
                    {
                        // AnimateBlueBeam 仅逐帧 yield null，弹道和命中淡出都由本协程统一调度。
                        if (projectiles[i].MoveNext()) continue;
                        (projectiles[i] as System.IDisposable)?.Dispose();
                        projectiles.RemoveAt(i);
                    }
                    if (projectiles.Count > 0) yield return null;
                }
            }
            finally
            {
                foreach (var projectile in projectiles)
                    (projectile as System.IDisposable)?.Dispose();
            }
        }

        // 技能用带旋转符环与环绕灵珠的能量弹；普攻仍使用短促剑痕。
        private IEnumerator AnimateSpiritOrb(UnitVisual attacker, UnitVisual target, float travelDuration,
            ulong action, bool stunSkill, bool areaAttack)
        {
            var root = new GameObject("SpiritOrb-" + action + "-" + target.UnitId);
            root.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(root);
            SkillKind kind = attacker.SkillKind;
            Color tint = SkillKindColor(kind);
            float size = areaAttack ? .60f : .48f;
            try
            {
                var glow = CreateControlFx(root.transform, "OrbHalo", true, size, 116);
                glow.enabled = kind != SkillKind.Strike && kind != SkillKind.Dot;
                var core = CreateControlFx(root.transform, "OrbCore", false, size * .48f, 119);
                core.enabled = kind != SkillKind.Silence;
                int count = kind == SkillKind.Stun ? 2 : kind == SkillKind.Dot || areaAttack ? 3 : 0;
                var satellites = new SpriteRenderer[count];
                for (int i = 0; i < satellites.Length; i++)
                    satellites[i] = CreateControlFx(root.transform, "OrbSatellite" + i, false, .13f, 118);
                var trail = CreateBeamLine(root.transform, "SpiritTrail", .15f,
                    new Color(tint.r, tint.g, tint.b, .8f));
                var bars = kind == SkillKind.Silence ? new[] {
                    CreateBeamLine(root.transform, "SilenceCrossA", .045f, tint),
                    CreateBeamLine(root.transform, "SilenceCrossB", .045f, tint) } : new LineRenderer[0];
                travelDuration = Mathf.Max(.001f, travelDuration);
                float launchedAt = PresentationTime;
                while (PresentationTime < launchedAt + travelDuration)
                {
                    if (IsActionAborted(action, attacker.UnitId) ||
                        _cancelledActionTargets.Contains((action, target.UnitId))) yield break;
                    float t = Mathf.Clamp01((PresentationTime - launchedAt) / travelDuration);
                    Vector3 origin = GetBeamOrigin(attacker, target);
                    Vector3 destination = GetBeamTarget(target);
                    float arc = Mathf.Sin(t * Mathf.PI) * (areaAttack ? .25f : .15f);
                    Vector3 position = Vector3.Lerp(origin, destination, t) + Vector3.up * arc;
                    root.transform.position = position;
                    glow.transform.localRotation = Quaternion.Euler(0f, 0f, -PresentationTime * 250f);
                    glow.color = new Color(tint.r, tint.g, tint.b, .9f);
                    Vector3 direction = destination - origin;
                    core.transform.localRotation = Quaternion.Euler(0f, 0f,
                        Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
                    core.transform.localScale = kind == SkillKind.Strike || kind == SkillKind.Dot
                        ? new Vector3(size * .35f, size * 1.2f, 1f) : Vector3.one * size * .5f;
                    core.color = Color.Lerp(tint, Color.white, .3f);
                    for (int i = 0; i < bars.Length; i++)
                    {
                        bars[i].positionCount = 2;
                        Vector3 half = new Vector3(.13f, i == 0 ? .13f : -.13f, 0f);
                        bars[i].SetPosition(0, position - half);
                        bars[i].SetPosition(1, position + half);
                    }
                    for (int i = 0; i < satellites.Length; i++)
                    {
                        float angle = PresentationTime * 9f + i * Mathf.PI * 2f / satellites.Length;
                        satellites[i].transform.localPosition = kind == SkillKind.Dot
                            ? new Vector3((i - 1) * .09f, -.12f - i * .10f, -.03f)
                            : new Vector3(Mathf.Cos(angle) * size * .42f, Mathf.Sin(angle) * size * .42f, -.03f);
                        satellites[i].color = tint;
                    }
                    SetSingleTrail(trail, origin, destination, t, .06f, -.04f);
                    yield return null;
                }
                // 灵珠抵达后只收尾，命中/治疗/控制的反馈由对应服务端事件呈现。
                float fadeStartedAt = PresentationTime;
                Vector3 haloScale = glow.transform.localScale;
                Vector3 coreScale = core.transform.localScale;
                const float impactDuration = .24f;
                while (PresentationTime - fadeStartedAt < impactDuration)
                {
                    float t = Mathf.Clamp01((PresentationTime - fadeStartedAt) / impactDuration);
                    root.transform.position = GetBeamTarget(target);
                    glow.transform.localScale = haloScale * Mathf.Lerp(1f, .6f, t);
                    glow.color = new Color(tint.r, tint.g, tint.b, 1f - t);
                    core.transform.localScale = coreScale * Mathf.Lerp(1f, .25f, t);
                    core.color = new Color(tint.r, tint.g, tint.b, 1f - t);
                    for (int i = 0; i < bars.Length; i++)
                    {
                        Vector3 half = new Vector3(.13f, i == 0 ? .13f : -.13f, 0f);
                        bars[i].SetPosition(0, root.transform.position - half);
                        bars[i].SetPosition(1, root.transform.position + half);
                        SetBeamAlpha(bars[i], 1f - t);
                    }
                    foreach (var satellite in satellites)
                        satellite.color = new Color(tint.r, tint.g, tint.b, 1f - t);
                    SetBeamAlpha(trail, .7f * (1f - t));
                    yield return null;
                }
            }
            finally { DestroyTransientEffect(root); }
        }

        private IEnumerator AnimateLaunchFlare(UnitVisual attacker, UnitVisual target, float duration,
            ulong action, bool basicAttack, bool stunSkill)
        {
            if (duration <= 0f || attacker?.Sphere == null || target?.Sphere == null) yield break;
            var root = new GameObject("AttackLaunch-" + action);
            root.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(root);
            try
            {
                var ring = basicAttack ? null :
                    CreateControlFx(root.transform, "LaunchRing", true, .15f, 110);
                var slash = basicAttack
                    ? CreateBattleArt(root.transform, "LaunchSlash", "BattleVfx/BasicSlash", 201, .15f, 112)
                    : null;
                Color color = basicAttack ? new Color(1f, .8f, .42f) : SkillKindColor(attacker.SkillKind);
                float startedAt = PresentationTime;
                while (PresentationTime - startedAt < duration)
                {
                    if (IsActionAborted(action, attacker.UnitId)) yield break;
                    float t = Mathf.Clamp01((PresentationTime - startedAt) / duration);
                    Vector3 origin = GetBeamOrigin(attacker, target);
                    Vector3 direction = GetBeamTarget(target) - origin;
                    if (ring != null)
                    {
                        ring.transform.position = origin;
                        ring.transform.rotation = Quaternion.Euler(0f, 0f, PresentationTime * 120f);
                        ring.transform.localScale = Vector3.one * Mathf.Lerp(.28f, .55f, t);
                        ring.color = new Color(color.r, color.g, color.b, .85f * (1f - t));
                    }
                    if (slash != null)
                    {
                        slash.transform.position = origin;
                        slash.transform.rotation = Quaternion.Euler(0f, 0f,
                            Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 20f);
                        slash.transform.localScale = new Vector3(.8f, .45f, 1f) * Mathf.Lerp(.7f, 1.0f, t);
                        slash.color = new Color(1f, 1f, 1f, .95f * (1f - t));
                    }
                    yield return null;
                }
            }
            finally { DestroyTransientEffect(root); }
        }

        private IEnumerator AnimateAreaImpact(UnitVisual attacker, List<UnitVisual> targets,
            float travelDuration, float fadeDuration, ulong action)
        {
            Color tint = SkillKindColor(attacker.SkillKind);
            float arrival = PresentationTime + travelDuration;
            float elapsed = 0f;
            while (PresentationTime < arrival)
            {
                if (IsActionAborted(action, attacker.UnitId)) yield break;
                yield return null;
            }
            if (fadeDuration <= 0f || IsActionAborted(action, attacker.UnitId)) yield break;
            Vector3 center = Vector3.zero;
            int count = 0;
            foreach (var target in targets)
            {
                if (target.Sphere == null || _cancelledActionTargets.Contains((action, target.UnitId))) continue;
                center += GetBeamTarget(target);
                count++;
            }
            if (count < 2) yield break;
            center /= count;
            float radius = .42f;
            foreach (var target in targets)
                if (target.Sphere != null && !_cancelledActionTargets.Contains((action, target.UnitId)))
                    radius = Mathf.Max(radius, Vector2.Distance(center, GetBeamTarget(target)) + .32f);

            var effect = new GameObject("AreaImpact-" + action);
            effect.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(effect);
            try
            {
                var ring = CreateFxRenderer(effect.transform, "AreaInkRing", 0, 1, 1f, 74);
                if (ring == null) yield break;
                ring.transform.position = center;
                elapsed = 0f;
                while (elapsed < fadeDuration)
                {
                    elapsed += PresentationDelta;
                    float t = Mathf.Clamp01(elapsed / fadeDuration);
                    float diameter = radius * 2f * Mathf.Lerp(.84f, 1.08f, t);
                    ring.transform.localScale = new Vector3(diameter, diameter * .45f, 1f);
                    ring.color = new Color(tint.r, tint.g, tint.b, .40f * (1f - t));
                    yield return null;
                }
            }
            finally { DestroyTransientEffect(effect); }
        }
    }
}
