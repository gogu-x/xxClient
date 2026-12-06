using UnityEngine;

namespace XiuXian.Core
{
    [ExecuteAlways]
    public sealed class LobbyPortraitLayout : MonoBehaviour
    {
        public bool FullHeight;
        public float TopPadding;

        private void LateUpdate()
        {
            ApplyLayout();
        }

        public void ApplyLayout()
        {
            var rect = (RectTransform)transform;
            var parent = rect.parent as RectTransform;
            if (parent == null || Screen.width == 0 || Screen.height == 0) return;
            Rect safe = Screen.safeArea;
            float width = parent.rect.width * safe.width / Screen.width;
            float height = parent.rect.height * safe.height / Screen.height;
            if (width <= 0f || height <= 0f) return;
            float scale = Mathf.Min(width / 941f, height / 1672f);
            scale = Mathf.Max(.01f, scale);
            float designHeight = FullHeight ? height / scale : 1672f;
            float padding = FullHeight ? Mathf.Clamp(TopPadding, 0f, designHeight) : 0f;
            rect.localScale = Vector3.one * scale;
            rect.sizeDelta = new Vector2(941f, designHeight - padding);
            rect.anchoredPosition = new Vector2(
                (safe.center.x / Screen.width - .5f) * parent.rect.width,
                (safe.center.y / Screen.height - .5f) * parent.rect.height - padding * scale * .5f);
        }
    }
}
