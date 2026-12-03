using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private const float FanWidth = 426, FanHeight = 430;
        private static readonly Vector2[] FanPositions =
        {
            new(276, 64), new(127, 112), new(12, 235), new(3, 78)
        };
        private static readonly Dictionary<string, Sprite> CommandArt = new();
        private readonly List<(string skill, Image shade, TMP_Text counter, GameObject selected, GameObject seal,
            Sprite disabled)> _roundActions = new();
        private bool _showCombatLog;

        private static Sprite HudArt(string name)
        {
            if (!CommandArt.TryGetValue(name, out var art))
                CommandArt[name] = art = Resources.Load<Sprite>("UI/Battle/Celadon/" + name);
            return art;
        }

        private static (string art, string caption) SkillFace(SkillKind kind) => kind switch
        {
            SkillKind.Strike => ("Slash", "单攻"), SkillKind.Area => ("Gale", "群攻"),
            SkillKind.Heal => ("Lotus", "治疗"), SkillKind.Hot => ("Regrowth", "回春"),
            SkillKind.Stun => ("Thunder", "眩晕"), SkillKind.Silence => ("Seal", "沉默"),
            SkillKind.Dot => ("Flame", "持续伤害"), SkillKind.Attribute => ("Ward", "增益"),
            _ => ("Seal", "技能")
        };

        private static Sprite CarriedIcon(string key) => key switch
        {
            "mirror" => HudArt("Mirror"), "gourd" => HudArt("Gourd"),
            _ => Q.Sprite(key)
        };

        private static Image ArtLayer(Transform parent, string name, Sprite sprite, float x, float y,
            float width, float height)
        {
            var image = HudBlock(parent, name, x, y, width, height, Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.enabled = sprite != null;
            return image;
        }

        private static void SetLabel(TMP_Text text, float x, float y, float width, float height, int size)
        {
            text.rectTransform.anchoredPosition = new Vector2(x, -y);
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = 16;
            text.enableAutoSizing = true;
            text.fontStyle = FontStyles.Normal;
            text.color = new Color32(250, 239, 208, 255);
            text.outlineColor = new Color32(27, 29, 19, 255);
            text.outlineWidth = .18f;
        }

        private static TMP_Text Caption(Transform parent, string name, string value, float x, float y,
            float width, float height, int size)
        {
            var text = Q.Text(parent, name, value, x, y, width, height, size);
            SetLabel(text, x, y, width, height, size);
            return text;
        }

        private static void StyleTool(Button button, string icon, float size)
        {
            // A generous invisible hit area surrounds the smaller visible utility seal.
            button.image.color = Color.clear;
            float diameter = size * .75f, inset = (size - diameter) * .5f;
            var face = ArtLayer(button.transform, "Face", HudArt("ToolMount"), inset, 0, diameter, diameter);
            button.targetGraphic = face;
            if (icon != null)
                ArtLayer(button.transform, "Glyph", HudArt(icon), inset + diameter * .20f, diameter * .19f,
                    diameter * .60f, diameter * .60f);
            var title = button.transform.Find("Label").GetComponent<TMP_Text>();
            SetLabel(title, 0, diameter - 2, size, 28, 21);
            title.transform.SetAsLastSibling();
        }

        private void BuildRoundCommands(float width, float height, float skillOffset)
        {
            var gearSkills = new HashSet<string>();
            var activeGear = new List<BattleCarriedItem>();
            foreach (var item in _control.CarriedItems)
                if (item.SkillId != _control.BasicSkill && _control.ActiveSkills.Contains(item.SkillId)
                    && gearSkills.Add(item.SkillId)) activeGear.Add(item);

            var skills = new List<string>();
            foreach (string skill in _control.ActiveSkills)
                if (skill != _control.BasicSkill && !gearSkills.Contains(skill)) skills.Add(skill);
            ArtLayer(_inputPanel, "CloudCarving", HudArt("Cloud"), width - 344, height - 114, 338, 132);
            var viewport = Q.Rect(_inputPanel, "Skills", width - FanWidth, height - FanHeight, FanWidth, FanHeight);
            int pages = Mathf.Max(1, Mathf.CeilToInt(skills.Count / 4f));
            _skillList = Q.Rect(viewport, "Content", 0, 0, FanWidth, FanHeight * pages);
            if (pages > 1) MakeScrollable(viewport, _skillList, true, skillOffset);

            AddRoundAction(_inputPanel, _control.BasicSkill, "普攻", HudArt("Basic"), null,
                width - 215, height - 201, 207, true);
            for (int i = 0; i < skills.Count; i++)
            {
                string skill = skills[i];
                var kind = ResolveSkillKind(skill, (TargetRule)BattleStatusPresentationCatalog.GetSkillTargetRule(skill)
                    == TargetRule.EnemyAll ? 2 : 1);
                var face = SkillFace(kind);
                var p = FanPositions[i % 4];
                AddRoundAction(_skillList, skill, face.caption, HudArt(face.art), null,
                    p.x, p.y + i / 4 * FanHeight, 111, false);
            }

            if (_control.CarriedItems.Count > 0)
            {
                var row = ItemRow("CarriedItems", "本场携带", 6, width - 24, _control.CarriedItems.Count, 86, 88, true);
                for (int i = 0; i < _control.CarriedItems.Count; i++)
                {
                    var item = _control.CarriedItems[i];
                    float x = i * 86;
                    ArtLayer(row, "Item", CarriedIcon(item.IconKey), x + 13, 0, 60, 57);
                    Caption(row, "Name", item.Name, x, 54, 86, 30, 21);
                }
            }
            if (activeGear.Count == 0) return;
            var rack = ItemRow("EquipmentActions", "御器", height - 342, width - FanWidth - 14,
                activeGear.Count, 147, 152, false);
            for (int i = 0; i < activeGear.Count; i++)
            {
                var item = activeGear[i];
                AddRoundAction(rack, item.SkillId, item.Name, HudArt("RelicMount"), CarriedIcon(item.IconKey),
                    i * 147 + 6, 0, 115, false);
            }
        }

        private RectTransform ItemRow(string name, string heading, float y, float available, int count,
            float pitch, float h, bool inline)
        {
            float inset = inline ? 134 : 0, top = inline ? 0 : 38;
            var group = Q.Rect(_inputPanel, name, 8, y, available, h + top);
            float w = Mathf.Min(available - inset, count * pitch);
            if (inline)
                HudBlock(group, "InventoryShadow", 0, 3, w + inset, h - 2, new Color(.06f,.09f,.07f,.46f));
            else
                HudBlock(group, "ShelfLine", 8, 16, w - 12, 2, new Color(.63f,.55f,.35f,.58f));
            float headingWidth = inline ? 129 : 96;
            ArtLayer(group, "Cartouche", HudArt("Cartouche"), 0, 1, headingWidth, 33);
            Caption(group, "Heading", heading, 5, 1, headingWidth - 10, 32, 22);
            var viewport = Q.Rect(group, "Viewport", inset, top, w, h);
            var content = Q.Rect(viewport, "Items", 0, 0, count * pitch, h);
            if (count * pitch > w) MakeScrollable(viewport, content, false, 0);
            return content;
        }

        private void AddRoundAction(Transform parent, string id, string label, Sprite face, Sprite itemIcon,
            float x, float y, float size, bool basic)
        {
            var button = ReferenceControl(parent, "Attack-" + id, label, x, y, size, size, () =>
            {
                if (!_automatic) { SendAttack(id); return; }
                _rotationStart = id;
                RefreshCommandSelection();
            }, 24);
            button.image.sprite = face;
            button.image.color = Color.white;
            button.image.preserveAspect = true;
            string key = basic ? "Slash" : face != null ? face.name : "Seal";
            Sprite disabled = null;
            if (itemIcon == null && key != "RelicMount")
            {
                button.transition = Selectable.Transition.SpriteSwap;
                disabled = HudArt("CloudGate/Keys/" + key + "Disabled");
                button.spriteState = new SpriteState {
                    pressedSprite = HudArt("CloudGate/Keys/" + key + "Pressed"), disabledSprite = disabled
                };
            }
            if (itemIcon != null)
                ArtLayer(button.transform, "Item", itemIcon, size * .16f, size * .14f, size * .68f, size * .68f);
            var shade = ArtLayer(button.transform, "Cooldown", HudArt("CloudGate/Keys/Cooldown"), 0, 0, size, size);
            shade.type = Image.Type.Filled;
            shade.fillMethod = Image.FillMethod.Radial360;
            shade.fillAmount = 0;
            var counter = Caption(button.transform, "Remaining", "", 0, size * .23f, size, size * .48f, 38);
            GameObject seal = null;
            if (!basic)
            {
                var mark = disabled != null
                    ? ArtLayer(button.transform, "SilenceSeal", HudArt("CloudGate/Keys/" + key + "Sealed"), 0, 0, size, size)
                    : ArtLayer(button.transform, "SilenceSeal", HudArt("CloudGate/Keys/SealSealed"), 0, 0, 42, 42);
                seal = mark.gameObject;
                seal.SetActive(false);
            }
            float tagWidth = Mathf.Min(size + 14, Mathf.Max(basic ? 88 : 70, label.Length * 25 + 18));
            float tagX = (size - tagWidth) * .5f, tagY = size - 7;
            var tag = ArtLayer(button.transform, "CaptionPlate", HudArt("Cartouche"), tagX, tagY, tagWidth, 32);
            tag.preserveAspect = false;
            var title = button.transform.Find("Label").GetComponent<TMP_Text>();
            SetLabel(title, tagX + 3, tagY, tagWidth - 6, 32, basic ? 27 : 22);
            title.transform.SetAsLastSibling();
            var selected = Caption(button.transform, "Selected", "◆", size - 26, 0, 27, 24, 18);
            selected.color = Brass;
            if (basic) _basicActionDetail = Caption(parent, "ActionState", "", x - 3, y + size + 24, size + 6, 24, 18);
            _attackButtons.Add(button);
            _roundActions.Add((id, shade, counter, selected.gameObject, seal, disabled));
        }
    }
}
