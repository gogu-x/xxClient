using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private RectTransform _referenceDesign;
        private RectTransform _hudFrame, _exitControl, _logPlate;
        private static readonly Color InkPanel = new(.07f, .12f, .14f, .94f);
        private static readonly Color InkButton = new(.14f, .21f, .22f, 1f);
        private static readonly Color Ivory = new(.98f, .94f, .82f, 1f);
        private static readonly Color Brass = new(.87f, .70f, .43f, 1f);
        private static readonly Color AllyJade = new(.40f, .84f, .72f, 1f);
        private static readonly Color EnemyRed = new(.96f, .46f, .33f, 1f);
        private const float UnitHudWidth = 132f;
        private const float UnitHudHeadOffset = 5f;
        private readonly Dictionary<string, ReferenceUnitHud> _referenceUnitHuds = new();
        private readonly Queue<string> _referenceLog = new();
        private float _presentationTime;
        private const float PresentationSpeed = .8f;
        private static float CombatFrameDelta(float realDelta) => Mathf.Clamp(realDelta, 0f, .05f) * PresentationSpeed;
        // 恢复固定战斗节奏；动作适配服务端窗口，不由片段长度拖慢全场。
        // 仅防止暂停恢复/加载卡顿在一帧内跳过整段出手。
        private float PresentationDelta => CombatFrameDelta(Time.unscaledDeltaTime);
        private float PresentationTime => _presentationTime;
        private Vector2 _referenceViewport;
        private Vector3 _referenceScale;
        private Vector2 _referencePosition;
        private Matrix4x4 _arenaToWorld = Matrix4x4.identity;
        private readonly List<UnitVisual> _portraitNeighbors = new();

        private sealed class ReferenceUnitHud
        {
            public RectTransform Root;
            public RectTransform Leader;
            public bool Selected;
            public RectTransform PortraitHitArea;
            public RectTransform StatusRoot;
            public readonly StatusBadge[] Badges = new StatusBadge[6];
            public float StatusWidth, StatusHeight;
        }

        private void Update()
        {
            _presentationTime += PresentationDelta;
            UpdateHeroDamageOverlay();
            UpdateBattleInput();
        }

        private IEnumerator PresentationWait(float duration)
        {
            float until = PresentationTime + Mathf.Max(0f, duration);
            while (PresentationTime < until) yield return null;
        }

        private void BuildReferenceUi()
        {
            _referenceDesign = Q.Rect(transform, "BattleInkPresentation", 0, 0, 941, 1672);
            _referenceDesign.anchorMin = _referenceDesign.anchorMax = _referenceDesign.pivot = new Vector2(.5f, .5f);
            _referenceDesign.anchoredPosition = Vector2.zero;
            _hudFrame = Q.Rect(_referenceDesign, "BattleHudFrame", 0, 0, 941, 1672);
            _hudFrame.anchorMin = _hudFrame.anchorMax = _hudFrame.pivot = new Vector2(.5f, .5f);
            var back = Q.BackButton(_hudFrame, "ExitBattle", 0, 0, ReturnToLobby);
            _exitControl = (RectTransform)back.transform;
            var log = HudBlock(_hudFrame, "BattleLogPaper", 0, 0, 500, 86, new Color(.07f, .12f, .14f, .85f));
            log.raycastTarget = true;
            _logPlate = log.rectTransform;
            HudBlock(_logPlate, "Edge", 0, 10, 3, 66, Brass);
            _battleStatusText = Q.Text(_logPlate, "BattleLog", "等待服务器战斗数据", 16, 5, 468, 76,
                24, Ivory, TextAlignmentOptions.MidlineLeft);
            _battleStatusText.richText = true;
            _battleStatusText.enableWordWrapping = false;
            _battleStatusText.overflowMode = TextOverflowModes.Ellipsis;
            UpdateBattleDesignLayout();
        }

        private static Image HudBlock(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Q.Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void StretchAcross(RectTransform rect, float left, float right)
        {
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.offsetMin = new Vector2(left, rect.offsetMin.y);
            rect.offsetMax = new Vector2(-right, rect.offsetMax.y);
        }

        private static Button ReferenceControl(Transform parent, string name, string label,
            float x, float y, float w, float h, UnityEngine.Events.UnityAction action, int size)
        {
            var button = Q.Button(parent, name, label, x, y, w, h, action, null, size);
            button.image.color = InkButton;
            var text = button.GetComponentInChildren<TMP_Text>(true);
            text.color = Ivory;
            return button;
        }

        private static string EscapeUi(string value) => (value ?? "").Replace("<", "‹").Replace(">", "›");

        private void AppendReferenceLog(string text)
        {
            _referenceLog.Enqueue(text);
            while (_referenceLog.Count > 2) _referenceLog.Dequeue();
            if (_battleStatusText != null) _battleStatusText.text = string.Join("\n", _referenceLog);
        }

        private string ReferenceUnitName(string id)
        {
            if (id != null && _unitVisuals.TryGetValue(id, out var unit))
            {
                var team = unit.IsDefender ? _defenders : _attackers;
                if (_onTrail && _trailSite >= 0 && unit.IsDefender && team.Count > 0 && team[0] == unit)
                    return Bosses[_trailSite].Name;
                return (unit.IsDefender ? "敌方" : "我方") + (team.IndexOf(unit) + 1);
            }
            return EscapeUi(id);
        }

        private void RecordReferenceEvent(global::BattleEvent e)
        {
            string timestamp = "[" + BattleClockLabel(e.ElapsedMs) + "] ";
            string actor = ReferenceUnitName(e.ActorId), target = ReferenceUnitName(e.TargetId);
            if (e.Type == global::BattleEventType.SkillUsed)
            {
                string scope = e.TargetIds.Count > 1 ? " · " + e.TargetIds.Count + "个目标" : "";
                AppendReferenceLog(timestamp + actor + (e.BasicAttack
                    ? "施展<color=#F1CE8D>普攻</color>" : "施放<color=#8FE1C8>" +
                        EscapeUi(SkillSummary(e.SkillId, System.Math.Max(1, e.TargetIds.Count))) + "</color>") + scope);
            }
            else if (e.Type == global::BattleEventType.Damage)
                AppendReferenceLog(timestamp + target + "受到 <color=#FFA28B>" + System.Math.Max(0L, e.HpBefore - e.HpAfter) + "</color> 伤害");
            else if (e.Type == global::BattleEventType.Heal)
                AppendReferenceLog(timestamp + target + "恢复 <color=#8FE1C8>" + System.Math.Max(0L, e.HpAfter - e.HpBefore) + "</color> 气血");
        }

        private void ClearReferenceUnits()
        {
            // 脚本热重载会清空字典，已挂在画布上的单位标签仍需在开战时移除。
            if (_referenceDesign != null)
            {
                foreach (Transform child in _referenceDesign)
                {
                    if (!child.name.StartsWith("UnitHud-", System.StringComparison.Ordinal)) continue;
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
            }
            _referenceUnitHuds.Clear();
            _referenceLog.Clear();
            _portraitNeighbors.Clear();
        }

        private void CreateReferenceUnitHud(UnitVisual unit)
        {
            if (_referenceDesign == null || _referenceUnitHuds.ContainsKey(unit.UnitId)) return;
            var root = Q.Rect(_referenceDesign, "UnitHud-" + unit.UnitId, 0, 0, UnitHudWidth, 48);
            root.SetSiblingIndex(_hudFrame.GetSiblingIndex());
            var portrait = Q.Rect(_referenceDesign, "UnitHud-Portrait-" + unit.UnitId, 0, 0, 1, 1);
            portrait.SetSiblingIndex(root.GetSiblingIndex());
            portrait.anchorMin = portrait.anchorMax = portrait.pivot = new Vector2(.5f, .5f);
            var portraitImage = portrait.gameObject.AddComponent<Image>();
            portraitImage.color = Color.clear;
            var portraitButton = portrait.gameObject.AddComponent<Button>();
            portraitButton.targetGraphic = portraitImage;
            portraitButton.transition = Selectable.Transition.None;
            portraitButton.onClick.AddListener(() => SelectTarget(unit.UnitId));
            var statusRoot = Q.Rect(root, "StatusBadges", 0, 0, UnitHudWidth, 0);
            statusRoot.gameObject.SetActive(false);
            if (unit.CultivationSeal != null) unit.CultivationSeal.gameObject.SetActive(false);
            _referenceUnitHuds[unit.UnitId] = new ReferenceUnitHud
            {
                Root = root, PortraitHitArea = portrait,
                StatusRoot = statusRoot
            };
        }

        private void RefreshReferenceHealth()
        {
            foreach (var pair in _referenceUnitHuds)
            {
                if (!_unitVisuals.TryGetValue(pair.Key, out var unit) || unit.Sphere == null) continue;
                var hud = pair.Value;
                bool canSelect = _control != null && unit.IsDefender && !unit.DeathStarted && !IsUnitDefeated(pair.Key);
                var hitArea = hud.PortraitHitArea;
                hitArea.gameObject.SetActive(canSelect && unit.Sphere.gameObject.activeInHierarchy);
                if (hitArea.gameObject.activeSelf && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _referenceDesign, _battleCamera.WorldToScreenPoint(unit.Body.position), null, out var center))
                {
                    hitArea.anchoredPosition = center;
                    float diameter = unit.BaseScale.y * CharacterNormalizedHeight * _battleCamera.pixelHeight /
                        (2f * _battleCamera.orthographicSize * _referenceDesign.lossyScale.y);
                    hitArea.sizeDelta = Vector2.one * diameter;
                }
                bool selected = canSelect && _target == pair.Key;
                if (selected != hud.Selected)
                {
                    hud.Selected = selected;
                    unit.Illustration.sharedMaterial.SetFloat("_Selected", selected ? 1f : 0f);
                }
                hud.Root.gameObject.SetActive(!unit.DeathStarted && unit.Sphere.gameObject.activeInHierarchy);
                if (!unit.DeathStarted && RectTransformUtility.ScreenPointToLocalPointInRectangle(_referenceDesign,
                    _battleCamera.WorldToScreenPoint(UnitHeadPosition(unit)), null, out var local))
                    hud.Root.anchoredPosition = new Vector2(local.x + _referenceDesign.rect.width * .5f - UnitHudWidth * .5f,
                        local.y - _referenceDesign.rect.height * .5f + UnitHudHeadOffset);
                RefreshUnitControlHud(unit, hud);
            }
        }

        private Vector3 ReferenceWorld(float x, float y)
        {
            Vector3 screen = RectTransformUtility.WorldToScreenPoint(null,
                _referenceDesign.TransformPoint(new Vector3(x - _referenceDesign.rect.width * .5f,
                    _referenceDesign.rect.height * .5f - y, 0)));
            // Layout uses the neutral lens. The framing camera can move without moving the fighters.
            var viewport = _battleCamera.ScreenToViewportPoint(screen);
            Vector3 projected = DuelViewAngle * new Vector3((viewport.x - .5f) * NeutralCameraSize * 2f * _battleCamera.aspect,
                (viewport.y - .5f) * NeutralCameraSize * 2f, 0f);
            // 远排在石板上也有实际纵深。用中立镜头求交，镜头推进不会把角色一起拉走。
            return ProjectToArenaFloor(projected);
        }

        private static Vector3 ProjectToArenaFloor(Vector3 offset)
        {
            var normal = new Vector3(0f, -.42f, 1f);
            var forward = DuelViewAngle * Vector3.forward;
            return offset - forward * (Vector3.Dot(offset, normal) / Vector3.Dot(forward, normal));
        }

        private void LayoutReferenceFormation()
        {
            if (_referenceDesign == null || _battleCamera == null) return;
            float centerX = _referenceDesign.rect.width * .5f;
            float entryY = _wideBattleLayout ? 655f : 1240f;
            Vector3 origin = ReferenceWorld(centerX, entryY);
            Vector3 right = ReferenceWorld(centerX + _referenceDesign.rect.width * (_wideBattleLayout ? .275f : .225f), entryY) - origin;
            Vector3 forward = ReferenceWorld(centerX, _wideBattleLayout ? 558f : 950f) - origin;
            var arena = Matrix4x4.identity;
            arena.SetColumn(0, right);
            arena.SetColumn(1, forward);
            arena.SetColumn(2, _battleCamera.transform.forward);
            arena.SetColumn(3, new Vector4(origin.x, origin.y, origin.z, 1f));
            if (Mathf.Abs(arena.determinant) < 1e-8f) return;
            if (arena != _arenaToWorld)
            {
                // 保留场内的相对位置。横竖屏切换时连同交锋中的双方一起映射。
                var remap = arena * _arenaToWorld.inverse;
                foreach (var id in _referenceUnitHuds.Keys)
                    if (_unitVisuals.TryGetValue(id, out var existing))
                        existing.Sphere.position = remap.MultiplyPoint3x4(existing.Sphere.position);
                _arenaToWorld = arena;
            }
            LayoutReferenceTeam(_defenders, true);
            LayoutReferenceTeam(_attackers, false);
        }

        private void LayoutReferenceTeam(List<UnitVisual> units, bool enemy)
        {
            int rows = Mathf.CeilToInt(units.Count / 3f);
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                int lane = i % 3;
                int row = i / 3;
                float lateral = lane == 0 ? 0f : lane == 1 ? -1f : 1f;
                float side = enemy ? 1f : -1f;
                float width = _referenceDesign.rect.width;
                float x, y;
                if (_wideBattleLayout)
                {
                    x = width * (.5f + side * (.20f + row * .055f));
                    y = (enemy ? 515f : 610f) + lateral * 158f;
                }
                else
                {
                    x = width * (.5f + side * .055f + lateral * .25f);
                    y = (enemy ? 815f : 1175f) + side * (lateral * 32f - row * 136f);
                }
                float modelHeight = Mathf.Min(units.Count == 1 ? 155f : 118f, width * .19f);
                modelHeight /= Mathf.Sqrt(Mathf.Max(1, rows));
                Vector3 home = ReferenceWorld(x, y);
                float height = Vector3.Dot(ReferenceWorld(x, y - modelHeight) - home, _battleCamera.transform.up) /
                    Vector3.Dot(_battleCamera.transform.up, Vector3.up);
                if (_onTrail && _trailSite >= 0 && enemy && i == 0)
                    height *= 1.14f;
                unit.Home = home;
                unit.FormationOrder = i * 2 + (enemy ? 1 : 0);
                if (!_referenceUnitHuds.ContainsKey(unit.UnitId)) unit.Sphere.position = home;
                if (enemy && units.Count == 1) height *= Mathf.Clamp(unit.SoloScale, .9f, 1.18f);
                unit.BaseScale = Vector3.one * (height / CharacterNormalizedHeight);
                unit.Sphere.localScale = unit.BaseScale;
                unit.Sphere.localRotation = unit.Illustration != null ? DuelViewAngle : Quaternion.identity;
                UpdateInkCharacterSprite(unit);
                CreateReferenceUnitHud(unit);
                if (_referenceUnitHuds.TryGetValue(unit.UnitId, out var hud))
                {
                    hud.Root.localScale = Vector3.one;
                }
            }
        }

        private Vector3 ClearCrowdedApproach(UnitVisual unit, UnitVisual target, Vector3 position,
            float reach, float height, float delta, Vector3 step)
        {
            // 正在对打的两人优先站稳，后来切入围攻的人沿目标的另一侧落脚。
            bool dueling = target.MeleeTarget == unit;
            _portraitNeighbors.Clear();
            foreach (var other in _unitVisuals.Values)
            {
                if (other == unit || other == target || other.DeathStarted || IsUnitDefeated(other.UnitId)) continue;
                bool otherDueling = other.MeleeTarget != null && other.MeleeTarget.MeleeTarget == other;
                if (otherDueling == dueling ? other.FormationOrder < unit.FormationOrder : otherDueling)
                    _portraitNeighbors.Add(other);
            }
            float overlap = PortraitOverlap(position, height);
            bool closing = !dueling && Vector3.Distance(position, target.Sphere.position) > reach * StrikingDistanceFactor;
            if (overlap < .001f && !closing) return step;

            float best = float.PositiveInfinity;
            var destination = position;
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8f;
                var direction = ProjectToArenaFloor(DuelViewAngle * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)));
                var slot = target.Sphere.position + direction.normalized * reach;
                float blocked = PortraitOverlap(slot, height);
                if (!closing && blocked >= overlap) continue;
                float score = blocked * 9f + Vector3.Distance(slot, position) / reach * .13f;
                if (score >= best) continue;
                best = score;
                destination = slot;
            }
            return destination == position ? step : Vector3.ClampMagnitude(destination - position, height * delta * 1.35f);
        }

        private float PortraitOverlap(Vector3 position, float height)
        {
            float overlap = 0f;
            foreach (var neighbor in _portraitNeighbors)
            {
                var gap = position - neighbor.Sphere.position;
                // 同样的脚底距离，纵向排列比横向更容易遮住身体。
                gap.y *= .78f;
                float clearance = (height + neighbor.BaseScale.y * CharacterNormalizedHeight) * .22f;
                float depth = Mathf.Max(0f, 1f - gap.magnitude / Mathf.Max(.001f, clearance));
                overlap += depth * depth;
            }
            return overlap;
        }

        private void RefreshReferenceViewport()
        {
            if (_referenceDesign == null || _battleCamera == null) return;
            var viewport = new Vector2(Screen.width, Screen.height);
            if (viewport == _referenceViewport && _referenceScale == _referenceDesign.lossyScale &&
                _referencePosition == _referenceDesign.anchoredPosition) return;
            _referenceViewport = viewport;
            _referenceScale = _referenceDesign.lossyScale;
            _referencePosition = _referenceDesign.anchoredPosition;
            FitBattleBackground();
            LayoutReferenceFormation();
        }
    }
}
