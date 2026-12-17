using UnityEngine;
using UnityEngine.UI;

// Approved six-icon cartoon atlas. No Single Click illustration.
public sealed class ReactionGameIcon : MaskableGraphic
{
    string symbol="wait";
    Texture2D atlas;
    int Tile
    {
        get {switch(symbol){case "number_1":return 0;case "number_2":return 1;case "number_3":return 2;case "thumbs_up":return 3;case "thumbs_down":return 4;case "palm":return 5;default:return -1;}}
    }
    public override Texture mainTexture => Tile>=0&&atlas!=null?atlas:Texture2D.whiteTexture;
    protected override void OnEnable()
    {base.OnEnable();atlas=Resources.Load<Texture2D>("ReactionIcons/cartoon-hands-v1");SetMaterialDirty();}
    public void Show(string value)
    {if(symbol==value)return;symbol=value;SetVerticesDirty();SetMaterialDirty();}
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();int tile=Tile;
        if(tile>=0&&atlas!=null)
        {
            var r=rectTransform.rect;float x=(tile%3)/3f,y=tile<3?.5f:0;
            vh.AddVert(new Vector2(r.xMin,r.yMin),color,new Vector2(x,y));
            vh.AddVert(new Vector2(r.xMin,r.yMax),color,new Vector2(x,y+.5f));
            vh.AddVert(new Vector2(r.xMax,r.yMax),color,new Vector2(x+1f/3,y+.5f));
            vh.AddVert(new Vector2(r.xMax,r.yMin),color,new Vector2(x+1f/3,y));
            vh.AddTriangle(0,1,2);vh.AddTriangle(2,3,0);
        }
        else if(symbol=="wait")for(int i=-1;i<=1;i++)Circle(vh,new Vector2(i*.25f,0),.045f);
    }
    void Circle(VertexHelper vh,Vector2 center,float radius)
    {
        int start=vh.currentVertCount;var r=rectTransform.rect;
        for(int i=0;i<24;i++)
        {float a=i*Mathf.PI*2/24;Vector2 p=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;vh.AddVert(r.center+p*Mathf.Min(r.width,r.height),color,Vector2.zero);}
        for(int i=1;i<23;i++)vh.AddTriangle(start,start+i,start+i+1);
    }
}
