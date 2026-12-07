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
            UnsubscribeJourney();
            if (page != null) page.SetActive(false);
            var callback = onClose; onClose = null; callback?.Invoke();
        }
        private void OnDisable()
        {
            StopActivities();
            UnsubscribeJourney();
            // A top-level screen change must not reopen the previous service overlay.
            if (page != null) page.SetActive(false);
            onClose = null;
        }
        private void ChangeFeature(Feature feature) { StopActivities(); current = feature; OpenJourney(feature); category = 0; Rebuild(); if (feature == Feature.Activity || feature == Feature.Welfare) OpenActivities(); }
        private void Rebuild()
        {
            if (page != null) { page.SetActive(false); Destroy(page); }
            var featureConfig = GameConfig.FeatureMenuCfg.Get((int)current);
            string title = featureConfig.Name;
            bool activityPage = current == Feature.Activity || current == Feature.Welfare;
            var ongoing = activityPage ? activityService?.Activities.FindAll(IsOngoing) : null;
            bool emptyActivity = activityPage && (ongoing == null || ongoing.Count == 0);
            string background = featureConfig.Background;
            var chosen = ongoing?.Find(info => info.Id == selectedActivity);
            if (chosen == null) selectedActivity = 0;
            if (current is Feature.Inventory or Feature.Rank or Feature.Estate or Feature.Partner or Feature.Sect or Feature.Task
                || emptyActivity)
            {
                var body = Q.Page(transform, "FeatureV4_" + current, null, Close, out page, background);
                if (current == Feature.Sect) Sect(body);
                if (current == Feature.Inventory) Inventory(body);
                if (current == Feature.Rank) Tabs(body, TabNames(Feature.Rank), 32);
                if (current == Feature.Task) Tasks(body);
                if (emptyActivity || current is Feature.Rank or Feature.Estate or Feature.Partner)
                    Q.Text(body, "EmptyState", featureConfig.EmptyText, 55, 220, 831, 90, 30, Q.Muted);
                if (current == Feature.Estate)
                {
                    var buildings = GameConfig.FeatureTabCfg.Rows.Where(row => row.Page == nameof(Feature.Estate)).OrderBy(row => row.TabID);
                    int index = 0;
                    foreach (var building in buildings)
                    {
                        EntryCard(body, "Estate" + building.CfgID, building.Name, "", building.Icon, 55 + index % 2 * 421, 400 + index / 2 * 174, null);
                        index++;
                    }
                }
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
            string scene = featureConfig.Scene;
            float header = activityPage ? 228 : current == Feature.Cultivation ? 428 : 690;
            float start = activityPage ? 0 : current == Feature.Cultivation ? 150 : 145;
            float end = current switch {
                Feature.Cultivation => 926 + GameConfig.CultivationPillCfg.Rows.Count * 108, Feature.Settings => 1580,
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
        private static string[] TabNames(Feature feature) => GameConfig.FeatureTabCfg.Rows
            .Where(row => row.Page == feature.ToString()).OrderBy(row => row.TabID).Select(row => row.Name).ToArray();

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
        internal UnityAction ActionForRoute(string route) => route switch
        {
            "Realm" => OpenRealm, "Equipment" => OpenEquipment, "Talent" => OpenTalent,
            "Cultivation" => () => ChangeFeature(Feature.Cultivation), _ => null
        };

        // 打开修炼或任务页面时订阅对应数据并向服务端同步。
        private void OpenJourney(Feature feature)
        {
            UnsubscribeJourney();
            if (feature == Feature.Inventory) SubscribeInventory();
            if (feature == Feature.Cultivation)
            {
                CultivationProgress.Changed += JourneyChanged;
                CultivationProgress.Query();
            }
            else if (feature == Feature.Task)
            {
                TaskProgress.Changed += JourneyChanged;
                TaskProgress.Refresh();
            }
        }

        private void UnsubscribeJourney()
        {
            CultivationProgress.Changed -= JourneyChanged;
            TaskProgress.Changed -= JourneyChanged;
            UnsubscribeInventory();
        }

        private void JourneyChanged()
        {
            if (page == null || !page.activeInHierarchy) return;
            if (current == Feature.Task) Rebuild();
            if (current == Feature.Cultivation) RefreshCultivation();
        }

        // 页签顺序对应 TaskCfg.category：0=主线(1)，1=每日(2)，2=每周(3)；主线只显示服务端返回的当前任务。
        private void Tasks(Transform d)
        {
            Tabs(d, TabNames(Feature.Task), 32);
            int taskCategory = category + 1;
            var tasks = GameConfig.TaskCfg.Rows.Where(row => row.Category == taskCategory)
                .Where(row => taskCategory != TaskProgress.CategoryMain || TaskProgress.Find(row.CfgID) != null)
                .OrderBy(row => row.Sort).ThenBy(row => row.CfgID).ToArray();
            var entries = Q.Scroll(d, "JourneyTasks", 0, 142, 941, 860, Mathf.Max(860, tasks.Length * 210));
            for (int i = 0; i < tasks.Length; i++)
            {
                var row = tasks[i];
                var state = TaskProgress.Find(row.CfgID);
                string text = row.Description + " · " + string.Join("、", row.Rewards.Select(reward => GameConfig.ItemCfg.Get(reward.ID).Name + " ×" + reward.Count));
                string button = Q.Labels.Go;
                UnityAction action = ActionForRoute(row.Route);
                if (state == null) { button = Q.Labels.Sync; action = null; }
                else if (state.Claimed) { button = Q.Labels.Claimed; action = null; }
                else if (state.Progress >= row.Target)
                {
                    button = Q.Labels.Claim;
                    int taskId = row.CfgID;
                    action = () => TaskProgress.Claim(taskId);
                }
                else text += "  " + state.Progress + "/" + row.Target;
                DestinationRow(entries, "Journey" + row.CfgID, row.Name, text, row.IconKey, i * 210, button, action);
            }
            if (!string.IsNullOrEmpty(TaskProgress.Status))
                Q.Text(d, "JourneyStatus", TaskProgress.Status, 55, 1090, 831, 55, 26, Q.Ink);
        }
        private void Sect(Transform d)
        {
            Q.Text(d, "Title", "宗门", 55, 35, 831, 86, 52, Q.Ink);
            var entries = CenteredPageContent(d, 430);
            var sectEntries = GameConfig.SectMenuCfg.Rows;
            for (int i = 0; i < sectEntries.Count; i++)
            {
                var entry = Q.Button(entries, "SectEntry" + i, "", 55 + i % 2 * 430, i / 2 * 164, 401, 144, null, null);
                entry.targetGraphic = Q.Icon(entry.transform, sectEntries[i].Icon, 162.5f, 0, 76, 76);
                Q.Text(entry.transform, "Name", sectEntries[i].Name, 0, 85, 401, 48, 30, Q.Ink);
            }
            Q.Button(entries, "Donate", Q.Labels.Donate, (Q.Width - 401) / 2, 344, 401, 86, null, "button_disabled", 28);
        }
        private void More(Transform d)
        {
            var destinations = GameConfig.FeatureMenuCfg.Rows.Where(row => row.MenuOrder >= 0).OrderBy(row => row.MenuOrder).ToArray();
            for (int i = 0; i < destinations.Length; i++)
            {
                Feature target = (Feature)destinations[i].CfgID;
                EntryCard(d, "Destination" + i, destinations[i].Name, destinations[i].Description, destinations[i].Art, 55 + i % 2 * 430, 180 + i / 2 * 142, () => ChangeFeature(target));
            }
        }
        private static void EntryCard(Transform d, string name, string title, string state, string icon, float x, float y, UnityAction action)
        {
            var button = Q.Button(d, name, "", x, y, 401, 116, action, null);
            button.targetGraphic = Q.Icon(button.transform, icon, 0, 20, 76, 76);
            var colors = button.colors; colors.disabledColor = new Color(.91f, .92f, .90f, 1); button.colors = colors;
            Q.Text(button.transform, "Name", title, 96, string.IsNullOrEmpty(state) ? 34 : 8, 305, 48, 30, Q.Ink, TextAlignmentOptions.MidlineLeft);
            if (!string.IsNullOrEmpty(state)) Q.Text(button.transform, "State", state, 96, 60, 305, 40, 24, Q.Muted, TextAlignmentOptions.MidlineLeft);
        }
        private void Settings(Transform d)
        {
            var sound = Q.Rect(d, "VolumeSection", 55, 176, 831, 178);
            SettingsIcon(sound.transform, GameConfig.SettingsDisplayCfg.Get(1).Icon, GameConfig.SettingsDisplayCfg.Get(1).AlternateIcon, 0, 22, 60);
            Q.Text(sound.transform, "VolumeTitle", GameConfig.SettingsDisplayCfg.Get(1).Name, 84, 24, 360, 52, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
            float volume = Mathf.Clamp01(PlayerPrefs.GetFloat("UI.MasterVolume", GameConfig.ClientRuntimeCfg.Get(1).Volume));
            var value = Q.Text(sound.transform, "VolumeValue", Mathf.RoundToInt(volume * 100) + "%", 691, 24, 140, 52, 28, Q.Muted, TextAlignmentOptions.MidlineRight);
            BuildVolumeSlider(sound.transform, volume, v =>
            {
                AudioListener.volume = v; PlayerPrefs.SetFloat("UI.MasterVolume", v); PlayerPrefs.Save();
                value.text = Mathf.RoundToInt(v * 100) + "%";
            });
            var mute = Q.Rect(d, "MuteSection", 55, 364, 831, 100);
            SettingsIcon(mute.transform, GameConfig.SettingsDisplayCfg.Get(2).Icon, GameConfig.SettingsDisplayCfg.Get(2).AlternateIcon, 0, 17, 60);
            Q.Text(mute.transform, "MuteTitle", GameConfig.SettingsDisplayCfg.Get(2).Name, 84, 20, 360, 55, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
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
            SettingsIcon(quality.transform, GameConfig.SettingsDisplayCfg.Get(3).Icon, GameConfig.SettingsDisplayCfg.Get(3).AlternateIcon, 0, 22, 60);
            Q.Text(quality.transform, "QualityTitle", GameConfig.SettingsDisplayCfg.Get(3).Name, 84, 25, 600, 52, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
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
        private static string QualityLabel(string value) => GameConfig.QualityDisplayCfg.Rows.FirstOrDefault(row => row.Key == value)?.Name ?? value;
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

