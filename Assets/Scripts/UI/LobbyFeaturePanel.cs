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
            AudioListener.volume = PlayerPrefs.GetFloat("UI.MasterVolume", 1f);
            if (PlayerPrefs.HasKey("UI.Quality") && QualitySettings.names.Length > 0)
                QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt("UI.Quality"), 0, QualitySettings.names.Length - 1));
        }
        public void Open(Feature feature) => OpenWithClose(feature, null);
        public void OpenWithClose(Feature feature, UnityAction closed)
        {
            current = feature; category = 0; onClose = closed; Rebuild();
            if (feature == Feature.Activity || feature == Feature.Welfare) OpenActivities();
        }
        public void Close()
        {
            StopActivities();
            SaveCultivation();
            if (page != null) page.SetActive(false);
            var callback = onClose; onClose = null; callback?.Invoke();
        }
        private void OnDisable()
        {
            StopActivities();
            SaveCultivation();
            // A top-level screen change must not reopen the previous service overlay.
            if (page != null) page.SetActive(false);
            onClose = null;
        }
        private void ChangeFeature(Feature feature) { StopActivities(); current = feature; category = 0; Rebuild(); if (feature == Feature.Activity || feature == Feature.Welfare) OpenActivities(); }
        private void Rebuild()
        {
            if (page != null) { page.SetActive(false); Destroy(page); }
            string[] titles = { "修炼", "背包", "仙途指引", "宗门", "活动", "福利", "更多", "道侣", "排行", "洞府", "设置" };
            string title = titles[(int)current];
            bool activityPage = current == Feature.Activity || current == Feature.Welfare;
            var ongoing = activityPage ? activityService?.Activities.FindAll(IsOngoing) : null;
            bool emptyActivity = activityPage && (ongoing == null || ongoing.Count == 0);
            string background = current switch {
                Feature.Activity or Feature.Welfare => Q.LanternBackground,
                Feature.Inventory => "page-jade-coffer",
                Feature.Sect => "page-sect-gate",
                Feature.Task => "page-route-scroll",
                Feature.Estate or Feature.Partner => Q.ValleyBackground,
                _ => Q.MistBackground };
            var chosen = ongoing?.Find(info => info.Id == selectedActivity);
            if (chosen == null) selectedActivity = 0;
            if (current is Feature.Inventory or Feature.Rank or Feature.Estate or Feature.Partner or Feature.Sect or Feature.Task
                || emptyActivity)
            {
                var body = Q.Page(transform, "FeatureV4_" + current, null, Close, out page, background);
                if (current == Feature.Sect) Sect(body);
                if (current == Feature.Inventory) Inventory(body);
                if (current == Feature.Rank) Tabs(body, new[] { "战力榜", "秘境榜", "宗门榜" }, 32);
                if (current == Feature.Task) Tasks(body);
                page.transform.SetAsLastSibling();
                return;
            }
            if (chosen != null)
            {
                var detail = Q.Page(transform, "FeatureV4_" + current, null, ShowActivityList, out page, Q.MistBackground);
                BuildActivities(detail, ongoing, chosen);
                page.transform.SetAsLastSibling();
                return;
            }
            string scene = current switch {
                Feature.Cultivation => "scene-cultivation",
                Feature.Activity or Feature.Welfare => "scene-chest", _ => "scene-study" };
            float header = activityPage ? 228 : current == Feature.Cultivation ? 428 : 690;
            float start = activityPage ? 0 : current == Feature.Cultivation ? 150 : 145;
            float end = current switch {
                Feature.Cultivation => 1250, Feature.Settings => 1580,
                Feature.More => 1020, _ => 1150 };
            var d = Q.ScenicPage(transform, "FeatureV4_" + current, title, Close, out page,
                scene, header, start, end, activityPage, background);
            switch (current)
            {
                case Feature.Cultivation: Cultivation(d); break;
                case Feature.Activity:
                case Feature.Welfare: BuildActivities(d, ongoing, chosen); break;
                case Feature.Settings: Settings(d); break;
                default: More(d); break;
            }
            page.transform.SetAsLastSibling();
        }
        private void Tabs(Transform d, string[] names, float y)
        {
            float w = 821f / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                Q.Tab(d, "Tab" + i, names[i], 60 + i * w, y, w, category == i, () => { category = index; Rebuild(); });
            }
            Q.Divider(d, 55, y + 76, 831);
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
        private static RectTransform CenteredPageContent(Transform parent, float height)
        {
            // Align to the middle of the open area between the tabs and the foreground artwork.
            var content = Q.Rect(parent, "PageEntries", 0, 0, Q.Width, height);
            content.anchorMin = content.anchorMax = new Vector2(.5f, .68f);
            content.pivot = new Vector2(.5f, .5f);
            content.anchoredPosition = Vector2.zero;
            return content;
        }
        private static void DestinationRow(Transform d, string name, string title, string description,
            string art, float y, string actionLabel, UnityAction action)
        {
            var row = Q.Button(d, name, "", 55, y, 831, 152, action, null);
            Illustration(row.transform, art, 28, 18, 116, 116);
            Q.Text(row.transform, "Name", title, 152, 21, 527, 54, 38, Q.Ink);
            Q.Text(row.transform, "Description", description, 152, 75, 527, 56, 26, Q.Muted);
            row.targetGraphic = Q.Text(row.transform, "Action", actionLabel, 687, 41, 116, 70, 29, Q.Jade);
        }
        private void Cultivation(Transform d)
        {
            BuildCultivation(d);
        }
        private void Inventory(Transform d)
        {
            Tabs(d, new[] { "全部", "装备", "材料", "消耗品" }, 32);
            if (category == 0 || category == 1)
                DestinationRow(CenteredPageContent(d, 152), "EquipmentStorage", "灵器仓库", "查看已同步的装备",
                    "task_furnace", 0, "查看", OpenEquipment);
        }
        private void Tasks(Transform d)
        {
            Tabs(d, new[] { "主线", "每日", "成就" }, 32);
            if (category != 0) return;
            var entries = CenteredPageContent(d, 500);
            DestinationRow(entries, "BattleGuide", "秘境探索", "在地图中查看各处秘境入口", "task_gate", 0, "前往", OpenRealm);
            DestinationRow(entries, "EquipmentGuide", "灵器养成", "查看灵器，更换身上装备", "task_furnace", 174, "前往", OpenEquipment);
            DestinationRow(entries, "TalentGuide", "天赋修习", "规划修习，天赋配置保存在本机", "task_scripture", 348, "前往", OpenTalent);
        }
        private void Sect(Transform d)
        {
            Q.Text(d, "Title", "宗门", 55, 35, 831, 86, 52, Q.Ink);
            var entries = CenteredPageContent(d, 430);
            string[] labels = { "宗门试炼", "藏经阁", "贡献商店", "成员名册" };
            string[] icons = { "sect", "talent", "welfare", "character" };
            for (int i = 0; i < labels.Length; i++)
            {
                var entry = Q.Button(entries, "SectEntry" + i, "", 55 + i % 2 * 430, i / 2 * 164, 401, 144, null, null);
                entry.targetGraphic = Q.Icon(entry.transform, icons[i], 162.5f, 0, 76, 76);
                Q.Text(entry.transform, "Name", labels[i], 0, 85, 401, 48, 30, Q.Ink);
            }
            Q.Button(entries, "Donate", "宗门捐献", (Q.Width - 401) / 2, 344, 401, 86, null, "button_disabled", 28);
        }
        private void More(Transform d)
        {
            string[] names = { "修炼", "背包", "任务", "宗门", "活动", "福利", "道侣", "排行", "洞府", "设置" };
            Feature[] targets = { Feature.Cultivation, Feature.Inventory, Feature.Task, Feature.Sect, Feature.Activity, Feature.Welfare, Feature.Partner, Feature.Rank, Feature.Estate, Feature.Settings };
            string[] icons = { "cultivation", "inventory", "quest", "sect", "activity", "welfare", "character", "rank", "sect", "settings" };
            string[] descriptions = { "灵根与天赋", "查看背包", "玩法指引", null, null, null, null, null, null, "声音与画面" };
            for (int i = 0; i < names.Length; i++)
            {
                Feature target = targets[i];
                EntryCard(d, "Destination" + i, names[i], descriptions[i], icons[i], 55 + i % 2 * 430, 180 + i / 2 * 142, () => ChangeFeature(target));
            }
        }
        private static void EntryCard(Transform d, string name, string title, string state, string icon, float x, float y, UnityAction action)
        {
            var button = Q.Button(d, name, "", x, y, 401, 116, action, null);
            button.targetGraphic = Q.Icon(button.transform, icon, 0, 20, 76, 76);
            var colors = button.colors; colors.disabledColor = new Color(.91f, .92f, .90f, 1); button.colors = colors;
            Q.Text(button.transform, "Name", title, 96, state == null ? 34 : 8, 305, 48, 30, Q.Ink, TextAlignmentOptions.MidlineLeft);
            if (state != null) Q.Text(button.transform, "State", state, 96, 60, 305, 40, 24, Q.Muted, TextAlignmentOptions.MidlineLeft);
        }
        private void Settings(Transform d)
        {
            var sound = Q.Rect(d, "VolumeSection", 55, 176, 831, 178);
            SettingsIcon(sound.transform, "audio_volume", "settings", 0, 22, 60);
            Q.Text(sound.transform, "VolumeTitle", "主音量", 84, 24, 360, 52, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
            float volume = Mathf.Clamp01(PlayerPrefs.GetFloat("UI.MasterVolume", 1f));
            var value = Q.Text(sound.transform, "VolumeValue", Mathf.RoundToInt(volume * 100) + "%", 691, 24, 140, 52, 28, Q.Muted, TextAlignmentOptions.MidlineRight);
            BuildVolumeSlider(sound.transform, volume, v =>
            {
                AudioListener.volume = v; PlayerPrefs.SetFloat("UI.MasterVolume", v); PlayerPrefs.Save();
                value.text = Mathf.RoundToInt(v * 100) + "%";
            });
            var mute = Q.Rect(d, "MuteSection", 55, 364, 831, 100);
            SettingsIcon(mute.transform, "audio_mute", "settings", 0, 17, 60);
            Q.Text(mute.transform, "MuteTitle", "静音", 84, 20, 360, 55, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
            var muteButton = Q.Button(mute.transform, "Mute", "", 671, 9, 160, 77, null, null);
            muteButton.interactable = true;
            var toggle = Q.Art(muteButton.transform, AudioListener.pause ? "switch-on" : "switch-off", 10, 12, 140, 53, true);
            toggle.name = "Toggle";
            muteButton.targetGraphic = toggle;
            muteButton.onClick.AddListener(() => { AudioListener.pause = !AudioListener.pause; toggle.sprite = Q.Sprite(AudioListener.pause ? "switch-on" : "switch-off"); });
            string[] qualities = QualitySettings.names;
            int rows = Mathf.Max(1, Mathf.CeilToInt(qualities.Length / 3f));
            float qualityHeight = Mathf.Clamp(112 + rows * 76, 188, 340);
            var quality = Q.Rect(d, "QualitySection", 55, 491, 831, qualityHeight);
            SettingsIcon(quality.transform, "quality_landscape", "sect", 0, 22, 60);
            Q.Text(quality.transform, "QualityTitle", "画面质量", 84, 25, 600, 52, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
            var qualityContent = Q.Scroll(quality.transform, "QualityChoices", 84, 96, 747, qualityHeight - 112, rows * 76);
            for (int i = 0; i < qualities.Length; i++)
            {
                int selectedQuality = i;
                Q.Button(qualityContent, "Quality" + i, QualityLabel(qualities[i]), i % 3 * 254, i / 3 * 76, 239, 68, () =>
                {
                    QualitySettings.SetQualityLevel(selectedQuality); PlayerPrefs.SetInt("UI.Quality", selectedQuality); PlayerPrefs.Save(); Rebuild();
                }, QualitySettings.GetQualityLevel() == i ? "button_primary" : "button_secondary", 26);
            }
            float helpY = 520 + qualityHeight;
            Q.Divider(d, 100, helpY, 741);
            SettingsIcon(d, "control_gamepad", "settings", 105, helpY + 46, 60);
            Q.Text(d, "ControlsHelp", "轻触进入页面 · 上下滑动浏览列表\n操作自定义与独立音乐、音效音量暂未开放", 192, helpY + 38, 644, 110, 25, Q.Muted, TextAlignmentOptions.MidlineLeft);
            Q.Text(d, "SaveHelp", "音量与画质调整后自动保存在本机", 115, helpY + 175, 711, 45, 25, Q.Muted);
            Q.Button(d, "ResetSettings", "恢复声音默认", 230, helpY + 250, 481, 86, () =>
            {
                PlayerPrefs.SetFloat("UI.MasterVolume", 1f); PlayerPrefs.Save(); AudioListener.volume = 1; AudioListener.pause = false; Rebuild();
            }, "button_secondary", 28);
        }
        private static string QualityLabel(string value)
        {
            switch (value)
            {
                case "Very Low": return "极低";
                case "Low": return "低";
                case "Medium": return "中";
                case "High": return "高";
                case "Very High": return "极高";
                case "Ultra": return "超高";
                default: return value;
            }
        }
        private static void BuildVolumeSlider(Transform parent, float value, UnityAction<float> changed)
        {
            var r = Q.Rect(parent, "MasterVolume", 84, 88, 747, 80);
            r.gameObject.AddComponent<Image>().color = Color.clear;
            var slider = r.gameObject.AddComponent<Slider>();
            Q.Art(r, "health_track", 0, 31, 747, 18);
            var fillArea = Q.Rect(r, "FillArea", 17, 35, 713, 10);
            var fill = Q.Art(fillArea, "health_fill", 0, 0, 713, 10); fill.color = Q.Jade;
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var handleArea = Q.Rect(r, "HandleArea", 17, 15, 713, 50);
            var handle = Q.Icon(handleArea, "volume-knob", 0, 0, 44, 44);
            handle.name = "VolumeKnob";
            handle.rectTransform.pivot = new Vector2(.5f, .5f);
            handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(.5f, .5f);
            handle.rectTransform.sizeDelta = new Vector2(44, 44); handle.rectTransform.anchoredPosition = Vector2.zero;
            slider.fillRect = fill.rectTransform; slider.handleRect = handle.rectTransform; slider.targetGraphic = handle;
            slider.transition = Selectable.Transition.SpriteSwap;
            slider.spriteState = new SpriteState { pressedSprite = Q.Sprite("volume-knob-pressed") };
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
}

