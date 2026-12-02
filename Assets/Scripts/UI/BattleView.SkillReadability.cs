using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Effects = XiuXian.Core.BattleStatusPresentationCatalog.SkillEffects;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private enum SkillKind { Unknown, Strike, Area, Heal, Stun, Silence, Dot, Hot, Attribute }

        private sealed class SkillCue
        {
            public GameObject Root;
            public TextMeshPro Label;
            public LineRenderer Progress;
            public SpriteRenderer HandSeal;
            public readonly List<SpriteRenderer> Targets = new();
            public readonly List<UnitVisual> Units = new();
            public ulong Action;
            public float StartedAt, ReleaseAt, ImpactAt, Until;
            public string Text, PreparingText, CancelledText;
            public Color Tint;
            public bool Cancelled;
        }

        private SkillKind ResolveSkillKind(string skillId, int targets)
        {
            Effects effects = BattleStatusPresentationCatalog.GetSkillEffects(skillId);
            if ((effects & Effects.Stun) != 0) return SkillKind.Stun;
            if ((effects & Effects.Silence) != 0) return SkillKind.Silence;
            if ((effects & Effects.Dot) != 0) return SkillKind.Dot;
            if ((effects & Effects.Hot) != 0) return SkillKind.Hot;
            if ((effects & Effects.Heal) != 0) return SkillKind.Heal;
            if ((effects & Effects.Attribute) != 0) return SkillKind.Attribute;
            if ((effects & Effects.Damage) != 0) return targets > 1 ? SkillKind.Area : SkillKind.Strike;
            return SkillKind.Unknown;
        }

        private static string SkillKindLabel(SkillKind kind) => kind switch
        {
            SkillKind.Strike => "单体伤害", SkillKind.Area => "群体伤害", SkillKind.Heal => "治疗",
            SkillKind.Stun => "眩晕", SkillKind.Silence => "沉默", SkillKind.Dot => "持续伤害",
            SkillKind.Hot => "持续治疗", SkillKind.Attribute => "属性变化", _ => "技能"
        };

        private static Color SkillKindColor(SkillKind kind) => kind switch
        {
            SkillKind.Strike or SkillKind.Area => new Color(.74f, .28f, 1f),
            SkillKind.Stun => new Color(1f, .70f, .16f),
            SkillKind.Silence => new Color(.73f, .43f, 1f),
            SkillKind.Dot => new Color(.92f, .36f, .22f),
            SkillKind.Heal or SkillKind.Hot => new Color(.18f, .72f, .47f),
            SkillKind.Attribute => new Color(.35f, .61f, 1f),
            _ => new Color(.15f, .72f, .94f)
        };

        private static SkillKind StatusSkillKind(global::StatusType status) => status switch
        {
            global::StatusType.Stun => SkillKind.Stun, global::StatusType.Silence => SkillKind.Silence,
            global::StatusType.Dot => SkillKind.Dot, global::StatusType.Hot => SkillKind.Hot,
            global::StatusType.AttributeModifier => SkillKind.Attribute, _ => SkillKind.Unknown
        };

        private SkillKind ImpactSkillKind(global::BattleEvent action)
        {
            if (action.Action == 0 || !_unitVisuals.TryGetValue(action.ActorId, out var actor) ||
                actor.SwingAction != action.Action || actor.IsBasicAttack) return SkillKind.Unknown;
            return actor.SweepAttack ? SkillKind.Area : actor.SkillKind;
        }

        private string SkillSummary(string id, int targetCount)
        {
            var kind = ResolveSkillKind(id, targetCount);
            string label = SkillKindLabel(kind);
            var effects = BattleStatusPresentationCatalog.GetSkillEffects(id);
            if ((effects & Effects.Damage) != 0 && kind != SkillKind.Strike && kind != SkillKind.Area)
                label = (targetCount > 1 ? "群伤·" : "伤害·") + label;
            if ((effects & Effects.Heal) != 0 && kind != SkillKind.Heal) label = "治疗·" + label;
            return label;
        }

        private void BeginSkillCue(UnitVisual unit, global::BattleEvent action, List<UnitVisual> targets,
            float impactAt, float endAt)
        {
            unit.SkillKind = ResolveSkillKind(action.SkillId, targets.Count);
            if (action.BasicAttack || !CanShowTransientFeedback) { HideSkillCue(unit); return; }
            var cue = unit.Cue;
            if (cue == null)
            {
                cue = unit.Cue = new SkillCue();
                cue.Root = new GameObject("SkillCue-" + unit.UnitId);
                cue.Root.transform.SetParent(_worldRoot.transform, false);
                var text = new GameObject("SkillCueLabel");
                text.transform.SetParent(cue.Root.transform, false);
                cue.Label = text.AddComponent<TextMeshPro>();
                cue.Label.alignment = TextAlignmentOptions.Center;
                cue.Label.fontSize = 1.5f;
                cue.Label.fontStyle = FontStyles.Bold;
                cue.Label.outlineWidth = .22f;
                cue.Label.outlineColor = new Color(.10f, .15f, .18f, 1f);
                cue.Label.textWrappingMode = TextWrappingModes.NoWrap;
                cue.Label.overflowMode = TextOverflowModes.Overflow;
                cue.Label.sortingOrder = 135;
                if (_uiFont != null) cue.Label.font = _uiFont;
                cue.Progress = CreateBeamLine(cue.Root.transform, "CastProgress", .035f, Color.white);
            }
            if (cue.HandSeal == null && unit.SkillKind is (SkillKind.Strike or SkillKind.Area))
                cue.HandSeal = CreateControlFx(cue.Root.transform, "OffensiveHandSeal", true, .3f, 110);
            cue.Action = action.Action;
            cue.StartedAt = PresentationTime;
            cue.ReleaseAt = unit.AttackReleaseAt;
            cue.ImpactAt = impactAt;
            cue.Until = Mathf.Max(endAt, PresentationTime + .60f);
            cue.Text = SkillSummary(action.SkillId, targets.Count);
            cue.PreparingText = "蓄力·" + cue.Text;
            cue.CancelledText = "中断·" + cue.Text;
            cue.Tint = SkillKindColor(unit.SkillKind);
            cue.Cancelled = false;
            cue.Units.Clear(); cue.Units.AddRange(targets);
            while (cue.Targets.Count < targets.Count)
                cue.Targets.Add(CreateControlFx(cue.Root.transform, "SkillTarget", true, .5f, 89));
            cue.Root.SetActive(true);
            UpdateSkillCue(unit);
        }

        private void UpdateSkillCues()
        {
            foreach (var unit in _unitVisuals.Values) UpdateSkillCue(unit);
        }

        private void UpdateSkillCue(UnitVisual unit)
        {
            var cue = unit.Cue;
            if (cue?.Root == null || !cue.Root.activeSelf) return;
            if (unit.DeathStarted || !CanShowTransientFeedback || PresentationTime >= cue.Until)
            { HideSkillCue(unit); return; }
            float fade = 1f - Mathf.InverseLerp(cue.Until - .16f, cue.Until, PresentationTime);
            bool preparing = PresentationTime < cue.ReleaseAt && !cue.Cancelled;
            cue.Label.text = cue.Cancelled ? cue.CancelledText : preparing ? cue.PreparingText : cue.Text;
            cue.Label.color = new Color(cue.Tint.r, cue.Tint.g, cue.Tint.b, fade);
            // 脚下说明与头顶血量/状态分开，三人同时施法时仍能辨认施法者。
            Vector3 foot = unit.Sphere.position + new Vector3(0f, -.18f, -2.2f);
            cue.Label.transform.position = foot;
            if (cue.HandSeal != null)
            {
                cue.HandSeal.enabled = preparing && unit.SkillKind is (SkillKind.Strike or SkillKind.Area);
                if (cue.HandSeal.enabled)
                {
                    float charge = Mathf.InverseLerp(cue.StartedAt, cue.ReleaseAt, PresentationTime);
                    Transform seal = cue.HandSeal.transform;
                    seal.position = unit.StrikeHand != null ? unit.StrikeHand.position : GetBeamTarget(unit);
                    seal.rotation = _battleCamera.transform.rotation * Quaternion.Euler(0f, 0f, charge * 160f);
                    seal.localScale = Vector3.one * (unit.BaseScale.y * Mathf.Lerp(.18f, .55f, charge));
                    cue.HandSeal.color = Color.Lerp(cue.Tint, Color.white, charge * .45f);
                }
            }
            cue.Progress.enabled = preparing;
            if (preparing)
            {
                float progress = Mathf.InverseLerp(cue.StartedAt, cue.ReleaseAt, PresentationTime);
                cue.Progress.positionCount = 2;
                cue.Progress.SetPosition(0, foot + new Vector3(-.30f, -.13f, 0f));
                cue.Progress.SetPosition(1, foot + new Vector3(-.30f + .60f * progress, -.13f, 0f));
                cue.Progress.startColor = cue.Progress.endColor = cue.Tint;
            }
            for (int i = 0; i < cue.Targets.Count; i++)
            {
                var marker = cue.Targets[i];
                bool visible = !cue.Cancelled && PresentationTime < cue.ImpactAt && i < cue.Units.Count &&
                    !IsTargetActionAborted(cue.Action, unit.UnitId, cue.Units[i].UnitId);
                marker.enabled = visible;
                if (!visible) continue;
                marker.transform.position = cue.Units[i].Sphere.position + new Vector3(0f, .03f, -2.1f);
                marker.transform.localScale = new Vector3(.67f, .20f, 1f) * cue.Units[i].BaseScale.x;
                marker.color = new Color(cue.Tint.r, cue.Tint.g, cue.Tint.b, .38f);
            }
        }

        private void CancelSkillCue(UnitVisual unit, ulong action)
        {
            if (unit?.Cue == null || unit.Cue.Action != action) return;
            unit.Cue.Cancelled = true;
            unit.Cue.Until = PresentationTime + .3f;
            UpdateSkillCue(unit);
        }

        private static void HideSkillCue(UnitVisual unit)
        {
            if (unit?.Cue?.Root != null) unit.Cue.Root.SetActive(false);
        }

        private void ClearSkillCues()
        {
            foreach (var unit in _unitVisuals.Values)
            {
                if (unit.Cue?.Root != null) Destroy(unit.Cue.Root);
                unit.Cue = null;
            }
        }
    }
}
