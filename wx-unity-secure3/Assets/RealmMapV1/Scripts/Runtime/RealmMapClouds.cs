using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.RealmMap
{
    public sealed class RealmMapClouds : RawImage
    {
        // Coordinates follow the map layout, measured from the top left.
        private static float CloudDepth(float x, float y)
        {
            float west = .50f - x + .024f * Mathf.Sin(y * 19f) + .009f * Mathf.Sin(y * 57f);
            float north = .52f - y + .024f * Mathf.Sin(x * 21f) + .009f * Mathf.Sin(x * 53f);
            float corner = Mathf.Max(.12f - Mathf.Abs(west - north), 0);
            return Mathf.Max(west, north) + corner * corner / .48f;
        }

        public static bool IsRevealed(float x, float y) => CloudDepth(x, y) < -.016f;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            const int divisions = 64;
            mesh.Clear();
            Rect rect = rectTransform.rect;
            for (int row = 0; row <= divisions; row++)
            {
                float y = (float)row / divisions;
                for (int col = 0; col <= divisions; col++)
                {
                    float x = (float)col / divisions;
                    Color tint = color;
                    tint.a *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.035f, .035f, CloudDepth(x, y)));
                    mesh.AddVert(new Vector3(rect.xMin + x * rect.width, rect.yMax - y * rect.height),
                        tint, new Vector2(x, 1 - y));
                    if (row == 0 || col == 0) continue;
                    int br = mesh.currentVertCount - 1, tr = br - divisions - 1;
                    mesh.AddTriangle(tr - 1, tr, br);
                    mesh.AddTriangle(tr - 1, br, br - 1);
                }
            }
        }
    }
}
