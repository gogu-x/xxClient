using System.Linq;
using XiuXian.Config;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Network;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public class CharacterPanel : MonoBehaviour
    {
        public const string SelectedCharacterKey = "SelectedLobbyCharacter";
        public const string PageRootName = "CharacterSelectV4";
        [SerializeField] private RawImage previewImage;
        [SerializeField] private CharacterPreviewStage previewStage;
        [SerializeField] private Button backButton;
        [SerializeField] private TMP_Text placeholderInfoText;
        private GameObject page, selectionDialog;
        private Image hero;
        private TMP_Text roleName, roleTitle, confirmText;
        private TMP_Text attributeState;
        private Button refreshAttributesButton;
        private TMP_Text[] attributeValues;
        private XiuXian.Config.Rows.BattleAttributeDisplayCfgRow[] attributes;
        private TMP_Text[] choices;
        private Image[] choiceFrames;
        private int selected;

        private void Awake() { BuildPage(); }
        private void OnEnable()
        {
            CombatStatsService.Changed -= RefreshAttributeDisplay;
            CombatStatsService.Invalidated -= OnAttributesInvalidated;
            CombatStatsService.Changed += RefreshAttributeDisplay;
            CombatStatsService.Invalidated += OnAttributesInvalidated;
            if (previewStage != null) previewStage.SetActiveStage(false);
            if (previewImage != null) previewImage.gameObject.SetActive(false);
            if (placeholderInfoText != null) placeholderInfoText.gameObject.SetActive(false);
            EnsurePageReferences();
            page.SetActive(true);
            selectionDialog.SetActive(false);
            Select(PlayerPrefs.GetInt(SelectedCharacterKey, 0));
            ShowAttributes();
        }
        private void OnDisable()
        {
            CombatStatsService.Changed -= RefreshAttributeDisplay;
            CombatStatsService.Invalidated -= OnAttributesInvalidated;
            if (previewStage != null) previewStage.SetActiveStage(false);
        }

        public void HideAttributes() { if (page != null) page.SetActive(false); }

        public void ShowAttributes()
        {
            if (!isActiveAndEnabled) return;
            EnsurePageReferences();
            page.SetActive(true);
            RefreshAttributeDisplay();
            RefreshAttributes();
        }

        private void RefreshAttributes()
        {
            if (Application.isPlaying && isActiveAndEnabled && page != null && page.activeInHierarchy)
                CombatStatsService.RequestRefresh();
        }

        private void OnAttributesInvalidated() { RefreshAttributes(); }

        private bool HasPageReferences()
        {
            if (page == null || hero == null || selectionDialog == null || roleName == null ||
                roleTitle == null || confirmText == null || attributeState == null || refreshAttributesButton == null)
                return false;
            if (attributeValues == null || choices == null || choiceFrames == null) return false;
            foreach (var value in attributeValues) if (value == null) return false;
            for (int i = 0; i < choices.Length; i++)
                if (choices[i] == null || choiceFrames[i] == null) return false;
            return true;
        }

        private void EnsurePageReferences()
        {
            if (HasPageReferences()) return;
            // Hot reload can retain page/hero while resetting readonly arrays of UI references.
            bool wasVisible = page != null && page.activeSelf;
            BuildPage();
            page.SetActive(wasVisible);
        }

        private void RefreshAttributeDisplay()
        {
            var stats = CombatStatsService.Data;
            for (int i = 0; i < attributeValues.Length; i++)
            {
                if (attributeValues[i] == null) continue;
                long? value = attributes[i].CfgID switch {
                    1 => stats?.MaxHp, 2 => stats?.Attack, 3 => stats?.Defense, 4 => stats?.Speed, _ => null };
                attributeValues[i].text = value?.ToString("N0") ?? "—";
                attributeValues[i].color = value == null ? Q.Muted : Q.Ink;
            }
            if (attributeState != null) attributeState.text = CombatStatsService.Status;
            if (refreshAttributesButton != null) refreshAttributesButton.interactable = !CombatStatsService.IsPending;
        }

        private void BuildPage()
        {
            foreach (string name in new[] { PageRootName, "CharacterSelectV2", "CharacterSelectV3", "SkinWardrobeV1", "TitleText", "InfoCard" })
            {
                var child = transform.Find(name);
                if (child != null) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            }
            var d = Q.Page(transform, PageRootName, "角色", Back, out page);
            Q.Tab(d, "CharacterTab", "属性", 100, 140, 247, true, () => { });
            Q.Tab(d, "EquipmentTab", "装备", 347, 140, 247, false, OpenEquipment);
            Q.Tab(d, "TalentTab", "天赋", 594, 140, 247, false, OpenTalents);
            Q.Divider(d, 55, 215, 831);

            const float summaryHeight = 487f;
            float summaryBottom = Q.BackFooterHeight + 16f;
            var portrait = Q.Rect(d, "CharacterPortraitArea", 0, 215, 941, 802);
            Q.StretchHeight(portrait, 215, summaryBottom + summaryHeight + 16);
            var scene = Q.Art(portrait, "character-scene", 0, 0, 941, 802);
            scene.color = new Color(1, 1, 1, .68f);
            Q.StretchHeight(scene.rectTransform, 0, 0);
            hero = Q.Art(portrait, "hero-character", 165, 0, 611, 752, true);
            Q.StretchHeight(hero.rectTransform, 0, 50);
            string[] equipment = { "sword", "crown", "robe", "jade_pendant", "bracers", "boots" };
            int[] equipmentSlots = { 1, 2, 3, 5, 4, 6 };
            for (int i = 0; i < equipment.Length; i++)
            {
                int slotId = equipmentSlots[i];
                float x = i % 2 == 0 ? 55 : 726;
                float rowAnchor = .82f - (i / 2) * .29f;
                var slot = Q.Button(portrait, "EquipmentShortcut" + i, "", x, 0, 160, 160,
                    () => (GetComponent<RoleEquipmentPanel>() ?? gameObject.AddComponent<RoleEquipmentPanel>()).OpenSlot(slotId), "equipment_slot");
                var slotRect = (RectTransform)slot.transform;
                slotRect.anchorMin = slotRect.anchorMax = new Vector2(0, rowAnchor);
                slotRect.pivot = new Vector2(0, .5f);
                slotRect.anchoredPosition = new Vector2(x, 0);
                Q.Icon(slot.transform, equipment[i], 25, 22, 110, 116);
            }
            var summary = Q.Rect(d, "CharacterSummary", 0, 0, 941, summaryHeight);
            Q.PinBottom(summary, summaryBottom);
            roleName = Q.Text(summary, "RoleName", "", 220, 0, 501, 49, 34);
            roleTitle = Q.Text(summary, "RoleTitle", "", 190, 48, 561, 34, 23, Q.Muted);
            Q.Button(summary, "ChangeAppearance", Q.Labels.ChangeAppearance, 716, 2, 170, 55,
                () => selectionDialog.SetActive(true), null, 24);

            CompactInfoCard.Create(summary, "AttributeCard", 55, 104, 831, 258);
            Q.Text(summary, "AttributesTitle", "角色属性", 85, 124, 250, 44, 32, Q.Ink, TextAlignmentOptions.Left);
            Q.Divider(summary, 85, 178, 771);
            attributes = GameConfig.BattleAttributeDisplayCfg.Rows.OrderBy(row => row.Sort).ToArray();
            attributeValues = new TMP_Text[attributes.Length];
            for (int i = 0; i < attributes.Length; i++)
            {
                float x = 90 + (i % 2) * 402;
                float y = 196 + (i / 2) * 72;
                Q.Icon(summary, attributes[i].IconKey, x, y + 5, 32, 32);
                Q.Text(summary, "AttributeName" + i, attributes[i].CharacterLabel, x + 49, y, 160, 44, 28, Q.Ink, TextAlignmentOptions.Left);
                attributeValues[i] = Q.Text(summary, "AttributeValue" + i, "—", x + 222, y, 140, 44, 29, Q.Muted, TextAlignmentOptions.Right);
            }
            attributeState = Q.Text(summary, "AttributeState", "角色属性待同步", 335, 127, 400, 38, 21, Q.Muted, TextAlignmentOptions.Right);
            refreshAttributesButton = Q.Button(summary, "RefreshAttributes", Q.Labels.Refresh, 750, 124, 105, 44,
                RefreshAttributes, "button_secondary", 23);
            Q.Button(summary, "ViewEquipment", "查看装备", 80, 404, 376, 83, OpenEquipment);
            Q.Button(summary, "ViewTalents", "天赋", 485, 404, 376, 83, OpenTalents, "button_secondary");
            BuildSelectionDialog();
        }

        private void BuildSelectionDialog()
        {
            var appearances = GameConfig.CharacterAppearanceCfg.Rows;
            choices = new TMP_Text[appearances.Count];
            choiceFrames = new Image[appearances.Count];
            var r = Q.Rect(page.transform, "AppearanceSelection", 0, 0, 0, 0);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            selectionDialog = r.gameObject;
            r.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.18f, 0.16f, .56f);
            var d = Q.Design(r);
            CompactInfoCard.Create(d, "AppearancePanel", 70, 485, 801, 660);
            Q.Text(d, "AppearanceTitle", "选择展示形象", 170, 515, 601, 58, 38);
            Q.Text(d, "AppearanceScope", "仅保存本机展示形象", 170, 582, 601, 38, 25, Q.Muted);
            for (int i = 0; i < appearances.Count; i++)
            {
                int index = appearances[i].CfgID;
                float x = 130 + 365 * i;
                var card = Q.Button(d, "Choice" + i, "", x, 640, 315, 292, () => Select(index), "equipment_slot");
                choiceFrames[i] = card.GetComponent<Image>();
                Q.Icon(card.transform, appearances[i].Figure, 55, 17, 205, 195);
                Q.Text(card.transform, "Name", appearances[i].Name, 15, 213, 285, 40, 28);
                choices[i] = Q.Text(card.transform, "ChoiceState", "", 15, 254, 285, 32, 23, Q.Jade);
            }
            var confirm = Q.Button(d, "ConfirmAppearance", "选定角色", 130, 1005, 315, 84, Confirm);
            confirmText = confirm.GetComponentInChildren<TMP_Text>();
            Q.Button(d, "CancelAppearance", "取消", 495, 1005, 315, 84, () =>
            {
                Select(PlayerPrefs.GetInt(SelectedCharacterKey, 0));
                selectionDialog.SetActive(false);
            }, "button_secondary");
            selectionDialog.SetActive(false);
        }

        private void Select(int index)
        {
            EnsurePageReferences();
            selected = index;
            hero.sprite = Q.Sprite(GameConfig.CharacterAppearanceCfg.Get(index).Figure);
            hero.color = hero.sprite != null ? Color.white : Color.clear;
            roleName.text = GameConfig.CharacterAppearanceCfg.Get(index).Name;
            roleTitle.text = hero.sprite == null ? "形象资源待载入" : (GameConfig.CharacterAppearanceCfg.Get(index).Title);
            int saved = PlayerPrefs.GetInt(SelectedCharacterKey, 0);
            for (int i = 0; i < choices.Length; i++)
            {
                choices[i].text = GameConfig.CharacterAppearanceCfg.Rows[i].CfgID == index ? (index == saved ? "当前形象" : "预览") : "选择";
                choiceFrames[i].sprite = Q.Sprite(GameConfig.CharacterAppearanceCfg.Rows[i].CfgID == index ? "equipment_slot_selected" : "equipment_slot");
            }
            confirmText.text = "选定角色";
        }
        private void Confirm()
        {
            PlayerPrefs.SetInt(SelectedCharacterKey, selected); PlayerPrefs.Save();
            selectionDialog.SetActive(false); Select(selected);
        }
        private void Back() { UIManager.Instance.Show(UIScreen.Main); }
        private void OpenEquipment() { (GetComponent<RoleEquipmentPanel>() ?? gameObject.AddComponent<RoleEquipmentPanel>()).Open(); }
        private void OpenTalents() { (GetComponent<RoleTalentPanel>() ?? gameObject.AddComponent<RoleTalentPanel>()).Open(); }

    }
}
