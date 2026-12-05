using XiuXian.Config;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using XiuXian.Network;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    /// <summary>Portrait service pages. Unavailable data stays empty; navigation remains usable.</summary>
    public sealed partial class LobbyFeaturePanel : MonoBehaviour
    {
        public enum Feature { Cultivation, Inventory, Task, Sect, Activity, Welfare, More, Partner, Rank, Estate, Settings }
        private GameObject page;
        private Feature current;
        private int category;
        private UnityAction onClose;

        private void Awake()
        {
            AudioListener.volume = PlayerPrefs.GetFloat("UI.MasterVolume", GameConfig.ClientRuntimeCfg.Get(1).Volume);
            if (PlayerPrefs.HasKey("UI.Quality") && QualitySettings.names.Length > 0)
                QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt("UI.Quality"), 0, QualitySettings.names.Length - 1));
        }
        public void Open(Feature feature) => OpenWithClose(feature, null);
        public void OpenWithClose(Feature feature, UnityAction closed)
        {
            current = feature; OpenJourney(feature); category = 0; onClose = closed; Rebuild();
            if (feature == Feature.Activity || feature == Feature.Welfare) OpenActivities();
        }
        public void Close()
        {
            StopActivities();
            CultivationProgress.Changed -= JourneyChanged;
            if (page != null) page.SetActive(false);
            var callback = onClose; onClose = null; callback?.Invoke();
        }
        private void OnDisable()
        {
            StopActivities();
            CultivationProgress.Changed -= JourneyChanged;
            // A top-level screen change must not reopen the previous service overlay.
            if (page != null) page.SetActive(false);
            onClose = null;
        }
        private void ChangeFeature(Feature feature) { StopActivities(); current = feature; OpenJourney(feature); category = 0; Rebuild(); if (feature == Feature.Activity || feature == Feature.Welfare) OpenActivities(); }
        private void Rebuild()
        {
            if (page != null) { page.SetActive(false); Destroy(page); }
            var featureConfig = GameConfig.FeatureMenuCfg.Get((int)current);
            bool activityPage = current == Feature.Activity || current == Feature.Welfare;
            var d = Q.Page(transform, "FeatureV4_" + current, featureConfig.Name, Close, out page, "bg-paper", !activityPage);
            switch (current)
            {
                case Feature.Cultivation: Cultivation(d); break;
                case Feature.Inventory: Inventory(d); break;
                case Feature.Task: Tasks(d); break;
                case Feature.Sect: Sect(d); break;
                case Feature.Activity: Activity(d); break;
                case Feature.Welfare: Welfare(d); break;
                case Feature.Partner: Partner(d); break;
                case Feature.Rank: Rank(d); break;
                case Feature.Estate: Estate(d); break;
                case Feature.Settings: Settings(d); break;
                default: More(d); break;
            }
            page.transform.SetAsLastSibling();
        }
        private static string[] TabNames(Feature feature) => GameConfig.FeatureTabCfg.Rows
            .Where(row => row.Page == feature.ToString()).OrderBy(row => row.TabID).Select(row => row.Name).ToArray();

        private void Tabs(Transform d, string[] names, float y = 175)
        {
            float w = 821f / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                Q.Tab(d, "Tab" + i, names[i], 60 + i * w, y, w, category == i, () => { category = index; Rebuild(); });
            }
            Q.Divider(d, 55, y + 76, 831);
        }
        private static void Caption(Transform d, string text, float y)
        {
            Q.Divider(d, 160, y + 23, 110); Q.Divider(d, 671, y + 23, 110);
            Q.Text(d, "ServiceState", text, 280, y, 381, 46, 25, Q.Muted);
        }
        private static void Illustration(Transform d, string key, float x, float y, float w, float h)
        {
            var art = Q.Art(d, key, x, y, w, h, true);
            if (art.sprite == null) art.color = Color.clear;
        }
        private static void SettingsIcon(Transform parent, string key, string fallback, float x, float y, float size)
        {
            Q.Icon(parent, Q.Sprite(key) != null ? key : fallback, x, y, size, size);
        }
        private static void ServiceCard(Transform d, string name, string title, string description,
            string art, float y, string actionLabel = "尚未开放", UnityAction action = null)
        {
            var card = CompactInfoCard.Create(d, name, 55, y, 831, 190);
            Illustration(card.transform, art, 22, 27, 136, 136);
            Q.Text(card.transform, "Name", title, 182, 23, 410, 48, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
            Q.Text(card.transform, "Description", description, 182, 80, 410, 85, 26, Q.Muted, TextAlignmentOptions.TopLeft);
            Q.Button(card.transform, "Action", actionLabel, 631, 60, 170, 78, action, action == null ? "button_disabled" : "button_secondary", 27);
        }
        private void Cultivation(Transform d)
        {
            BuildCultivation(d);
        }
        private void Inventory(Transform d)
        {
            Tabs(d, TabNames(Feature.Inventory));
            Illustration(d, "inventory_empty", 205, 465, 531, 465);
            Caption(d, "背包数据待同步", 965);
            string[] help = {
                "当前背包服务尚未接入\n已同步的装备可在灵器仓库查看",
                "装备数据可在灵器仓库查看\n此页尚未接入背包列表",
                "材料列表与数量尚未接入\n暂无可显示的道具数据",
                "消耗品列表与数量尚未接入\n暂不可使用道具"
            };
            Q.Text(d, "InventoryHelp", help[Mathf.Clamp(category, 0, help.Length - 1)], 155, 1042, 631, 108, 28, Q.Muted);
            Q.Button(d, "Equipment", "查看灵器仓库", 230, 1215, 481, 96, OpenEquipment, "button_secondary");
        }
        internal UnityAction ActionForRoute(string route) => route switch
        {
            "Realm" => OpenRealm, "Equipment" => OpenEquipment, "Talent" => OpenTalent,
            "Cultivation" => () => ChangeFeature(Feature.Cultivation), _ => null
        };

        private void OpenJourney(Feature feature)
        {
            CultivationProgress.Changed -= JourneyChanged;
            if (feature != Feature.Cultivation && feature != Feature.Task) return;
            CultivationProgress.Changed += JourneyChanged;
            CultivationProgress.Request(feature == Feature.Cultivation ? JourneyAction.JourneyVisitCultivation : JourneyAction.JourneyQuery);
        }

        private void JourneyChanged()
        {
            if (page == null || !page.activeInHierarchy) return;
            if (current == Feature.Task) Rebuild();
            if (current == Feature.Cultivation) RefreshCultivation();
        }

        private void Tasks(Transform d)
        {
            Tabs(d, TabNames(Feature.Task));
            var tasks = GameConfig.JourneyTaskCfg.Rows.Where(row => row.Category == category).ToArray();
            var entries = Q.Scroll(d, "JourneyTasks", 0, 295, 941, 860, Mathf.Max(860, tasks.Length * 210));
            for (int i = 0; i < tasks.Length; i++)
            {
                var row = tasks[i];
                var state = CultivationProgress.State?.Tasks.FirstOrDefault(item => item.Id == row.CfgID);
                string text = row.Description;
                string button = Q.Labels.Go;
                UnityAction action = ActionForRoute(row.Route);
                if (row.Category != 0)
                {
                    var reward = GameConfig.CultivationPillCfg.Get(row.PillID);
                    text += " · " + reward.Name + " ×" + row.RewardCount;
                    if (state == null) { button = Q.Labels.Sync; action = null; }
                    else if (state.Claimed) { button = Q.Labels.Claimed; action = null; }
                    else if (state.Progress >= row.Target)
                    {
                        button = Q.Labels.Claim;
                        action = () => CultivationProgress.Request(JourneyAction.JourneyClaimTask, row.CfgID);
                    }
                    else text += "  " + state.Progress + "/" + row.Target;
                }
                ServiceCard(entries, "Journey" + row.CfgID, row.Name, text, row.IconKey, i * 210, button, action);
            }
            if (!string.IsNullOrEmpty(CultivationProgress.Status))
                Q.Text(d, "JourneyStatus", CultivationProgress.Status, 55, 1090, 831, 55, 26, Q.Ink);
        }
        private void Sect(Transform d)
        {
            CompactInfoCard.Create(d, "SectIntroduction", 55, 220, 831, 190);
            Illustration(d, "task_gate", 78, 242, 146, 146);
            Q.Text(d, "SectState", "宗门数据待同步", 252, 243, 590, 48, 34, Q.Ink, TextAlignmentOptions.Left);
            Q.Text(d, "SectServiceState", "宗门列表、成员与公告尚未接入\n加入宗门与捐献暂不可用", 252, 304, 590, 80, 26, Q.Muted, TextAlignmentOptions.Left);
            var sectEntries = GameConfig.SectMenuCfg.Rows;
            for (int i = 0; i < sectEntries.Count; i++) EntryCard(d, "SectEntry" + i, sectEntries[i].Name, "尚未开放", sectEntries[i].Icon, 65 + i % 2 * 421, 460 + i / 2 * 174, null);
            Q.Button(d, "Donate", "宗门捐献 · 未开放", 230, 840, 481, 86, null, "button_disabled", 28);
        }
        private void Activity(Transform d)
        {
            BuildActivities(d);
        }
        private void Welfare(Transform d)
        {
            BuildActivities(d);
        }
        private void More(Transform d)
        {
            var destinations = GameConfig.FeatureMenuCfg.Rows.Where(row => row.MenuOrder >= 0).OrderBy(row => row.MenuOrder).ToArray();
            for (int i = 0; i < destinations.Length; i++)
            {
                Feature target = (Feature)destinations[i].CfgID;
                EntryCard(d, "Destination" + i, destinations[i].Name, destinations[i].Description, destinations[i].Art, 65 + i % 2 * 421, 220 + i / 2 * 176, () => ChangeFeature(target));
            }
        }
        private static void EntryCard(Transform d, string name, string title, string state, string icon, float x, float y, UnityAction action)
        {
            var button = Q.Button(d, name, "", x, y, 390, 148, action, null);
            var surface = CompactInfoCard.Create(button.transform, "Surface", 0, 0, 390, 148);
            surface.transform.SetAsFirstSibling();
            button.targetGraphic = surface;
            var colors = button.colors; colors.disabledColor = new Color(.91f, .92f, .90f, 1); button.colors = colors;
            Q.Icon(button.transform, icon, 24, 36, 76, 76);
            Q.Text(button.transform, "Name", title, 122, 24, 240, 44, 30, Q.Ink, TextAlignmentOptions.MidlineLeft);
            Q.Text(button.transform, "State", state, 122, 82, 240, 36, 24, Q.Muted, TextAlignmentOptions.MidlineLeft);
        }
        private void Partner(Transform d)
        {
            Illustration(d, "hero-character-female", 270, 190, 401, 650);
            Caption(d, "道侣服务尚未开放", 900);
            Q.Text(d, "PartnerEmpty", GameConfig.FeatureMenuCfg.Get((int)Feature.Partner).EmptyText, 135, 990, 671, 110, 28, Q.Muted);
            Q.Button(d, "Bond", "羁绊 · 未开放", 85, 1265, 370, 96, null, "button_disabled", 28);
            Q.Button(d, "DeployPartner", "上阵 · 未开放", 485, 1265, 370, 96, null, "button_disabled", 28);
        }
        private void Rank(Transform d)
        {
            Tabs(d, TabNames(Feature.Rank));
            Q.Text(d, "RankColumn", "名次", 95, 290, 110, 50, 27, Q.Muted);
            Q.Text(d, "PlayerColumn", "道友", 260, 290, 330, 50, 27, Q.Muted, TextAlignmentOptions.MidlineLeft);
            Q.Text(d, "ScoreColumn", "数值", 710, 290, 130, 50, 27, Q.Muted);
            Q.Divider(d, 75, 350, 791);
            Q.Text(d, "RankEmpty", GameConfig.FeatureMenuCfg.Get((int)Feature.Rank).EmptyText, 145, 430, 651, 55, 30, Q.Muted);
            CompactInfoCard.Create(d, "MyRankCard", 55, 580, 831, 108);
            Q.Text(d, "MyRank", "我的排名  —", 85, 607, 440, 54, 30, Q.Muted, TextAlignmentOptions.MidlineLeft);
            Q.Button(d, "RefreshRank", "刷新 · 未开放", 595, 594, 255, 80, null, "button_disabled", 26);
            Caption(d, "排行服务尚未开放", 740);
        }
        private void Estate(Transform d)
        {
            CompactInfoCard.Create(d, "EstateIntroduction", 55, 220, 831, 190);
            Illustration(d, "task_gate", 78, 242, 146, 146);
            Q.Text(d, "EstateState", "洞府尚未开放", 252, 243, 590, 48, 34, Q.Ink, TextAlignmentOptions.Left);
            Q.Text(d, "EstateEmpty", GameConfig.FeatureMenuCfg.Get((int)Feature.Estate).EmptyText, 252, 304, 590, 75, 26, Q.Muted, TextAlignmentOptions.Left);
            var buildings = GameConfig.FeatureTabCfg.Rows.Where(row => row.Page == nameof(Feature.Estate)).OrderBy(row => row.TabID).ToArray();
            for (int i = 0; i < buildings.Length; i++)
                EntryCard(d, "EstateBuilding" + buildings[i].CfgID, buildings[i].Name, "尚未开放", buildings[i].Icon, 65 + i % 2 * 421, 460 + i / 2 * 174, null);
            Q.Button(d, "CollectEstate", "收取 · 未开放", 85, 840, 370, 86, null, "button_disabled", 28);
            Q.Button(d, "UpgradeEstate", "升级 · 未开放", 485, 840, 370, 86, null, "button_disabled", 28);
        }
        private void Settings(Transform d)
        {
            var sound = CompactInfoCard.Create(d, "VolumeCard", 55, 240, 831, 200);
            SettingsIcon(sound.transform, GameConfig.SettingsDisplayCfg.Get(1).Icon, GameConfig.SettingsDisplayCfg.Get(1).AlternateIcon, 30, 26, 60);
            Q.Text(sound.transform, "VolumeTitle", GameConfig.SettingsDisplayCfg.Get(1).Name, 120, 24, 360, 52, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
            float volume = Mathf.Clamp01(PlayerPrefs.GetFloat("UI.MasterVolume", GameConfig.ClientRuntimeCfg.Get(1).Volume));
            var value = Q.Text(sound.transform, "VolumeValue", Mathf.RoundToInt(volume * 100) + "%", 646, 24, 140, 52, 28, Q.Muted);
            BuildVolumeSlider(sound.transform, volume, v =>
            {
                AudioListener.volume = v; PlayerPrefs.SetFloat("UI.MasterVolume", v); PlayerPrefs.Save();
                value.text = Mathf.RoundToInt(v * 100) + "%";
            });
            var mute = CompactInfoCard.Create(d, "MuteCard", 55, 465, 831, 130);
            SettingsIcon(mute.transform, GameConfig.SettingsDisplayCfg.Get(2).Icon, GameConfig.SettingsDisplayCfg.Get(2).AlternateIcon, 30, 35, 60);
            Q.Text(mute.transform, "MuteTitle", GameConfig.SettingsDisplayCfg.Get(2).Name, 120, 36, 360, 55, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
            var muteButton = Q.Button(mute.transform, "Mute", "", 624, 26, 160, 77, null, null);
            muteButton.interactable = true;
            var toggle = Q.Rect(muteButton.transform, "Toggle", 10, 12, 140, 53).gameObject.AddComponent<QuietInkSettingShape>();
            toggle.raycastTarget = false;
            toggle.SetState(AudioListener.pause);
            muteButton.onClick.AddListener(() => { AudioListener.pause = !AudioListener.pause; toggle.SetState(AudioListener.pause); });
            string[] qualities = QualitySettings.names;
            int rows = Mathf.Max(1, Mathf.CeilToInt(qualities.Length / 3f));
            float qualityHeight = Mathf.Clamp(112 + rows * 76, 188, 340);
            var quality = CompactInfoCard.Create(d, "QualityCard", 55, 620, 831, qualityHeight);
            SettingsIcon(quality.transform, GameConfig.SettingsDisplayCfg.Get(3).Icon, GameConfig.SettingsDisplayCfg.Get(3).AlternateIcon, 30, 25, 60);
            Q.Text(quality.transform, "QualityTitle", GameConfig.SettingsDisplayCfg.Get(3).Name, 120, 25, 600, 52, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
            var qualityContent = Q.Scroll(quality.transform, "QualityChoices", 120, 96, 664, qualityHeight - 112, rows * 76);
            for (int i = 0; i < qualities.Length; i++)
            {
                int selectedQuality = i;
                Q.Button(qualityContent, "Quality" + i, QualityLabel(qualities[i]), i % 3 * 221, i / 3 * 76, 207, 68, () =>
                {
                    QualitySettings.SetQualityLevel(selectedQuality); PlayerPrefs.SetInt("UI.Quality", selectedQuality); PlayerPrefs.Save(); Rebuild();
                }, QualitySettings.GetQualityLevel() == i ? "button_primary" : "button_secondary", 26);
            }
            float helpY = 660 + qualityHeight;
            Q.Divider(d, 100, helpY, 741);
            SettingsIcon(d, "control_gamepad", "settings", 105, helpY + 46, 60);
            Q.Text(d, "ControlsHelp", "轻触进入页面 · 上下滑动浏览列表\n操作自定义与独立音乐、音效音量暂未开放", 192, helpY + 38, 644, 110, 25, Q.Muted, TextAlignmentOptions.MidlineLeft);
            Q.Text(d, "SaveHelp", "音量与画质调整后自动保存在本机", 115, helpY + 175, 711, 45, 25, Q.Muted);
            var reset=Q.Button(d, "ResetSettings", "恢复声音默认", 230, helpY + 250, 481, 86, () =>
            {
                PlayerPrefs.SetFloat("UI.MasterVolume", 1f); PlayerPrefs.Save(); AudioListener.volume = 1; AudioListener.pause = false; Rebuild();
            }, "button_secondary", 28);
            Q.PinBottom((RectTransform)reset.transform,Q.BackFooterHeight+24f);
        }
        private static string QualityLabel(string value) => GameConfig.QualityDisplayCfg.Rows.FirstOrDefault(row => row.Key == value)?.Name ?? value;
        private static void BuildVolumeSlider(Transform parent, float value, UnityAction<float> changed)
        {
            var r = Q.Rect(parent, "MasterVolume", 120, 95, 664, 80);
            r.gameObject.AddComponent<Image>().color = Color.clear;
            var slider = r.gameObject.AddComponent<Slider>();
            Q.Art(r, "health_track", 0, 31, 664, 18);
            var fillArea = Q.Rect(r, "FillArea", 17, 35, 630, 10);
            var fill = Q.Art(fillArea, "health_fill", 0, 0, 630, 10); fill.color = Q.Jade;
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var handleArea = Q.Rect(r, "HandleArea", 17, 15, 630, 50);
            var handle = Q.Rect(handleArea, "VolumeKnob", 0, 0, 44, 44).gameObject.AddComponent<QuietInkSettingShape>();
            handle.SetKnobOnly(); handle.raycastTarget = false;
            handle.rectTransform.pivot = new Vector2(.5f, .5f);
            handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(.5f, .5f);
            handle.rectTransform.sizeDelta = new Vector2(44, 44); handle.rectTransform.anchoredPosition = Vector2.zero;
            slider.fillRect = fill.rectTransform; slider.handleRect = handle.rectTransform; slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight; slider.minValue = 0; slider.maxValue = 1; slider.value = value;
            slider.onValueChanged.AddListener(changed);
        }
        private void OpenEquipment()
        {
            Close(); if (UIManager.Instance == null) return; UIManager.Instance.Show(UIScreen.Character);
            var c = FindObjectOfType<CharacterPanel>(true);
            if (c != null) (c.GetComponent<RoleEquipmentPanel>() ?? c.gameObject.AddComponent<RoleEquipmentPanel>()).Open();
        }
        private void OpenTalent()
        {
            Close(); if (UIManager.Instance == null) return; UIManager.Instance.Show(UIScreen.Character);
            var c = FindObjectOfType<CharacterPanel>(true);
            if (c != null) (c.GetComponent<RoleTalentPanel>() ?? c.gameObject.AddComponent<RoleTalentPanel>()).Open();
        }
        private void OpenRealm() { Close(); RealmMapScreen.Show(transform); }
    }

    /// <summary>Texture-free setting tracks and circular handles at their actual UI size.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class QuietInkSettingShape : MaskableGraphic
    {
        private bool isOn, knobOnly;
        public void SetState(bool value) { isOn = value; SetVerticesDirty(); }
        public void SetKnobOnly() { knobOnly = true; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float radius = Mathf.Min(r.width, r.height) * .5f;
            if (radius <= 0) return;
            var center = r.center;
            if (knobOnly)
            {
                Circle(vh, center, radius, Q.Gold);
                Circle(vh, center, radius - 2.5f, Q.Paper);
                Circle(vh, center, radius - 5f, Q.Gold);
                return;
            }
            Color track = isOn ? Q.Jade : new Color(.59f, .61f, .58f, 1);
            float left = r.xMin + radius, right = r.xMax - radius;
            Circle(vh, new Vector2(left, center.y), radius, track);
            Circle(vh, new Vector2(right, center.y), radius, track);
            int start = vh.currentVertCount;
            vh.AddVert(new Vector3(left, r.yMin), track, Vector2.zero);
            vh.AddVert(new Vector3(left, r.yMax), track, Vector2.zero);
            vh.AddVert(new Vector3(right, r.yMax), track, Vector2.zero);
            vh.AddVert(new Vector3(right, r.yMin), track, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2); vh.AddTriangle(start, start + 2, start + 3);
            Circle(vh, new Vector2(isOn ? right : left, center.y), radius - 4f, Q.Paper);
        }
        private static void Circle(VertexHelper vh, Vector2 center, float radius, Color color)
        {
            const int segments = 40;
            int start = vh.currentVertCount;
            vh.AddVert(center, color, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2 / segments;
                vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
                if (i > 0) vh.AddTriangle(start, start + i, start + i + 1);
            }
        }
    }
}

