using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEditor.Build;
using UnityEngine;
using Fyp.LocalGestures;

public static class LocalGestureMigrationChecks
{
    const string Original="Assets/Scenes/GestureDemo/QuestReactionGame.unity";
    const string Trial="Assets/Scenes/GestureDemo/QuestReactionGameLocal.unity";
    [MenuItem("FYP/Local Classifier/Validate Integration")]
    public static void Run()
    {
        void Check(bool ok,string m){if(!ok)throw new Exception("LOCAL_CHECK: "+m);}
        var engine=new LocalGestureEngine();
        var empty=engine.Update(new InputFrame{FrameId=1,Time=1,Valid=false});
        Check(empty.Events.Length==0&&empty.States.Length==0,"Invalid input emitted a gesture");
        bool rejected=false;try{engine.Update(new InputFrame{FrameId=1,Time=1,Valid=false});}catch(ArgumentException){rejected=true;}
        Check(rejected,"Non-increasing input accepted");
        var go=new GameObject("Local classifier check");
        try
        {
            var bridge=go.AddComponent<QuestHandTcpBridge>();bridge.UseLocalClassifier=true;
            bridge.StartBridge();Check(bridge.IsLocalClassifier,"Local backend did not start");
            bridge.OfferLocalFrame(null,1,1,1,false,false,0);
            Check(bridge.WantsFrame(2,false),"Local backend stopped sampling");
            bridge.StopBridge();Check(!bridge.IsLocalClassifier&&!bridge.HasFreshResults,"Stop retained stale input");
        }
        finally{UnityEngine.Object.DestroyImmediate(go);}
        QuestReactionGameSetup.Check();
        Debug.Log("LOCAL_CHECK: PASS native backend lifecycle, invalid inputs, and reaction state checks");
    }
    [MenuItem("FYP/Local Classifier/Create Reaction Trial Scene")]
    public static void CreateTrial()
    {
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        if(!File.Exists(Trial)&&!AssetDatabase.CopyAsset(Original,Trial))throw new Exception("Cannot copy reaction scene");
        var scene=EditorSceneManager.OpenScene(Trial);
        foreach(var reader in UnityEngine.Object.FindObjectsByType<QuestXRHandReader>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            var so=new SerializedObject(reader);
            so.FindProperty("useLocalClassifier").boolValue=true;
            so.FindProperty("localReactionThumbsFallback").boolValue=true;
            so.FindProperty("streamToMac").boolValue=false;
            so.FindProperty("recordJsonl").boolValue=true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach(var manager in UnityEngine.Object.FindObjectsByType<GestureReactionGameManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            var so=new SerializedObject(manager);so.FindProperty("editorSimulation").boolValue=false;so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.SaveScene(scene);
        Debug.Log("LOCAL_TRIAL: created "+Trial+"; no TCP; real tracking required");
    }
    [MenuItem("FYP/Local Classifier/Build Reaction Trial APK")]
    public static void BuildTrial()
    {
        Run();CreateTrial();
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)throw new Exception("Select Android first");
        Directory.CreateDirectory("Builds");
        string oldId=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),oldName=PlayerSettings.productName;
        try
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.fyp.gesturereaction.localtrial");
            PlayerSettings.productName="Gesture Reaction Local Trial";
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Trial},locationPathName="Builds/QuestReactionLocalTrial.apk",target=BuildTarget.Android,options=BuildOptions.None});
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Trial APK build failed");
            Debug.Log("LOCAL_BUILD: PASS "+Path.GetFullPath("Builds/QuestReactionLocalTrial.apk"));
        }
        finally{PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,oldId);PlayerSettings.productName=oldName;}
    }
}
