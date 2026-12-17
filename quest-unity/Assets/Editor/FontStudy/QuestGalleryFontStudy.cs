using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Approval preview only: never modifies production components, font resources or APK.
public static class QuestGalleryFontStudy
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Field(QuestGallerySpatial ui,string name)=>typeof(QuestGallerySpatial).GetField(name,Private).GetValue(ui);
    static void Invoke(QuestGallerySpatial ui,string name)=>typeof(QuestGallerySpatial).GetMethod(name,Private).Invoke(ui,null);
    static TMP_FontAsset Font(string name)
    {
        var source=AssetDatabase.LoadAssetAtPath<Font>("Assets/Editor/FontStudy/Fonts/"+name+".ttf");
        if(source==null)throw new InvalidOperationException("Missing font: "+name);
        var font=TMP_FontAsset.CreateFontAsset(source);font.name=name;return font;
    }
    public static void Preview()
    {
        const string output="Builds/FontStudy";Directory.CreateDirectory(output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Font preview camera").AddComponent<Camera>();camera.tag="MainCamera";
        camera.transform.position=new Vector3(0,1.6f,0);camera.fieldOfView=58;camera.nearClipPlane=.05f;camera.farClipPlane=90;
        var target=new RenderTexture(2400,1350,24);target.Create();camera.targetTexture=target;
        var ui=new GameObject("Gallery font approval preview").AddComponent<QuestGallerySpatial>();Invoke(ui,"Start");ui.Recenter();
        var anchor=(Transform)Field(ui,"anchor");
        var state=(GallerySpatialState)Field(ui,"state");state.Favorites.Clear();state.Favorites.Add(0);state.Favorites.Add(2);state.Favorites.Add(4);state.Navigate(GallerySpatialState.Section.Favorites);Invoke(ui,"Render");
        var texts=anchor.GetComponentsInChildren<TMP_Text>(true);
        var original=texts.ToDictionary(t=>t,t=>new Snapshot(t));
        var regular=Font("Inter-Regular");var medium=Font("Inter-Medium");var serifRegular=Font("CormorantGaramond-Regular");var serifMedium=Font("CormorantGaramond-Medium");
        var buttons=new HashSet<Transform>();
        foreach(var button in (IEnumerable)Field(ui,"targets"))buttons.Add((Transform)button.GetType().GetField("rect").GetValue(button));
        var titles=(TMP_Text[])Field(ui,"carouselTitles");
        var artwork=(QuestGallerySpatial.Artwork[])Field(ui,"works");
        foreach(string page in new[]{"details","welcome","immersive","guide"})
        {
            foreach(string name in new[]{"detail","welcome","guide","immersive"})
            {
                var rect=(RectTransform)Field(ui,name);rect.gameObject.SetActive(name==(page=="details"?"detail":page));
                var group=rect.GetComponent<CanvasGroup>();if(group!=null)group.alpha=1;
            }
            Capture(camera,target,output+"/"+page+"-current.png");
            foreach(var text in texts)
            {
                text.font=buttons.Contains(text.transform.parent)?medium:regular;text.fontStyle=FontStyles.Normal;
                if(text.text=="Art Gallery")text.font=serifRegular;
            }
            ((TMP_Text)Field(ui,"title")).font=serifMedium;
            var added=new List<GameObject>();
            foreach(var title in titles)
            {
                var old=original[title];string[] parts=old.text.Split(new[]{'\n'},2);
                title.text=parts[0];title.font=serifMedium;title.rectTransform.sizeDelta=new Vector2(540,42);title.rectTransform.anchoredPosition=new Vector2(0,49);
                var obj=new GameObject("Artist and year typography preview",typeof(RectTransform));obj.transform.SetParent(title.transform.parent,false);
                var rect=(RectTransform)obj.transform;rect.sizeDelta=new Vector2(540,26);rect.anchoredPosition=new Vector2(0,12);
                var meta=obj.AddComponent<TextMeshProUGUI>();meta.font=regular;meta.text=parts.Length>1?System.Text.RegularExpressions.Regex.Replace(parts[1],"<[^>]*>",""):"";
                meta.fontSize=19;meta.color=title.color;meta.alignment=TextAlignmentOptions.Center;meta.raycastTarget=false;added.Add(obj);
            }
            Invoke(ui,"LayoutDetailText");Capture(camera,target,output+"/"+page+"-candidate.png");
            foreach(var obj in added)UnityEngine.Object.DestroyImmediate(obj);
            foreach(var pair in original)pair.Value.Restore(pair.Key);
            Invoke(ui,"LayoutDetailText");
        }
        camera.targetTexture=null;RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(target);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Debug.Log("U21_FONT_STUDY: Cormorant Garamond regular/medium + Inter regular/medium; preview only, no deployment");
    }
    sealed class Snapshot
    {
        public string text;public TMP_FontAsset font;FontStyles style;Vector2 size,position;
        public Snapshot(TMP_Text t){text=t.text;font=t.font;style=t.fontStyle;size=t.rectTransform.sizeDelta;position=t.rectTransform.anchoredPosition;}
        public void Restore(TMP_Text t){t.text=text;t.font=font;t.fontStyle=style;t.rectTransform.sizeDelta=size;t.rectTransform.anchoredPosition=position;}
    }
    static void Capture(Camera camera,RenderTexture target,string path)
    {
        Canvas.ForceUpdateCanvases();
        foreach(var icon in UnityEngine.Object.FindObjectsByType<GalleryMenuIcon>(FindObjectsSortMode.None))
        {
            var renderer=icon.GetComponent<CanvasRenderer>();if(renderer==null)renderer=icon.gameObject.AddComponent<CanvasRenderer>();
            using(var vertices=new VertexHelper())
            {
                typeof(GalleryMenuIcon).GetMethod("OnPopulateMesh",Private,null,new[]{typeof(VertexHelper)},null).Invoke(icon,new object[]{vertices});
                var mesh=new Mesh();vertices.FillMesh(mesh);renderer.SetMesh(mesh);renderer.materialCount=1;renderer.SetMaterial(Graphic.defaultGraphicMaterial,0);renderer.SetTexture(Texture2D.whiteTexture);
            }
        }
        camera.Render();RenderTexture.active=target;var png=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        png.ReadPixels(new Rect(0,0,target.width,target.height),0,0);png.Apply();File.WriteAllBytes(path,png.EncodeToPNG());UnityEngine.Object.DestroyImmediate(png);
    }
}
