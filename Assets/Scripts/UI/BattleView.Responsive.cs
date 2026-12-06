using UnityEngine;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private bool _wideBattleLayout;

        private void UpdateBattleDesignLayout()
        {
            if (_referenceDesign == null || !(_referenceDesign.parent is RectTransform parent)) return;
            Rect safe = Screen.safeArea;
            float width = parent.rect.width * safe.width / Mathf.Max(1, Screen.width);
            float height = parent.rect.height * safe.height / Mathf.Max(1, Screen.height);
            if (width <= 0 || height <= 0) return;
            bool wide = width > height * 1.15f;
            var designSize = wide ? new Vector2(1672, 941) : new Vector2(941, 1672);
            float scale = Mathf.Max(.01f, Mathf.Min(width / designSize.x, height / designSize.y));
            _referenceDesign.sizeDelta = designSize;
            _referenceDesign.localScale = Vector3.one * scale;
            _referenceDesign.anchoredPosition = new Vector2(
                (safe.center.x / Mathf.Max(1, Screen.width) - .5f) * parent.rect.width,
                (safe.center.y / Mathf.Max(1, Screen.height) - .5f) * parent.rect.height);
            // Controls use the full safe height, with a dedicated navigation footer.
            // The scene camera still covers the entire screen behind this frame.
            var frameSize = new Vector2(width / scale - 32f, height / scale - 32f - QuietInkUI.BackFooterHeight);
            bool changed = _wideBattleLayout != wide || _hudFrame == null ||
                (_hudFrame.sizeDelta - frameSize).sqrMagnitude > .01f;
            _wideBattleLayout = wide;
            if (!changed || _hudFrame == null) return;

            _hudFrame.sizeDelta = frameSize;
            _hudFrame.anchoredPosition = new Vector2(0f, QuietInkUI.BackFooterHeight * .5f);
            float w = frameSize.x, h = frameSize.y;
            float logWidth = Mathf.Min(w - FanWidth - 20f, wide ? 590f : 550f);
            _logPlate.anchoredPosition = new Vector2(0, -(h - 86f));
            _logPlate.sizeDelta = new Vector2(logWidth, 86f);
            LayoutBattleRecoveryControl();
            if (_control != null) RebuildInputButtons();
            LayoutReferenceFormation();
        }

        private void LayoutBattleRecoveryControl()
        {
            if (_logPlate == null || _hudFrame == null) return;
            _logPlate.gameObject.SetActive(!(_onTrail && _trailSite < 0) &&
                (_inputPanel == null || _battleRecoveryControl != null || _showCombatLog));
            float width = _logPlate.rect.width;
            if (_battleStatusText != null)
                _battleStatusText.rectTransform.sizeDelta = new Vector2(width - (_battleRecoveryControl != null ? 240f : 40f), 76f);
            if (_battleRecoveryControl == null) return;
            var rect = (RectTransform)_battleRecoveryControl.transform;
            rect.SetParent(_logPlate, false);
            rect.anchoredPosition = new Vector2(width - 210f, -7f);
            rect.sizeDelta = new Vector2(200f, 72f);
            var text = rect.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (text != null) StretchAcross(text.rectTransform, 8f, 8f);
        }
    }
}
