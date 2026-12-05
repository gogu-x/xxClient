using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.Core
{
    /// <summary>Resolution-independent arrow for the shared return button.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class QuietInkBackplate : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect bounds=rectTransform.rect;
            float left=bounds.xMin,center=bounds.center.y;
            var tip=new Vector2(left+45,center);
            // Tapered strokes give the icon an ink-drawn silhouette.
            Stroke(mesh,tip,new Vector2(left+70,center+25),4.8f,1.8f);
            Stroke(mesh,tip,new Vector2(left+70,center-25),4.8f,1.8f);
            Stroke(mesh,new Vector2(left+48,center),new Vector2(left+112,center+2),5f,1.2f);
        }

        private void Stroke(VertexHelper mesh,Vector2 from,Vector2 to,float startWidth,float endWidth)
        {
            Vector2 direction=(to-from).normalized;
            Vector2 normal=new Vector2(-direction.y,direction.x)*.5f;
            int start=mesh.currentVertCount;
            Color32 vertexColor=color;
            mesh.AddVert(from-normal*startWidth,vertexColor,Vector2.zero);
            mesh.AddVert(from+normal*startWidth,vertexColor,Vector2.zero);
            mesh.AddVert(to+normal*endWidth,vertexColor,Vector2.zero);
            mesh.AddVert(to-normal*endWidth,vertexColor,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2);
            mesh.AddTriangle(start,start+2,start+3);
        }
    }
}
