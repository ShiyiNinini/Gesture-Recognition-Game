using System.Collections.Generic;
using UnityEngine;

// Real geometry throughout: no photographic walls or furniture billboards.
public sealed class QuestGalleryEnvironment : MonoBehaviour
{
    readonly List<Material> materials=new List<Material>();
    readonly List<Mesh> meshes=new List<Mesh>();
    readonly Dictionary<string,Material> palette=new Dictionary<string,Material>();
    const float Floor=-1.60f;
    bool importedBackground;
    public void Place(Camera camera,Vector3 forward)
    {
        transform.SetPositionAndRotation(camera.transform.position,Quaternion.LookRotation(forward,Vector3.up));
        if(transform.childCount==0) BuildRoom();
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=importedBackground?new Color(.18f,.19f,.20f):new Color(.73f,.84f,.89f);
    }
    Material Mat(string key,Color color,float surface=0)
    {
        if(palette.TryGetValue(key,out var m))return m;
        m=new Material(Resources.Load<Shader>("QuestGalleryRoom")){name=key,color=color};
        m.SetFloat("_Surface",surface);materials.Add(m);palette.Add(key,m);return m;
    }
    Material Stone=>Mat("Warm travertine",new Color(.77f,.68f,.54f),3);
    Material FloorStone=>Mat("Warm taupe floor",new Color(.49f,.42f,.34f),3);
    Material Plaster=>Mat("Ivory lime plaster",new Color(.88f,.81f,.68f),4);
    Material Wall=>Mat("Warm taupe plaster",new Color(.25f,.205f,.17f),4);
    Material Wood=>Mat("Oak",new Color(.48f,.31f,.17f),1);
    Material Fabric=>Mat("Ivory boucle",new Color(.91f,.85f,.74f),2);
    Material Dark=>Mat("Bronze",new Color(.17f,.14f,.11f));
    Material Gold=>Mat("Warm indirect light",new Color(1,.78f,.43f),5);
    GameObject Group(string name,Vector3 position,float yaw=0)
    {
        var g=new GameObject(name);g.transform.SetParent(transform,false);g.transform.localPosition=position;g.transform.localRotation=Quaternion.Euler(0,yaw,0);return g;
    }
    GameObject MeshObject(string name,Mesh mesh,Material material,Transform parent,Vector3 position)
    {
        meshes.Add(mesh);var g=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        g.transform.SetParent(parent,false);g.transform.localPosition=position;
        g.GetComponent<MeshFilter>().sharedMesh=mesh;g.GetComponent<MeshRenderer>().sharedMaterial=material;return g;
    }
    void Box(string name,Vector3 p,Vector3 size,Material mat,Transform parent=null,float radius=0)
    {
        if(radius>0){MeshObject(name,Rounded(size,radius),mat,parent??transform,p);return;}
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent??transform,false);g.transform.localPosition=p;g.transform.localScale=size;
        Release(g.GetComponent<Collider>());g.GetComponent<Renderer>().sharedMaterial=mat;
    }
    Mesh Rounded(Vector3 size,float radius)
    {
        int n=8;var v=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var t=new List<int>();
        Vector3 half=size*.5f,inner=half-Vector3.one*Mathf.Min(radius,Mathf.Min(half.x,Mathf.Min(half.y,half.z))*.95f);
        Vector3[] axes={Vector3.right,Vector3.up,Vector3.forward};
        for(int face=0;face<6;face++)
        {
            int axis=face/2;float sign=face%2==0?1:-1;int a=(axis+1)%3,b=(axis+2)%3;int start=v.Count;
            for(int y=0;y<=n;y++)for(int x=0;x<=n;x++)
            {
                Vector3 q=axes[axis]*half[axis]*sign+axes[a]*Mathf.Lerp(-half[a],half[a],x/(float)n)+axes[b]*Mathf.Lerp(-half[b],half[b],y/(float)n);
                var c=new Vector3(Mathf.Clamp(q.x,-inner.x,inner.x),Mathf.Clamp(q.y,-inner.y,inner.y),Mathf.Clamp(q.z,-inner.z,inner.z));
                Vector3 normal=(q-c).normalized;v.Add(c+normal*(half[axis]-inner[axis]));normals.Add(normal);uv.Add(new Vector2(x/(float)n,y/(float)n));
            }
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {int k=start+y*(n+1)+x;Tri(t,v,normals,k,k+1,k+n+1);Tri(t,v,normals,k+1,k+n+2,k+n+1);}
        }
        var mesh=new Mesh{name="Rounded furniture"};mesh.SetVertices(v);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateBounds();return mesh;
    }
    static void Tri(List<int> t,List<Vector3> v,List<Vector3> n,int a,int b,int c)
    {if(Vector3.Dot(Vector3.Cross(v[b]-v[a],v[c]-v[a]),n[a]+n[b]+n[c])<0){int swap=b;b=c;c=swap;}t.Add(a);t.Add(b);t.Add(c);}
    void Turned(string name,Vector3 p,Vector2[] profile,Material mat,Transform parent=null,int sides=24)
    {
        var v=new List<Vector3>();var uv=new List<Vector2>();var t=new List<int>();
        for(int ring=0;ring<profile.Length;ring++)for(int j=0;j<=sides;j++)
        {float a=j*2*Mathf.PI/sides;v.Add(new Vector3(Mathf.Sin(a)*profile[ring].x,profile[ring].y,Mathf.Cos(a)*profile[ring].x));uv.Add(new Vector2(j/(float)sides,ring/(float)(profile.Length-1)));}
        for(int ring=0;ring<profile.Length-1;ring++)for(int j=0;j<sides;j++)
        {int k=ring*(sides+1)+j;t.Add(k);t.Add(k+1);t.Add(k+sides+1);t.Add(k+1);t.Add(k+sides+2);t.Add(k+sides+1);}
        var mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();MeshObject(name,mesh,mat,parent??transform,p);
    }
    void Cylinder(string name,Vector3 p,float radius,float height,Material mat,Transform parent=null)
    {Turned(name,p,new[]{new Vector2(0,0),new Vector2(radius,0),new Vector2(radius,height),new Vector2(0,height)},mat,parent);}
    void BuildRoom()
    {
        var imported=Resources.Load<GameObject>("GalleryBrutalistCorridor");
        if(imported!=null)
        {
            Instantiate(imported,transform,false);importedBackground=true;
            Debug.Log("U21_ROOM_3D: Blendkit Brutalist Concrete Corridor; baked background only");
            return;
        }
        Box("Travertine floor",new Vector3(0,Floor-.08f,1),new Vector3(10,.16f,12),FloorStone);
        Box("Oak ceiling",new Vector3(0,2.55f,1),new Vector3(10,.16f,12),Wood);
        Box("Feature wall",new Vector3(0,.45f,6.9f),new Vector3(10,4.1f,.20f),Wall);
        Box("Rear wall",new Vector3(0,.45f,-4.9f),new Vector3(10,4.1f,.20f),Wall);
        Box("Right wall",new Vector3(4.95f,.45f,1),new Vector3(.16f,4.1f,12),Wall);
        Box("Left window sill",new Vector3(-4.95f,Floor+.13f,1),new Vector3(.24f,.26f,12),Stone);
        Box("Window header",new Vector3(-4.95f,2.38f,1),new Vector3(.25f,.26f,12),Wood);
        for(int i=0;i<7;i++)Box("Full height window frame",new Vector3(-4.94f,.46f,-4.8f+i*1.95f),new Vector3(.13f,4,.095f),Dark);
        // Geometry beyond the open glazing gives stereo depth through the windows.
        Box("Outdoor terrace",new Vector3(-8,Floor-.13f,1),new Vector3(6,.14f,12),FloorStone);
        Box("Terrace parapet",new Vector3(-10.8f,Floor+.40f,1),new Vector3(.18f,.9f,12),Plaster);
        Landscape();
        for(int i=0;i<9;i++)Box("Oak ceiling seams",new Vector3(0,2.459f,-4.4f+i*1.3f),new Vector3(10,.004f,.012f),Dark);
        for(int i=0;i<11;i++)Box("Floor grout",new Vector3(-4.5f+i*.9f,Floor+.002f,1),new Vector3(.008f,.003f,12),Mat("Grout",new Color(.38f,.32f,.26f)));
        for(int i=0;i<12;i++)Box("Floor grout",new Vector3(0,Floor+.003f,-4.5f+i),new Vector3(10,.003f,.008f),palette["Grout"]);
        Box("Front cove glow",new Vector3(0,2.28f,6.75f),new Vector3(9.5f,.045f,.045f),Gold);
        Box("Rear cove glow",new Vector3(0,2.28f,-4.75f),new Vector3(9.5f,.045f,.045f),Gold);
        Box("Right cove glow",new Vector3(4.8f,2.28f,1),new Vector3(.045f,.045f,11.5f),Gold);
        Box("Front plinth",new Vector3(0,Floor+.12f,6.76f),new Vector3(9.6f,.22f,.16f),Stone);
        for(int i=0;i<8;i++)Box("Oak wall slat",new Vector3(3.5f+i*.16f,.42f,6.75f),new Vector3(.09f,3.9f,.08f),Wood);
        foreach(float x in new[]{-2.8f,0,2.8f})foreach(float z in new[]{-2.8f,2.2f,5.5f})Cylinder("Recessed ceiling light",new Vector3(x,2.438f,z),.065f,.008f,Gold);
        Box("Woven lounge rug",new Vector3(0,Floor+.035f,3.3f),new Vector3(7.5f,.065f,5.1f),Mat("Sand woven rug",new Color(.49f,.41f,.32f),2),null,.035f);
        Chair(new Vector3(3.10f,Floor,4.0f),-35);
        Chair(new Vector3(3.60f,Floor,1.5f),-65);
        SideTable(new Vector3(3.15f,Floor,2.55f));
        Plant(new Vector3(-3.7f,Floor,5.55f),1.95f,1);
        Plant(new Vector3(3.8f,Floor,5.85f),1.75f,3);
        Plant(new Vector3(-3.7f,Floor,-2.3f),1.9f,5);
        Bench(new Vector3(.4f,Floor,-3.75f));
        // Subtle contact shadows are local transparent meshes, never image scenery.
        Shadow(new Vector3(3.1f,Floor+.006f,4),new Vector2(.85f,.85f));
        CombineStatic();
        Debug.Log("U21_ROOM_3D: minimal lounge ready; left sofa and central coffee table removed");
    }
    void Sofa(Vector3 pos,float yaw)
    {
        var p=Group("3D ivory sofa",pos,yaw).transform;
        Box("Oak floating base",new Vector3(0,.16f,0),new Vector3(2.65f,.24f,1.0f),Wood,p,.06f);
        Box("Sofa upholstered base",new Vector3(0,.36f,0),new Vector3(2.85f,.4f,1.14f),Fabric,p,.16f);
        for(int i=0;i<3;i++)Box("Seat cushion",new Vector3((i-1)*.86f,.60f,-.09f),new Vector3(.83f,.25f,.97f),Fabric,p,.12f);
        Box("Rounded backrest",new Vector3(0,.88f,.44f),new Vector3(2.7f,.90f,.34f),Fabric,p,.15f);
        foreach(float x in new[]{-1.35f,1.35f})Box("Rounded sofa arm",new Vector3(x,.73f,0),new Vector3(.38f,.67f,1.15f),Fabric,p,.18f);
        Box("Ochre cushion",new Vector3(-.62f,.86f,.23f),new Vector3(.52f,.51f,.20f),Mat("Ochre textile",new Color(.55f,.31f,.12f),2),p,.08f);
        Box("Linen cushion",new Vector3(.48f,.88f,.22f),new Vector3(.56f,.54f,.19f),Mat("Linen textile",new Color(.80f,.73f,.61f),2),p,.08f);
    }
    void Chair(Vector3 pos,float yaw)
    {
        var p=Group("3D boucle lounge chair",pos,yaw).transform;
        Cylinder("Chair oak foot",Vector3.zero,.43f,.18f,Wood,p);
        Box("Chair seat",new Vector3(0,.47f,-.03f),new Vector3(1.06f,.58f,1.00f),Fabric,p,.26f);
        Box("Chair curved back",new Vector3(0,.89f,.33f),new Vector3(1.02f,.86f,.40f),Fabric,p,.19f);
        foreach(float x in new[]{-.47f,.47f})Box("Chair arm",new Vector3(x,.73f,.02f),new Vector3(.30f,.61f,.91f),Fabric,p,.14f);
    }
    void CoffeeTable(Vector3 pos)
    {
        var p=Group("3D round travertine coffee table",pos).transform;
        Cylinder("Stone pedestal",Vector3.zero,.43f,.45f,Stone,p);
        Turned("Beveled round tabletop",new Vector3(0,.44f,0),new[]{new Vector2(0,0),new Vector2(.96f,0),new Vector2(1.04f,.045f),new Vector2(1.04f,.10f),new Vector2(.98f,.14f),new Vector2(0,.14f)},Stone,p,40);
        Box("Art book",new Vector3(.38f,.61f,.10f),new Vector3(.35f,.055f,.25f),Mat("Book ochre",new Color(.39f,.27f,.18f)),p,.014f);
        Box("Second art book",new Vector3(.35f,.66f,.08f),new Vector3(.32f,.035f,.24f),Plaster,p,.012f);
        Turned("Ceramic bowl",new Vector3(-.43f,.58f,-.2f),new[]{new Vector2(.06f,0),new Vector2(.13f,.02f),new Vector2(.23f,.10f),new Vector2(.21f,.11f),new Vector2(.07f,.035f),new Vector2(0,.035f)},Wood,p);
        Turned("Table vase",new Vector3(-.13f,.58f,.20f),new[]{new Vector2(0,0),new Vector2(.12f,0),new Vector2(.18f,.12f),new Vector2(.10f,.23f),new Vector2(.065f,.26f),new Vector2(.055f,.25f)},Plaster,p);
    }
    void SideTable(Vector3 pos)
    {
        var p=Group("Oak side table",pos).transform;
        for(int i=0;i<12;i++){float a=i*Mathf.PI*2/12;Box("Oak rib",new Vector3(Mathf.Sin(a)*.29f,.28f,Mathf.Cos(a)*.29f),new Vector3(.085f,.56f,.085f),Wood,p,.012f);}
        Cylinder("Side tabletop",new Vector3(0,.56f,0),.36f,.06f,Wood,p);
    }
    void Bench(Vector3 pos)
    {var p=Group("Rear upholstered bench",pos).transform;Box("Bench seat",new Vector3(0,.47f,0),new Vector3(2.0f,.18f,.65f),Fabric,p,.085f);foreach(float x in new[]{-.8f,.8f})Box("Bench leg",new Vector3(x,.21f,0),new Vector3(.09f,.42f,.48f),Wood,p);}
    void Plant(Vector3 pos,float height,int seed)
    {
        var p=Group("3D olive tree",pos).transform;
        Turned("Stone planter",Vector3.zero,new[]{new Vector2(0,0),new Vector2(.25f,0),new Vector2(.34f,.13f),new Vector2(.37f,.47f),new Vector2(.30f,.60f),new Vector2(.27f,.59f)},Stone,p);
        Cylinder("Planter soil",new Vector3(0,.55f,0),.26f,.018f,Mat("Soil",new Color(.19f,.15f,.10f)),p);
        Cylinder("Tree trunk",new Vector3(0,.57f,0),.025f,height,Wood,p);
        var leaves=Mat("Olive foliage",new Color(.37f,.43f,.23f),4);
        var v=new List<Vector3>();var t=new List<int>();var uv=new List<Vector2>();var rand=new System.Random(seed);
        for(int branch=0;branch<9;branch++)
        {
            float angle=(float)rand.NextDouble()*Mathf.PI*2,y=.75f+height*(.25f+.65f*branch/9f);Vector3 start=new Vector3(0,y,0),end=start+new Vector3(Mathf.Sin(angle)*.5f,.35f,Mathf.Cos(angle)*.5f);
            Vector3 direction=end-start;var stem=GameObject.CreatePrimitive(PrimitiveType.Cylinder);stem.name="Olive branch";stem.transform.SetParent(p,false);stem.transform.localPosition=(start+end)*.5f;stem.transform.localRotation=Quaternion.FromToRotation(Vector3.up,direction);stem.transform.localScale=new Vector3(.014f,direction.magnitude*.5f,.014f);Release(stem.GetComponent<Collider>());stem.GetComponent<Renderer>().sharedMaterial=Wood;
            for(int leaf=0;leaf<36;leaf++)
            {
                Vector3 center=Vector3.Lerp(start,end,leaf/35f)+new Vector3(((float)rand.NextDouble()-.5f)*.50f,((float)rand.NextDouble()-.5f)*.35f,((float)rand.NextDouble()-.5f)*.50f);
                float a=angle+leaf*2.4f;Vector3 axis=new Vector3(Mathf.Sin(a),.45f,Mathf.Cos(a)).normalized*.16f,side=Vector3.Cross(axis,Vector3.up).normalized*.055f;
                int k=v.Count;v.Add(center-axis);v.Add(center+side);v.Add(center+Vector3.up*.012f);v.Add(center-side);v.Add(center+axis);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one*.5f);uv.Add(Vector2.up);uv.Add(Vector2.one);
                int[] idx={0,1,2,1,4,2,4,3,2,3,0,2};foreach(int n in idx)t.Add(k+n);for(int j=0;j<idx.Length;j+=3){t.Add(k+idx[j]);t.Add(k+idx[j+2]);t.Add(k+idx[j+1]);}
            }
        }
        var mesh=new Mesh{name="Olive leaves"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();MeshObject("Leaf canopy",mesh,leaves,p,Vector3.zero);
    }
    void Landscape()
    {
        for(int layer=0;layer<3;layer++)
        {
            var v=new List<Vector3>();var t=new List<int>();int count=24;float x=-17-layer*9;
            for(int i=0;i<=count;i++){float z=-32+i*3;float y=2+layer*2+Mathf.Sin(i*.85f+layer)*1.9f+Mathf.Sin(i*1.7f)*.75f;v.Add(new Vector3(x,Floor-1,z));v.Add(new Vector3(x,y,z));}
            for(int i=0;i<count;i++){int k=i*2;t.Add(k);t.Add(k+1);t.Add(k+2);t.Add(k+2);t.Add(k+1);t.Add(k+3);t.Add(k+2);t.Add(k+1);t.Add(k);t.Add(k+3);t.Add(k+1);t.Add(k+2);}
            var mesh=new Mesh{name="Distant landscape"};mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();MeshObject("Mountain ridge "+layer,mesh,Mat("Mountain "+layer,new Color(.43f+layer*.08f,.55f+layer*.07f,.58f+layer*.07f)),transform,Vector3.zero);
        }
    }
    void Shadow(Vector3 p,Vector2 size)
    {
        var m=palette.ContainsKey("Contact shadow")?palette["Contact shadow"]:new Material(Resources.Load<Shader>("QuestGalleryContactShadow"));
        if(!palette.ContainsKey("Contact shadow")){palette.Add("Contact shadow",m);materials.Add(m);}
        var mesh=new Mesh{name="Soft contact shadow"};mesh.vertices=new[]{new Vector3(-size.x,0,-size.y),new Vector3(-size.x,0,size.y),new Vector3(size.x,0,-size.y),new Vector3(size.x,0,size.y)};mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.right,Vector2.one};mesh.triangles=new[]{0,1,2,2,1,3};mesh.RecalculateNormals();mesh.RecalculateBounds();MeshObject("Soft contact shadow",mesh,m,transform,p);
    }
    static void Release(Object value){if(value==null)return;if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}
    void CombineStatic()
    {
        var byMaterial=new Dictionary<Material,List<CombineInstance>>();
        foreach(var filter in GetComponentsInChildren<MeshFilter>())
        {
            var renderer=filter.GetComponent<MeshRenderer>();
            if(renderer==null||!renderer.enabled)continue;
            if(!byMaterial.TryGetValue(renderer.sharedMaterial,out var list)){list=new List<CombineInstance>();byMaterial.Add(renderer.sharedMaterial,list);}
            list.Add(new CombineInstance{mesh=filter.sharedMesh,transform=transform.worldToLocalMatrix*filter.transform.localToWorldMatrix});renderer.enabled=false;
        }
        foreach(var pair in byMaterial)
        {
            var mesh=new Mesh{name="Combined "+pair.Key.name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.CombineMeshes(pair.Value.ToArray(),true,true);mesh.RecalculateBounds();
            MeshObject(mesh.name,mesh,pair.Key,transform,Vector3.zero);
        }
    }
    void OnDestroy(){foreach(var m in materials)Release(m);foreach(var mesh in meshes)Release(mesh);}
}
