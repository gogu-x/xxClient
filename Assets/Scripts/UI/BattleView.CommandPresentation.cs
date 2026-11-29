using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private TMP_Text _basicActionDetail;
        private ScrollRect _choiceScroll;
        private readonly Dictionary<string, TMP_Text> _grantDetails = new();
        private readonly Dictionary<string, string> _grantLabels = new();

        private void RefreshActionDetail(double now, bool alive)
        {
            if (_basicActionDetail == null) return;
            double remaining = System.Math.Max(0d, _readyAt - now);
            bool stunned = _control != null && _unitVisuals.TryGetValue(_control.UnitId, out var unit) && unit.IsStunned;
            string text = !alive ? "已倒下" : stunned ? "眩晕中" : _pendingInput != null ? "等待回应" :
                remaining > 0d ? "冷却 " + remaining.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "秒" :
                _automatic ? "自动出手" : "点击出手";
            _basicActionDetail.enabled = !alive || stunned || _pendingInput != null || remaining > 0;
            if (_basicActionDetail.text != text) _basicActionDetail.text = text;
        }

        private RectTransform CreateChoiceViewport(float x, float availableWidth, float contentWidth, float height)
        {
            bool overflow = contentWidth > availableWidth;
            const float arrowWidth = 64f, gap = 6f;
            float inset = overflow ? arrowWidth + gap : 0f;
            var viewport = Q.Rect(_battleChoices, "Choices", x + inset, 0,
                Mathf.Min(contentWidth, availableWidth - inset * 2f), height);
            if (!overflow) return viewport;
            var previous = ReferenceControl(_battleChoices, "ScrollPrevious", "‹", x, 0, arrowWidth, height,
                () => PageBattleChoices(-1), 34);
            var next = ReferenceControl(_battleChoices, "ScrollNext", "›", x + availableWidth - arrowWidth, 0,
                arrowWidth, height, () => PageBattleChoices(1), 34);
            foreach (var button in new[] { previous, next })
            {
                button.image.sprite = HudArt("ToolMount");
                button.image.preserveAspect = true;
                button.image.color = Color.white;
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.rectTransform.anchoredPosition = Vector2.zero;
                label.rectTransform.sizeDelta = new Vector2(arrowWidth, height);
            }
            return viewport;
        }

        private void ConnectChoiceScroll(RectTransform viewport)
        {
            _choiceScroll = viewport.GetComponent<ScrollRect>();
            var previous = _battleChoices.Find("ScrollPrevious").GetComponent<Button>();
            var next = _battleChoices.Find("ScrollNext").GetComponent<Button>();
            var track = HudBlock(viewport, "ScrollTrack", 0, viewport.rect.height - 3f,
                viewport.rect.width, 3f, InkButton).rectTransform;
            var thumb = HudBlock(track, "Position", 0, 0,
                viewport.rect.width * viewport.rect.width / _choiceList.rect.width, 3f, Brass).rectTransform;
            void Refresh(Vector2 ignored)
            {
                float limit = Mathf.Max(0f, _choiceList.rect.width - viewport.rect.width);
                float offset = Mathf.Clamp(-_choiceList.anchoredPosition.x, 0f, limit);
                previous.interactable = offset > 1f;
                next.interactable = offset < limit - 1f;
                thumb.anchoredPosition = new Vector2(limit > 0f ? offset / limit *
                    (track.rect.width - thumb.rect.width) : 0f, 0f);
            }
            _choiceScroll.onValueChanged.AddListener(Refresh);
            Refresh(Vector2.zero);
        }

        private void PageBattleChoices(int direction)
        {
            if (_choiceScroll == null) return;
            SetChoiceOffset(-_choiceList.anchoredPosition.x + direction * _choiceScroll.viewport.rect.width * .8f);
        }

        private void SetChoiceOffset(float offset)
        {
            _choiceScroll.StopMovement();
            float limit = Mathf.Max(0f, _choiceList.rect.width - _choiceScroll.viewport.rect.width);
            _choiceList.anchoredPosition = new Vector2(-Mathf.Clamp(offset, 0f, limit), 0f);
            _choiceScroll.onValueChanged.Invoke(_choiceScroll.normalizedPosition);
        }

        private void RevealSelectedTarget()
        {
            if (_choiceScroll == null || _target == null || !_targetButtons.TryGetValue(_target, out var button)) return;
            var rect = (RectTransform)button.transform;
            float left = rect.anchoredPosition.x, right = left + rect.rect.width;
            float offset = -_choiceList.anchoredPosition.x, width = _choiceScroll.viewport.rect.width;
            if (left < offset) SetChoiceOffset(left);
            else if (right > offset + width) SetChoiceOffset(right - width);
        }
    }
}
