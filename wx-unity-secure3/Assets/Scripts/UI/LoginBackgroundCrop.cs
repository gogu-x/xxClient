using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace XiuXian.Core
{
    // 只裁剪背景的采样区域，登录控件仍按整个屏幕布局。
    [RequireComponent(typeof(Image))]
    public sealed class LoginBackgroundCrop : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            var image = (Image)graphic;
            var sprite = image.overrideSprite;
            Rect screen = image.rectTransform.rect;
            if (sprite == null || screen.width <= 0 || screen.height <= 0) return;

            float screenAspect = screen.width / screen.height;
            float spriteAspect = sprite.rect.width / sprite.rect.height;
            float width = Mathf.Min(1f, screenAspect / spriteAspect);
            float height = Mathf.Min(1f, spriteAspect / screenAspect);
            Vector4 bounds = DataUtility.GetOuterUV(sprite);
            var center = new Vector2((bounds.x + bounds.z) / 2, (bounds.y + bounds.w) / 2);
            var vertex = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                vertex.uv0.x = center.x + (vertex.uv0.x - center.x) * width;
                vertex.uv0.y = center.y + (vertex.uv0.y - center.y) * height;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
