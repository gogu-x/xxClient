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
        private Image hero, appearanceFigure;
        private TMP_Text roleName, roleTitle, confirmText;
        private TMP_Text attributeState;
        private RectTransform attributesGroup;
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
            if (page == null || hero == null || appearanceFigure == null || selectionDialog == null || roleName == null ||
                roleTitle == null || confirmText == null || attributeState == null || attributesGroup == null)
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
            if (attributesGroup == null) return;
            attributesGroup.gameObject.SetActive(stats != null);
            if (stats == null) return;
            for (int i = 0; i < attributeValues.Length; i++)
            {
                if (attributeValues[i] == null) continue;
                long? value = attributes[i].CfgID switch {
                    1 => stats?.MaxHp, 2 => stats?.Attack, 3 => stats?.Defense, 4 => stats?.Speed, _ => null };
                attributeValues[i].text = value?.ToString("N0") ?? "—";
                attributeValues[i].color = Q.Ink;
            }
            if (attributeState != null) attributeState.text = CombatStatsService.Status;
        }

        private void BuildPage()
        {
            foreach (string name in new[] { PageRootName, "CharacterSelectV2", "CharacterSelectV3", "SkinWardrobeV1", "TitleText", "InfoCard" })
            {
                var child = transform.Find(name);
                if (child != null) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            }
            var d = Q.Page(transform, PageRootName, "角色", Back, out page, Q.MistBackground, showHeader:false);
            hero = Q.SceneHeading(d, "scene-sage", "角色属性", Back, 810);
            const float tabWidth = 200;
            float firstTab = (Q.Width - tabWidth * 4) / 2;
            Q.Tab(d, "CharacterTab", "属性", firstTab, 822, tabWidth, true, () => { });
            Q.Tab(d, "EquipmentTab", "装备", firstTab + tabWidth, 822, tabWidth, false, OpenEquipment);
            Q.Tab(d, "TalentTab", "天赋", firstTab + tabWidth * 2, 822, tabWidth, false, OpenTalents);
            Q.Tab(d, "SoulJadeTab", "魂玉", firstTab + tabWidth * 3, 822, tabWidth, false, OpenSoulJade);

            const float summaryHeight = 350f;
            var summary = Q.Rect(d, "CharacterSummary", 55, 930, 831, summaryHeight);
            roleName = Q.Text(summary, "RoleName", "", 0, 0, 585, 52, 39, Q.Ink, TextAlignmentOptions.MidlineLeft);
            roleTitle = Q.Text(summary, "RoleTitle", "", 0, 58, 585, 38, 25, Q.Muted, TextAlignmentOptions.MidlineLeft);
            Q.Button(summary, "ChangeAppearance", Q.Labels.ChangeAppearance, 639, 10, 192, 64,
                () => selectionDialog.SetActive(true), null, 24);

            attributesGroup = Q.Rect(summary, "AttributeStats", 0, 0, 831, summaryHeight);
            Q.Text(attributesGroup, "AttributesTitle", "角色属性", 0, 136, 250, 44, 32, Q.Ink, TextAlignmentOptions.Left);
            Q.Divider(attributesGroup, 0, 189, 831);
            attributes = GameConfig.BattleAttributeDisplayCfg.Rows.OrderBy(row => row.Sort).ToArray();
            attributeValues = new TMP_Text[attributes.Length];
            for (int i = 0; i < attributes.Length; i++)
            {
                float x = (i % 2) * 443;
                float y = 210 + (i / 2) * 62;
                Q.Icon(attributesGroup, attributes[i].IconKey, x, y + 5, 32, 32);
                Q.Text(attributesGroup, "AttributeName" + i, attributes[i].CharacterLabel, x + 49, y, 160, 44, 28, Q.Ink, TextAlignmentOptions.Left);
                attributeValues[i] = Q.Text(attributesGroup, "AttributeValue" + i, "—", x + 172, y, 216, 44, 29, Q.Muted, TextAlignmentOptions.Right);
            }
            attributeState = Q.Text(attributesGroup, "AttributeState", "角色属性待同步", 277, 136, 554, 44, 21, Q.Muted, TextAlignmentOptions.Right);
            BuildSelectionDialog();
        }

        private void BuildSelectionDialog()
        {
            var appearances = GameConfig.CharacterAppearanceCfg.Rows;
            choices = new TMP_Text[appearances.Count];
            choiceFrames = new Image[appearances.Count];
            var d = Q.Page(page.transform, "AppearanceSelection", "角色形象", CancelAppearance, out selectionDialog, Q.MistBackground, showHeader:false);
            var scene = Q.SceneHeading(d, "scene-gate", "角色形象", CancelAppearance, 878);
            appearanceFigure = Q.Icon(scene.transform.parent, "hero-character", 250, 34, 441, 764);
            appearanceFigure.transform.SetSiblingIndex(1);
            Q.Text(d, "AppearanceTitle", "选择展示形象", 170, 890, 601, 58, 38);
            Q.Text(d, "AppearanceScope", "仅保存本机展示形象", 170, 954, 601, 38, 25, Q.Muted);
            for (int i = 0; i < appearances.Count; i++)
            {
                int index = appearances[i].CfgID;
                float x = 130 + 365 * i;
                var card = Q.Button(d, "Choice" + i, "", x, 1020, 315, 292, () => Select(index), "equipment_slot");
                choiceFrames[i] = card.GetComponent<Image>();
                Q.Icon(card.transform, appearances[i].Portrait, 55, 17, 205, 195);
                Q.Text(card.transform, "Name", appearances[i].Name, 15, 213, 285, 40, 28);
                choices[i] = Q.Text(card.transform, "ChoiceState", "", 15, 254, 285, 32, 23, Q.Jade);
            }
            var confirm = Q.Button(d, "ConfirmAppearance", "选定角色", 130, 1395, 315, 84, Confirm);
            confirmText = confirm.GetComponentInChildren<TMP_Text>();
            Q.Button(d, "CancelAppearance", "取消", 495, 1395, 315, 84, CancelAppearance, "button_secondary");
            selectionDialog.SetActive(false);
        }
        private void CancelAppearance()
        {
            Select(PlayerPrefs.GetInt(SelectedCharacterKey, 0));
            selectionDialog.SetActive(false);
        }

        private void Select(int index)
        {
            EnsurePageReferences();
            selected = index;
            hero.sprite = Q.Sprite(GameConfig.CharacterAppearanceCfg.Get(index).Scene);
            appearanceFigure.sprite = Q.Sprite(GameConfig.CharacterAppearanceCfg.Get(index).Figure);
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
            PlayerPrefs.SetInt(SelectedCharacterKey, selected);
            LobbyReferenceView.SetAppearanceAvatar(selected);
            PlayerPrefs.Save();
            selectionDialog.SetActive(false); Select(selected);
        }
        private void Back() { UIManager.Instance.Show(UIScreen.Main); }
        private void OpenEquipment() { (GetComponent<RoleEquipmentPanel>() ?? gameObject.AddComponent<RoleEquipmentPanel>()).Open(); }
        private void OpenTalents() { (GetComponent<RoleTalentPanel>() ?? gameObject.AddComponent<RoleTalentPanel>()).Open(); }
        public void OpenSoulJade() { (GetComponent<RoleSoulJadePanel>() ?? gameObject.AddComponent<RoleSoulJadePanel>()).Open(); }

    }
}
