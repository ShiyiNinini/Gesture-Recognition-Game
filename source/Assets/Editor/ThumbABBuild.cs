using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class ThumbABBuild
{
    const string Scene="Assets/Scenes/GestureDemo/QuestThumbABTest.unity";
    [MenuItem("FYP/Thumb A-B Test/Build APK")]
    public static void Build()
    {
        LocalGestureMigrationChecks.Run();
        var targets=ThumbABTest.CreateTargets();if(targets.Length!=24||targets.Count(t=>t=="thumbs_up")!=10)throw new Exception("Invalid AB protocol");
        if(!File.Exists(Scene)&&!AssetDatabase.CopyAsset("Assets/Scenes/GestureDemo/QuestReactionGameLocal.unity",Scene))throw new Exception("Cannot create AB scene");
        EditorSceneManager.OpenScene(Scene);
        foreach(var g in UnityEngine.Object.FindObjectsByType<GestureReactionGameManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(g);
        foreach(var g in UnityEngine.Object.FindObjectsByType<QuestLocalDemoHub>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(g);
        foreach(var g in UnityEngine.Object.FindObjectsByType<QuestGestureDisplay>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(g);
        var readers=UnityEngine.Object.FindObjectsByType<QuestXRHandReader>(FindObjectsInactive.Include,FindObjectsSortMode.None);if(readers.Length!=1)throw new Exception("Expected one XR reader");
        var s=new SerializedObject(readers[0]);s.FindProperty("useLocalClassifier").boolValue=true;s.FindProperty("localReactionThumbsFallback").boolValue=true;s.FindProperty("streamToMac").boolValue=false;s.FindProperty("recordJsonl").boolValue=true;s.ApplyModifiedPropertiesWithoutUndo();
        if(UnityEngine.Object.FindAnyObjectByType<ThumbABTest>()==null)new GameObject("Thumb AB Test").AddComponent<ThumbABTest>();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        string id=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),name=PlayerSettings.productName;
        try
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.fyp.thumbab.trial");PlayerSettings.productName="Thumb A-B Test";
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},locationPathName="Builds/QuestThumbABTest.apk",target=BuildTarget.Android,options=BuildOptions.None});
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("AB build failed");Debug.Log("THUMB_AB_BUILD: PASS com.fyp.thumbab.trial");
        }
        finally{PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,id);PlayerSettings.productName=name;}
    }
    public static void Preview()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var cam=new GameObject("Preview camera").AddComponent<Camera>();cam.tag="MainCamera";
        var test=new GameObject("Test").AddComponent<ThumbABTest>();typeof(ThumbABTest).GetMethod("Start",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(test,null);
        test.transform.Find("Thumb AB panel").position=Vector3.forward*3;Canvas.ForceUpdateCanvases();
        foreach(var t in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None)){t.ForceMeshUpdate();if(t.isTextOverflowing)throw new Exception("AB text overflow: "+t.text);}
        var rt=new RenderTexture(1440,1000,24);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var img=new Texture2D(1440,1000,TextureFormat.RGB24,false);img.ReadPixels(new Rect(0,0,1440,1000),0,0);img.Apply();
        Directory.CreateDirectory("Builds/ThumbABQA");File.WriteAllBytes("Builds/ThumbABQA/start.png",img.EncodeToPNG());cam.targetTexture=null;RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(img);
    }
}
