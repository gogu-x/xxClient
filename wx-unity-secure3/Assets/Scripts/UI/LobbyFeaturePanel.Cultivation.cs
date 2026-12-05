using XiuXian.Config;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class LobbyFeaturePanel
    {
        private TMP_Text cultivationRealm, cultivationNext, cultivationValue, cultivationPercent;
        private TMP_Text cultivationRate, cultivationStatus, cultivationFeedback;
        private TMP_Text[] pillStocks, pillGains;
        private Button[] pillButtons;
        private Button breakthroughButton;
        private Image cultivationFill, cultivationAura;
        private RectTransform meditationArt;
        private float nextCultivationRefresh, displayedCultivationProgress, targetCultivationProgress;
        private float cultivationFlashUntil;
        private bool cultivationReady;
        private float nextJourneyQuery;
        private static Sprite[] cultivationPillSprites;

        private void BuildCultivation(Transform design)
        {
            const float contentTop=140f;
            var d=Q.Scroll(design,"CultivationContent",0,contentTop,941,1384,1520 + (GameConfig.CultivationPillCfg.Rows.Count - 1) / 3 * 340);
            Q.StretchHeight((RectTransform)d.parent,contentTop,Q.BackFooterHeight+12f);
            Q.Text(d, "MeditationCaption", "凝 神 · 聚 气", 270, 160, 401, 42, 26, Q.Muted);
            cultivationRealm = Q.Text(d, "CultivationRealm", "", 130, 210, 681, 70, 48, Q.Ink);
            cultivationNext = Q.Text(d, "NextRealm", "", 130, 285, 681, 40, 25, Q.Muted);

            cultivationAura = Q.Art(d, "fx-ring", 240, 375, 461, 380, true);
            cultivationAura.name = "QuietCultivationAura";
            cultivationAura.color = new Color(.35f, .72f, .65f, .16f);
            var hero = Q.Rect(d, "MeditationIllustration", 180, 320, 581, 470).gameObject.AddComponent<Image>();
            hero.sprite = Resources.Load<Sprite>("UI/QuietInkV3/Cultivation/meditation");
            hero.preserveAspect = true; hero.raycastTarget = false;
            hero.enabled = hero.sprite != null;
            meditationArt = hero.rectTransform;

            var progress = CompactInfoCard.Create(d, "CultivationProgressCard", 55, 790, 831, 230).transform;
            Q.Text(progress, "ProgressTitle", "修 为", 30, 20, 220, 45, 32, Q.Ink, TextAlignmentOptions.MidlineLeft);
            cultivationPercent = Q.Text(progress, "ProgressPercent", "", 580, 22, 220, 42, 30, Q.Jade, TextAlignmentOptions.MidlineRight);
            var track = Q.Rect(progress, "ProgressTrack", 32, 88, 767, 14).gameObject.AddComponent<Image>();
            track.raycastTarget = false; track.color = new Color32(222, 225, 213, 255);
            cultivationFill = Q.Rect(track.transform, "ProgressFill", 0, 0, 0, 14).gameObject.AddComponent<Image>();
            cultivationFill.color = Q.Jade; cultivationFill.raycastTarget = false;
            cultivationValue = Q.Text(progress, "ProgressValue", "", 30, 118, 400, 38, 28, Q.Ink, TextAlignmentOptions.MidlineLeft);
            cultivationStatus = Q.Text(progress, "ProgressState", "", 450, 118, 350, 38, 26, Q.Muted, TextAlignmentOptions.MidlineRight);
            cultivationRate = Q.Text(progress, "CultivationRate", "", 30, 176, 770, 34, 24, Q.Muted, TextAlignmentOptions.MidlineLeft);

            breakthroughButton = Q.Button(d, "CultivationBreakthrough", Q.Labels.Training, 240, 1045, 461, 86, BreakthroughCultivation, "button_primary", 32);
            cultivationFeedback = Q.Text(d, "CultivationFeedback", "修为圆满，即可突破下一重境界", 80, 1142, 781, 40, 25, Q.Muted);
            Q.Text(d, "PillsTitle", "丹 药", 65, 1202, 260, 45, 34, Q.Ink, TextAlignmentOptions.MidlineLeft);
            Q.Text(d, "PillsHint", "服用后立即增长修为", 360, 1208, 516, 36, 24, Q.Muted, TextAlignmentOptions.MidlineRight);

            var pills = GameConfig.CultivationPillCfg.Rows;
            pillStocks = new TMP_Text[pills.Count]; pillGains = new TMP_Text[pills.Count]; pillButtons = new Button[pills.Count];
            cultivationPillSprites = Resources.LoadAll<Sprite>("UI/QuietInkV3/Cultivation/pills");
            for (int i = 0; i < pills.Count; i++)
            {
                var pill = pills[i];
                int pillId = pill.CfgID;
                var card = CompactInfoCard.Create(d, "CultivationPill_" + pillId, 55 + i % 3 * 283, 1265 + i / 3 * 340, 265, 324).transform;
                var icon = Q.Rect(card, "PillIcon", 77, 14, 110, 110).gameObject.AddComponent<Image>();
                icon.sprite = FindCultivationPillSprite(pill.IconKey); icon.preserveAspect = true; icon.raycastTarget = false;
                icon.enabled = icon.sprite != null;
                pillStocks[i] = Q.Text(card, "Stock", "", 175, 12, 72, 32, 23, Q.Muted, TextAlignmentOptions.MidlineRight);
                Q.Text(card, "PillName", pill.Name, 15, 126, 235, 40, 30, Q.Ink);
                pillGains[i] = Q.Text(card, "PillGain", "", 10, 170, 245, 34, 24, Q.Jade);
                pillButtons[i] = Q.Button(card, "UsePill_" + pillId, Q.Labels.Use, 20, 211, 225, 104, () => UseCultivationPill(pillId), "button_secondary", 28);
            }
            foreach(RectTransform child in d) child.anchoredPosition+=new Vector2(0,contentTop);
            cultivationReady = true;
            displayedCultivationProgress = targetCultivationProgress = 0;
            cultivationFlashUntil = 0;
            nextJourneyQuery = Time.unscaledTime + GameConfig.ClientRuntimeCfg.Get(1).JourneyRefresh;
            RefreshCultivation();
        }

        private static Sprite FindCultivationPillSprite(string key)
        {
            if (cultivationPillSprites == null) return null;
            foreach (var sprite in cultivationPillSprites)
                if (sprite.name == key) return sprite;
            return null;
        }

        private void Update()
        {
            if (!cultivationReady || current != Feature.Cultivation || page == null || !page.activeInHierarchy) return;
            if (Time.unscaledTime >= nextJourneyQuery && !CultivationProgress.Busy)
            {
                nextJourneyQuery = Time.unscaledTime + GameConfig.ClientRuntimeCfg.Get(1).JourneyRefresh;
                CultivationProgress.Request(JourneyAction.JourneyVisitCultivation);
            }
            if (Time.unscaledTime >= nextCultivationRefresh) RefreshCultivation();
            displayedCultivationProgress = Mathf.MoveTowards(displayedCultivationProgress, targetCultivationProgress, Time.unscaledDeltaTime * 1.8f);
            if (cultivationFill != null) cultivationFill.rectTransform.sizeDelta = new Vector2(767 * displayedCultivationProgress, 14);
            float breathe = Mathf.Sin(Time.unscaledTime * 1.5f);
            if (meditationArt != null) meditationArt.anchoredPosition = new Vector2(180, -180 + breathe * 2);
            if (cultivationAura != null)
            {
                float flash = Mathf.Clamp01((cultivationFlashUntil - Time.unscaledTime) / 1.3f);
                cultivationAura.color = new Color(.35f, .72f, .65f, .13f + .035f * breathe + flash * .24f);
            }
        }

        private void RefreshCultivation()
        {
            if (cultivationRealm == null) return;
            var state = CultivationProgress.State;
            cultivationFeedback.text = CultivationProgress.Status;
            if (state == null)
            {
                cultivationRealm.text = "等待服务端修炼数据";
                cultivationNext.text = cultivationPercent.text = cultivationValue.text = cultivationRate.text = cultivationStatus.text = "";
                targetCultivationProgress = 0;
                breakthroughButton.interactable = false;
                foreach (var button in pillButtons) button.interactable = false;
                foreach (var stock in pillStocks) stock.text = "";
                return;
            }
            var realm = GameConfig.CultivationRealmCfg.Get(state.RealmId);
            bool maxRank = realm.NextID == 0;
            bool ready = !maxRank && state.Progress >= realm.Required;
            float fraction = maxRank ? 1f : Mathf.Clamp01((float)(state.Progress / realm.Required));
            cultivationRealm.text = realm.Name;
            cultivationNext.text = maxRank ? "道心通明 · 自在逍遥" : "下一境  " + GameConfig.CultivationRealmCfg.Get(realm.NextID).Name;
            targetCultivationProgress = fraction;
            cultivationPercent.text = maxRank ? "圆满" : (ready ? "100" : Math.Min(99, Math.Floor(fraction * 100)).ToString("0")) + "%";
            cultivationValue.text = maxRank ? "修行圆满" : Math.Floor(state.Progress).ToString("N0") + " / " + realm.Required.ToString("N0");
            cultivationStatus.text = maxRank ? Q.Labels.MaxRealm : ready ? Q.Labels.Ready : Q.Labels.Accumulating;
            cultivationStatus.color = ready ? Q.Gold : Q.Muted;
            cultivationFill.color = ready || maxRank ? Q.Gold : Q.Jade;
            if (maxRank) cultivationRate.text = Q.Labels.RealmComplete;
            else if (ready) cultivationRate.text = Q.Labels.ContinueAfter;
            else
            {
                double minutes = (realm.Required - state.Progress) / Math.Max(1, realm.PerMinute);
                string duration = minutes < 60 ? Math.Ceiling(minutes) + Q.Labels.Minute : Math.Ceiling(minutes / 60) + Q.Labels.Hour;
                cultivationRate.text = "自然修炼  +" + realm.PerMinute.ToString("N0") + "/分钟    ·    距圆满约" + duration;
            }
            breakthroughButton.interactable = ready && !CultivationProgress.Busy;
            breakthroughButton.GetComponentInChildren<TMP_Text>().text = maxRank ? Q.Labels.FullRealm : ready ? Q.Labels.Breakthrough : Q.Labels.Waiting;
            for (int i = 0; i < pillButtons.Length; i++)
            {
                var pill = GameConfig.CultivationPillCfg.Rows[i];
                state.Pills.TryGetValue(pill.CfgID, out int count);
                pillStocks[i].text = "×" + count;
                pillGains[i].text = "修为 +" + pill.Gain.ToString("N0");
                bool usable = count > 0 && !ready && !maxRank;
                pillButtons[i].interactable = usable && !CultivationProgress.Busy;
                pillButtons[i].GetComponentInChildren<TMP_Text>().text = count == 0 ? Q.Labels.Consumed : maxRank || ready ? Q.Labels.Complete : Q.Labels.Use;
            }
            nextCultivationRefresh = Time.unscaledTime + 1f;
        }

        private void UseCultivationPill(int id) => CultivationProgress.Request(JourneyAction.JourneyUsePill, id);

        private void BreakthroughCultivation() => CultivationProgress.Request(JourneyAction.JourneyBreakthrough);
    }
}
