using UnityEngine;
using UnityEngine.UI;

// A small native vector outline, independent of font glyph availability on Quest.
public sealed class GalleryHeartIcon : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();const int count=80;Vector2 size=rectTransform.rect.size;
        for(int i=0;i<count;i++)
        {
            Vector2 a=Point(i*Mathf.PI*2/count,size),b=Point((i+1)*Mathf.PI*2/count,size);
            Vector2 normal=new Vector2(-(b-a).y,(b-a).x).normalized*1.2f;int start=mesh.currentVertCount;
            mesh.AddVert(a-normal,color,Vector2.zero);mesh.AddVert(a+normal,color,Vector2.zero);
            mesh.AddVert(b+normal,color,Vector2.zero);mesh.AddVert(b-normal,color,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
        }
    }
    static Vector2 Point(float angle,Vector2 size)
    {
        float s=Mathf.Sin(angle);
        return new Vector2(16*s*s*s/36*size.x,(13*Mathf.Cos(angle)-5*Mathf.Cos(2*angle)-2*Mathf.Cos(3*angle)-Mathf.Cos(4*angle)+2)/36*size.y);
    }
}
