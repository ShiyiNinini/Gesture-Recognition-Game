using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Editor-only comparison. Production shader, scene, frosted capture and APK unchanged.
public static class QuestLiquidGlassStudy
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Field(QuestGallerySpatial ui, string name) => typeof(QuestGallerySpatial).GetField(name, Private).GetValue(ui);
    static void Invoke(QuestGallerySpatial ui, string name) => typeof(QuestGallerySpatial).GetMethod(name, Private).Invoke(ui, null);
    public static void Preview()
    {
        const string output = "Builds/LiquidGlassStudy";
        Directory.CreateDirectory(output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Study camera").AddComponent<Camera>();
        camera.tag = "MainCamera";camera.transform.position = new Vector3(0,1.6f,0);
        camera.fieldOfView = 58;camera.nearClipPlane = .05f;camera.farClipPlane = 90;
        var target = new RenderTexture(2400,1350,24);target.Create();camera.targetTexture = target;
        var ui = new GameObject("Study gallery").AddComponent<QuestGallerySpatial>();
        Invoke(ui,"Start");ui.Recenter();
        var anchor = (Transform)Field(ui,"anchor");anchor.gameObject.SetActive(false);
        camera.Render();RenderTexture.active = target;
        var backdrop = new Texture2D(2400,1350,TextureFormat.RGB24,true);
        backdrop.ReadPixels(new Rect(0,0,2400,1350),0,0);backdrop.Apply(true);
        backdrop.wrapMode=TextureWrapMode.Clamp;backdrop.filterMode=FilterMode.Trilinear;
        Shader.SetGlobalTexture("_GlassStudyBackdrop",backdrop);
        Shader.SetGlobalVector("_GlassStudyBackdrop_TexelSize",new Vector4(1f/2400,1f/1350,2400,1350));
        anchor.gameObject.SetActive(true);
        var state=(GallerySpatialState)Field(ui,"state");state.Favorites.Clear();state.Favorites.Add(0);state.Favorites.Add(2);state.Favorites.Add(4);state.Navigate(GallerySpatialState.Section.Favorites);
        Invoke(ui,"Render");
        var images=anchor.GetComponentsInChildren<Image>(true);
        foreach(string page in new[]{"details","welcome","immersive"})
        {
            foreach(string name in new[]{"detail","welcome","guide","immersive"})
            {
                var rect=(RectTransform)Field(ui,name);
                rect.gameObject.SetActive(name==(page=="details"?"detail":page));
                var group=rect.GetComponent<CanvasGroup>();if(group!=null)group.alpha=1;
            }
            Capture(camera,target,output+"/"+page+"-current.png");
            foreach(var image in images)
            {
                if(image.material==null||image.material.shader.name!="Quest/GalleryGlass")continue;
                var original=image.material;var study=new Material(Shader.Find("Quest/EditorStudy/LiquidGlass"));
                foreach(string prop in new[]{"_RectSize","_Color"})study.SetVector(prop,original.GetVector(prop));
                foreach(string prop in new[]{"_Radius","_TintAlpha","_Highlight"})study.SetFloat(prop,original.GetFloat(prop));
                study.SetFloat("_BodyOpacity",.72f);study.SetFloat("_FrostLOD",5.3f);study.SetFloat("_RimStrength",.28f);
                image.material=study;
            }
            Capture(camera,target,output+"/"+page+"-candidate.png");
            // Rebuild original materials for the next page, without touching asset files.
            foreach(var image in images)
            {
                if(image.material==null||image.material.shader.name!="Quest/EditorStudy/LiquidGlass")continue;
                var study=image.material;var original=new Material(Resources.Load<Shader>("QuestGalleryGlass"));
                foreach(string prop in new[]{"_RectSize","_Color"})original.SetVector(prop,study.GetVector(prop));
                foreach(string prop in new[]{"_Radius","_TintAlpha","_Highlight"})original.SetFloat(prop,study.GetFloat(prop));
                image.material=original;
            }
        }
        camera.targetTexture=null;RenderTexture.active=null;
        UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(backdrop);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Debug.Log("U21_GLASS_STUDY: comparison generated; editor only; no APK build");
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
                var mesh=new Mesh();vertices.FillMesh(mesh);
                renderer.SetMesh(mesh);renderer.materialCount=1;renderer.SetMaterial(Graphic.defaultGraphicMaterial,0);renderer.SetTexture(Texture2D.whiteTexture);
            }
        }
        camera.Render();RenderTexture.active=target;
        var png=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        png.ReadPixels(new Rect(0,0,target.width,target.height),0,0);png.Apply();File.WriteAllBytes(path,png.EncodeToPNG());UnityEngine.Object.DestroyImmediate(png);
    }
}
