using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>Keeps page navigation inside the lower-left screen safe area.</summary>
    [ExecuteAlways]
    public sealed class MobileBackButtonLayout : MonoBehaviour
    {
        public Vector2 Margin = new Vector2(24f, 20f);

        private void LateUpdate() => ApplyLayout();

        public void ApplyLayout()
        {
            var rect = transform as RectTransform;
            var parent = rect != null ? rect.parent as RectTransform : null;
            if (parent == null || Screen.width <= 0 || Screen.height <= 0) return;
            var canvas = rect.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Screen.safeArea.min,
                camera, out var corner)) return;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = corner - parent.rect.min + Margin;
            if (rect.GetSiblingIndex() != parent.childCount - 1) rect.SetAsLastSibling();
        }
    }
}
