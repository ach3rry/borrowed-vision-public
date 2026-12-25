using UnityEngine;
using UnityEngine.UI;

namespace Group9.MVD
{
    // 顶点只在画幅变化时重建，逐帧位移由 StoryInk 计算。
    public sealed class EndingPlate : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            const int cols=96, rows=40;
            var r=rectTransform.rect;
            for (int y=0;y<=rows;y++)
                for (int x=0;x<=cols;x++)
                {
                    var uv=new Vector2((float)x/cols,(float)y/rows);
                    mesh.AddVert(r.min+Vector2.Scale(r.size,uv),color,uv);
                    if(x==0 || y==0) continue;
                    int end=y*(cols+1)+x;
                    mesh.AddTriangle(end-cols-2,end-1,end);
                    mesh.AddTriangle(end-cols-2,end,end-cols-1);
                }
        }
    }
}
