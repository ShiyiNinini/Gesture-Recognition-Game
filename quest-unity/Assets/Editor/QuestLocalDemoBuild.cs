using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class QuestLocalDemoBuild
{
    const string Folder="Assets/Scenes/GestureDemo/";
    static string PathFor(string name)=>Folder+name+".unity";
    static void Copy(string original,string name)
    {
        string target=PathFor(name);
        if(!File.Exists(target)&&!AssetDatabase.CopyAsset(PathFor(original),target))throw new Exception("Cannot copy "+original);
        EditorSceneManager.OpenScene(target);
    }
    static void Configure(bool reaction,bool hub)
    {
        foreach(var r in UnityEngine.Object.FindObjectsByType<QuestXRHandReader>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            var s=new SerializedObject(r);s.FindProperty("useLocalClassifier").boolValue=true;s.FindProperty("localReactionThumbsFallback").boolValue=reaction;
            s.FindProperty("streamToMac").boolValue=false;s.FindProperty("recordJsonl").boolValue=true;s.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach(var d in UnityEngine.Object.FindObjectsByType<QuestGestureDisplay>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(d);
        if(hub)
        {
            foreach(var g in UnityEngine.Object.FindObjectsByType<GestureReactionGameManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(g);
            foreach(var g in UnityEngine.Object.FindObjectsByType<QuestGalleryDemo>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(g);
            foreach(var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))c.gameObject.SetActive(false);
        }
        foreach(var g in UnityEngine.Object.FindObjectsByType<GestureReactionGameManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {var s=new SerializedObject(g);s.FindProperty("editorSimulation").boolValue=false;s.ApplyModifiedPropertiesWithoutUndo();}
        var nav=UnityEngine.Object.FindAnyObjectByType<QuestLocalDemoHub>();if(nav==null)nav=new GameObject("Local demo navigation").AddComponent<QuestLocalDemoHub>();nav.isHub=hub;
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }
    [MenuItem("FYP/Local Demo Hub/Prepare and Check")]
    public static void Prepare()
    {
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        LocalGestureMigrationChecks.Run();
        Copy("QuestGalleryDemo",QuestLocalDemoHub.GalleryScene);Configure(false,false);
        Copy("QuestReactionGame",QuestLocalDemoHub.ReactionScene);Configure(true,false);
        Copy("QuestReactionGame",QuestLocalDemoHub.HubScene);Configure(false,true);
        foreach(var name in new[]{QuestLocalDemoHub.HubScene,QuestLocalDemoHub.GalleryScene,QuestLocalDemoHub.ReactionScene})
        {
            EditorSceneManager.OpenScene(PathFor(name));
            var reader=UnityEngine.Object.FindObjectsByType<QuestXRHandReader>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if(reader.Length!=1||!reader[0].isActiveAndEnabled)throw new Exception("Expected one active reader in "+name);
            var s=new SerializedObject(reader[0]);
            if(!s.FindProperty("useLocalClassifier").boolValue||s.FindProperty("streamToMac").boolValue)throw new Exception("Nonlocal backend in "+name);
            if(UnityEngine.Object.FindObjectsByType<QuestLocalDemoHub>(FindObjectsSortMode.None).Length!=1)throw new Exception("Missing navigation in "+name);
        }
        if(Resources.Load<TextAsset>("GalleryArtworks/catalog")==null)throw new Exception("Missing Gallery catalog");
        var state=new GallerySpatialState(6);state.Enter();state.Move(1);state.Like(true);state.Back();
        if(state.Index!=1||!state.Favorites.Contains(1)||state.Immersive)throw new Exception("Gallery navigation check failed");
        Preview();EditorSceneManager.OpenScene(PathFor(QuestLocalDemoHub.HubScene));
        Debug.Log("LOCAL_HUB_CHECK: PASS three scenes, local backends, gallery state, reaction checks");
    }
    public static void Preview()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Preview camera").AddComponent<Camera>();camera.tag="MainCamera";
        var nav=new GameObject("Preview hub").AddComponent<QuestLocalDemoHub>();nav.isHub=true;
        typeof(QuestLocalDemoHub).GetMethod("Start",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(nav,null);
        typeof(QuestLocalDemoHub).GetMethod("Update",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(nav,null);
        nav.transform.Find("Demo navigation anchor").position=Vector3.forward*3;
        Canvas.ForceUpdateCanvases();
        foreach(var text in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
        {text.ForceMeshUpdate();if(text.isTextOverflowing)throw new Exception("Hub text overflow: "+text.text);}
        var rt=new RenderTexture(1440,1000,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(1440,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1440,1000),0,0);image.Apply();
        Directory.CreateDirectory("Builds/LocalHubQA");File.WriteAllBytes("Builds/LocalHubQA/hub.png",image.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
    }
    [MenuItem("FYP/Local Demo Hub/Build APK")]
    public static void Build()
    {
        Prepare();if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)throw new Exception("Select Android first");
        string oldId=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),oldName=PlayerSettings.productName;
        try
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.fyp.gesturehub.localtrial");PlayerSettings.productName="Gesture Demo Hub";
            Directory.CreateDirectory("Builds");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {scenes=new[]{PathFor(QuestLocalDemoHub.HubScene),PathFor(QuestLocalDemoHub.GalleryScene),PathFor(QuestLocalDemoHub.ReactionScene)},locationPathName="Builds/QuestLocalDemoHub.apk",target=BuildTarget.Android,options=BuildOptions.None});
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Hub APK build failed: "+report.summary.result);
            Debug.Log("LOCAL_HUB_BUILD: PASS com.fyp.gesturehub.localtrial");
        }
        finally{PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,oldId);PlayerSettings.productName=oldName;}
    }
}
