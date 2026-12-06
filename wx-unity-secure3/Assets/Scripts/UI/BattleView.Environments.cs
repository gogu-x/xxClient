using XiuXian.Config;
using XiuXian.Config;
using UnityEngine;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private const float NeutralCameraSize = 5f;
        private static readonly Quaternion DuelViewAngle = Quaternion.Euler(14f, 8f, 0f);
        private Vector2 _framingOffset, _contactKick;
        private float _contactKickAt;
        private ulong _contactKickAction;
        private static System.Collections.Generic.IReadOnlyList<XiuXian.Config.Rows.BattleStageDisplayCfgRow> PortraitStages => GameConfig.BattleStageDisplayCfg.Rows;
        private static int _nextArenaStage;
        private int _stageIndex;
        private Sprite[] _stageSprites;
        private bool IsPortraitStage => _backgroundIsPortrait && !(_onTrail && _trailSite < 0);

        private Sprite _sanctum, _groundShadow, _trailPortrait, _trailLandscape;
        private Texture2D _shadowTexture;
        private readonly System.Collections.Generic.List<Rect> _placedNameplates = new();

        // Camera and nameplates share the unobstructed part of the canvas.
        private Rect CombatScreenRect()
        {
            Rect safe = Screen.safeArea;
            if (_logPlate == null) return safe;
            float top = safe.yMax;
            float controlsInset = _battleChoices != null ? 92f : 0f;
            float bottom = Mathf.Max(safe.yMin, RectTransformUtility.WorldToScreenPoint(null,
                _logPlate.TransformPoint(_logPlate.rect.max + Vector2.up * controlsInset)).y);
            return top - bottom > safe.height * .25f
                ? Rect.MinMaxRect(safe.xMin, bottom, safe.xMax, top)
                : safe;
        }

        private void SelectBattleEnvironment()
        {
            if (_sanctum == null)
            {
                var texture = XiuXian.RealmMap.GameplayContent.Load<Texture2D>("BattleScenes/" + GameConfig.BattleVisualRuleCfg.Get(1).Sanctum);
                if (texture == null) texture = XiuXian.RealmMap.GameplayContent.Load<Texture2D>("BattleScenes/" + GameConfig.BattleVisualRuleCfg.Get(1).Alternate);
                if (texture != null)
                    _sanctum = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        new Vector2(.5f, .5f), 100f);
            }
            _landscapeBackgroundSprite = _portraitBackgroundSprite = _sanctum;
            if (_onTrail && _trailSite < 0)
            {
                if (_trailPortrait == null) _trailPortrait = LoadTrailBackdrop(GameConfig.BattleVisualRuleCfg.Get(1).Trail);
                if (_trailLandscape == null) _trailLandscape = LoadTrailBackdrop(GameConfig.BattleVisualRuleCfg.Get(1).WideTrail);
                _portraitBackgroundSprite = _trailPortrait;
                _landscapeBackgroundSprite = _trailLandscape;
            }
            else
            {
                _stageSprites ??= new Sprite[PortraitStages.Count];
                if (_stageSprites[_stageIndex] == null)
                    _stageSprites[_stageIndex] = LoadTrailBackdrop(PortraitStages[_stageIndex].Scene);
                _portraitBackgroundSprite = _stageSprites[_stageIndex];
            }
            if (_battleCamera != null)
            {
                _framingOffset = _contactKick = Vector2.zero;
                _contactKickAction = 0;
                _battleCamera.orthographicSize = NeutralCameraSize;
                _battleCamera.transform.localPosition = _cameraHomePosition;
            }
            UpdateBackgroundSprite();
            FitBattleBackground();
        }

        private void UpdateDuelCamera()
        {
            if (_battleCamera == null || !_hasBattleSession || _isBattleMinimized || _battleIsFinished) return;
            Bounds group = default;
            int count = 0;
            foreach (var unit in _unitVisuals.Values)
            {
                if (unit.DeathStarted || unit.Sphere == null) continue;
                var foot = unit.Sphere.position;
                float height = unit.BaseScale.y * CharacterNormalizedHeight;
                // 从待机起就给宽肩和举过头顶的石锤留位，挥到顶点时无需临时拉镜头。
                bool frameHammer = unit.UsesStoneHammer && !_wideBattleLayout;
                var center = Quaternion.Inverse(DuelViewAngle) * (foot + Vector3.up * height * (frameHammer ? .76f : .5f));
                var bounds = new Bounds(center, frameHammer
                    ? new Vector3(height * 1.65f, height * 1.64f, 0f)
                    : new Vector3(height * .95f, height * 1.12f, 0f));
                if (count++ == 0) group = bounds;
                else group.Encapsulate(bounds);
            }
            if (count == 0) return;
            Rect visible = CombatScreenRect();
            float size = Mathf.Clamp(Mathf.Max(
                group.extents.x / (_battleCamera.aspect * .85f * visible.width / Screen.width),
                group.extents.y / (.78f * visible.height / Screen.height)), _wideBattleLayout ? 3.68f : 3.15f, NeutralCameraSize);
            // 增援进场时迅速让出空间；倒地减员时平缓推近。
            float blend = 1f - Mathf.Exp(-PresentationDelta * (size > _battleCamera.orthographicSize ? 5f : 2.4f));
            _battleCamera.orthographicSize = Mathf.Lerp(_battleCamera.orthographicSize, size, blend);
            float margin = NeutralCameraSize - _battleCamera.orthographicSize;
            Vector3 focus = group.center - new Vector3((visible.center.x / Screen.width - .5f) * _battleCamera.aspect,
                visible.center.y / Screen.height - .5f, 0f) * (2f * _battleCamera.orthographicSize);
            _framingOffset = Vector2.Lerp(_framingOffset, focus, blend);
            float t = Mathf.Clamp01((PresentationTime - _contactKickAt) / .13f);
            // 一次贴刃推镜，快速到峰值后回稳。群攻的多个受击事件共用同一拍。
            float pulse = Mathf.Min(t / .18f, 1f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.18f, 1f, t)));
            Vector2 offset = _framingOffset + _contactKick * pulse;
            _battleCamera.transform.localPosition = _cameraHomePosition + DuelViewAngle * new Vector3(
                Mathf.Clamp(offset.x, -margin * _battleCamera.aspect, margin * _battleCamera.aspect),
                Mathf.Clamp(offset.y, -margin, margin), 0f);
        }

        private void AccentMeleeContact(UnitVisual source, UnitVisual target, global::BattleEvent hit)
        {
            if (!CanShowTransientFeedback || !target.HeavyRecoil || hit.Action == _contactKickAction ||
                (source.UnitId != _localDamageUnitId && target.UnitId != _localDamageUnitId)) return;
            Vector2 direction = Quaternion.Inverse(DuelViewAngle) * (target.Sphere.position - source.Sphere.position);
            _contactKick = direction.normalized * _battleCamera.orthographicSize * (hit.Critical ? .010f : .0065f);
            _contactKickAt = PresentationTime;
            _contactKickAction = hit.Action;
        }

        private void SeparateNameplates()
        {
            if (_referenceDesign == null || _referenceUnitHuds.Count == 0 || _isBattleMinimized) return;
            Rect screen = CombatScreenRect();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_referenceDesign, screen.min, null, out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_referenceDesign, screen.max, null, out var max);
            Vector2 topLeft = new Vector2(_referenceDesign.rect.xMin, _referenceDesign.rect.yMax);
            var limits = Rect.MinMaxRect(min.x - topLeft.x + 6, min.y - topLeft.y + 6,
                max.x - topLeft.x - 6, max.y - topLeft.y - 6);
            _placedNameplates.Clear();
            if (_target != null && _referenceUnitHuds.TryGetValue(_target, out var locked))
                PlaceNameplate(locked, limits);
            foreach (var entry in _referenceUnitHuds)
                if (entry.Key != _target) PlaceNameplate(entry.Value, limits);
        }

        private void PlaceNameplate(ReferenceUnitHud hud, Rect limits)
        {
            if (hud.Root == null || !hud.Root.gameObject.activeInHierarchy) return;
            var anchor = hud.Root.anchoredPosition;
            float above = hud.StatusHeight + 2f * NumberRowHeight;
            const float below = 2f;
            float width = Mathf.Max(UnitHudWidth, hud.StatusWidth);
            float inset = (width - UnitHudWidth) * .5f;
            var rect = new Rect(anchor.x - inset, anchor.y - below, width, above + below);
            rect.x = Mathf.Clamp(rect.x, limits.xMin, Mathf.Max(limits.xMin, limits.xMax - rect.width));
            rect.y = Mathf.Clamp(rect.y, limits.yMin, Mathf.Max(limits.yMin, limits.yMax - rect.height));
            var best = rect;
            float bestScore = float.PositiveInfinity;
            // 在头顶附近选一个挪动最少、无遮挡的位置。锁定的敌人优先保留原位。
            for (int lane = 0; lane <= _placedNameplates.Count * 2; lane++)
            {
                for (int col = -1; col <= 1; col++)
                {
                    var candidate = rect;
                    candidate.x = Mathf.Clamp(rect.x + col * (UnitHudWidth * .55f), limits.xMin, Mathf.Max(limits.xMin, limits.xMax - rect.width));
                    int row = (lane + 1) / 2 * (lane % 2 == 0 ? -1 : 1);
                    candidate.y = Mathf.Clamp(rect.y + row * (rect.height + 5), limits.yMin,
                        Mathf.Max(limits.yMin, limits.yMax - rect.height));
                    float score = (candidate.position - rect.position).sqrMagnitude;
                    foreach (var used in _placedNameplates)
                        if (used.Overlaps(candidate)) score += 1000000f;
                    if (score < bestScore) { bestScore = score; best = candidate; }
                }
                if (bestScore < 1000000f) break;
            }
            hud.Root.anchoredPosition = new Vector2(best.x + inset, best.y + below);
            _placedNameplates.Add(best);
            // 标签被挪开时，细线仍指向本人的头顶。
            var head = anchor + new Vector2(UnitHudWidth * .5f, -UnitHudHeadOffset);
            var edge = new Vector2(Mathf.Clamp(head.x, best.xMin, best.xMax),
                Mathf.Clamp(head.y, best.yMin, best.yMax));
            if (hud.StatusHeight <= 0f || (head - edge).sqrMagnitude < 100f)
            {
                if (hud.Leader != null) hud.Leader.gameObject.SetActive(false);
                return;
            }
            if (hud.Leader == null)
            {
                hud.Leader = HudBlock(hud.Root, "Leader", 0, 0, 0, 2f, new Color(.94f, .88f, .69f, .7f)).rectTransform;
                hud.Leader.pivot = new Vector2(0, .5f);
                hud.Leader.SetAsFirstSibling();
            }
            hud.Leader.gameObject.SetActive(true);
            var direction = head - edge;
            hud.Leader.anchoredPosition = edge - hud.Root.anchoredPosition;
            hud.Leader.sizeDelta = new Vector2(direction.magnitude, 2f);
            hud.Leader.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        private void CreateGroundShadow(UnitVisual unit)
        {
            if (_groundShadow == null)
            {
                const int size = 64;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + .5f) * 2f / size - 1f;
                        float dy = (y + .5f) * 2f / size - 1f;
                        float density = Mathf.Clamp01(1f - dx * dx - dy * dy);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, density * density);
                    }
                _shadowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                _shadowTexture.wrapMode = TextureWrapMode.Clamp;
                _shadowTexture.SetPixels32(pixels);
                _shadowTexture.Apply(false, true);
                _groundShadow = Sprite.Create(_shadowTexture, new Rect(0, 0, size, size), new Vector2(.5f, .5f),
                    size, 0, SpriteMeshType.FullRect);
            }
            var shadow = new GameObject("FootShadow").AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(unit.Sphere, false);
            shadow.sprite = _groundShadow;
            shadow.sortingOrder = -80;
            shadow.color = new Color(.055f, .065f, .073f, .65f);
            shadow.transform.localPosition = new Vector3(.045f, .012f, .53f);
            shadow.transform.localScale = new Vector3(.87f, .22f, 1f);
            shadow.transform.localRotation = DuelViewAngle * Quaternion.Euler(0f, 0f, -9f);
            unit.FootShadow = shadow.transform;
            PlaceGroundShadow(unit, true);
        }

        private static Vector3 ShoeContact(UnitVisual unit, Transform toe)
        {
            var ball = unit.Sphere.InverseTransformPoint(toe.position);
            var ankle = unit.Sphere.InverseTransformPoint(toe.parent.position);
            float length = Vector3.Distance(ankle, ball);
            var sole = Vector3.Lerp(ankle, ball, .55f);
            // 在两份 FBX 的蒙皮源网格上量得的趾垫与鞋跟厚度，按实际脚长缩放。
            sole.y = Mathf.Min(ball.y - length * .075f, ankle.y - length * (unit.IsDefender ? .55f : .76f));
            return sole;
        }

        private static void PlaceGroundShadow(UnitVisual unit, bool measureRest = false)
        {
            if (unit.FootShadow == null) return;
            Vector3 depthOffset = Vector3.ProjectOnPlane(DuelViewAngle * (Vector3.forward * .18f), Vector3.up);
            if (unit.LeftToe == null || unit.RightToe == null)
            {
                unit.FootShadow.localPosition = depthOffset;
                return;
            }
            var left = ShoeContact(unit, unit.LeftToe);
            var right = ShoeContact(unit, unit.RightToe);
            float lower = Mathf.Min(left.y, right.y);
            if (measureRest) unit.RestSoleHeight = lower;
            // 重心偏向着地脚。双脚同时腾空时，地影停留在原地面高度。
            float weight = Mathf.Clamp(.5f + (left.y - right.y) / (.16f * CharacterNormalizedHeight), .15f, .85f);
            var sole = Vector3.Lerp(left, right, weight);
            sole.y = Mathf.Min(lower, unit.RestSoleHeight + .012f) - .004f;
            unit.FootShadow.localPosition = sole + depthOffset;
        }

        private void ReleaseBattleEnvironments()
        {
            if (_battleBackground != null) _battleBackground.sprite = null;
            _landscapeBackgroundSprite = _portraitBackgroundSprite = null;
            foreach (var stage in _stageSprites) if (stage != null) Destroy(stage);
            if (_sanctum != null) Destroy(_sanctum);
            if (_trailPortrait != null) Destroy(_trailPortrait);
            if (_trailLandscape != null) Destroy(_trailLandscape);
            if (_groundShadow != null) Destroy(_groundShadow);
            if (_shadowTexture != null) Destroy(_shadowTexture);
        }
    }
}
