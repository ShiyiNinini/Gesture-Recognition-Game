using UnityEngine;
using UnityEngine.UI;

public sealed class GalleryMenuIcon:MaskableGraphic
{
    public enum Kind {Home,Browse,Favorites,Info,Search,Share,Carousel,Point,Pinch,Swipe,Thumb}
    public Kind kind;public bool filled;
    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();
        switch(kind)
        {
            case Kind.Point: Circle(v,0,.18f,.16f);Circle(v,0,.18f,.28f);Line(v,.04f,.13f,.35f,-.35f);Line(v,.35f,-.35f,.25f,-.27f);break;
            case Kind.Pinch: Circle(v,-.12f,.16f,.12f);Line(v,-.02f,.18f,.18f,.30f);Line(v,.18f,.30f,.31f,.14f);Line(v,.31f,.14f,.31f,-.20f);Line(v,.31f,-.20f,.06f,-.36f);Line(v,.06f,-.36f,-.25f,-.10f);Line(v,-.25f,-.10f,-.10f,.06f);break;
            case Kind.Swipe: Line(v,-.42f,.08f,.42f,.08f);Line(v,-.42f,.08f,-.25f,.25f);Line(v,-.42f,.08f,-.25f,-.09f);Line(v,.42f,.08f,.25f,.25f);Line(v,.42f,.08f,.25f,-.09f);break;
            case Kind.Thumb: Box(v,-.40f,-.30f,-.22f,.04f);Line(v,-.22f,.04f,-.05f,.22f);Line(v,-.05f,.22f,-.05f,.40f);Line(v,-.05f,.40f,.08f,.40f);Line(v,.08f,.40f,.14f,.12f);Line(v,.14f,.12f,.36f,.12f);Line(v,.36f,.12f,.29f,-.30f);Line(v,.29f,-.30f,-.22f,-.30f);break;
            case Kind.Home: Line(v,-.42f,0,0,.38f);Line(v,0,.38f,.42f,0);Line(v,-.29f,.08f,-.29f,-.35f);Line(v,-.29f,-.35f,.29f,-.35f);Line(v,.29f,-.35f,.29f,.08f);Line(v,-.08f,-.35f,-.08f,-.1f);Line(v,-.08f,-.1f,.08f,-.1f);Line(v,.08f,-.1f,.08f,-.35f);break;
            case Kind.Browse: Circle(v,0,0,.4f);Line(v,-.18f,-.19f,-.08f,.12f);Line(v,-.08f,.12f,.20f,.22f);Line(v,.20f,.22f,.08f,-.09f);Line(v,.08f,-.09f,-.18f,-.19f);break;
            case Kind.Carousel: Box(v,-.27f,-.29f,.27f,.29f);Line(v,-.34f,-.22f,-.44f,-.22f);Line(v,-.44f,-.22f,-.44f,.22f);Line(v,-.44f,.22f,-.34f,.22f);Line(v,.34f,-.22f,.44f,-.22f);Line(v,.44f,-.22f,.44f,.22f);Line(v,.44f,.22f,.34f,.22f);break;
            case Kind.Share: Circle(v,-.3f,0,.12f);Circle(v,.3f,.3f,.12f);Circle(v,.3f,-.3f,.12f);Line(v,-.19f,.05f,.19f,.25f);Line(v,-.19f,-.05f,.19f,-.25f);break;
            case Kind.Favorites: if(filled){for(int i=0;i<64;i++){float a=i*Mathf.PI*2/64,b=(i+1)*Mathf.PI*2/64;var p=Heart(a)*rectTransform.rect.size;var q=Heart(b)*rectTransform.rect.size;int k=v.currentVertCount;v.AddVert(Vector2.zero,color,Vector2.zero);v.AddVert(p,color,Vector2.zero);v.AddVert(q,color,Vector2.zero);v.AddTriangle(k,k+1,k+2);}break;}for(int i=0;i<64;i++){float a=i*Mathf.PI*2/64,b=(i+1)*Mathf.PI*2/64;var p=Heart(a);var q=Heart(b);Line(v,p.x,p.y,q.x,q.y);}break;
            case Kind.Info: Circle(v,0,0,.4f);Line(v,0,-.22f,0,.08f);Line(v,0,.21f,0,.23f);break;
            case Kind.Search: Circle(v,-.07f,.07f,.27f);Line(v,.13f,-.13f,.4f,-.4f);break;
        }
    }
    static Vector2 Heart(float a){float s=Mathf.Sin(a);return new Vector2(16*s*s*s/36,(13*Mathf.Cos(a)-5*Mathf.Cos(2*a)-2*Mathf.Cos(3*a)-Mathf.Cos(4*a)+2)/36);}
    void Circle(VertexHelper v,float x,float y,float r){for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48,b=(i+1)*Mathf.PI*2/48;Line(v,x+Mathf.Cos(a)*r,y+Mathf.Sin(a)*r,x+Mathf.Cos(b)*r,y+Mathf.Sin(b)*r);}}
    void Box(VertexHelper v,float x,float y,float u,float w){Line(v,x,y,u,y);Line(v,u,y,u,w);Line(v,u,w,x,w);Line(v,x,w,x,y);}
    void Line(VertexHelper v,float x,float y,float u,float w)
    {
        var s=rectTransform.rect.size;Vector2 a=new Vector2(x*s.x,y*s.y),b=new Vector2(u*s.x,w*s.y),n=new Vector2(-(b-a).y,(b-a).x).normalized*1.05f;int k=v.currentVertCount;
        v.AddVert(a-n,color,Vector2.zero);v.AddVert(a+n,color,Vector2.zero);v.AddVert(b+n,color,Vector2.zero);v.AddVert(b-n,color,Vector2.zero);v.AddTriangle(k,k+1,k+2);v.AddTriangle(k,k+2,k+3);
    }
}
