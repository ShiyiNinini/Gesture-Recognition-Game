using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class ReactionTimingBuild
{
    [MenuItem("FYP/Reaction Timing/Build Diagnostic APK")]
    public static void Build()
    {
        LocalGestureMigrationChecks.Run();
        const string path="Assets/Scenes/GestureDemo/QuestReactionTiming.unity";
        if(!File.Exists(path)&&!AssetDatabase.CopyAsset("Assets/Scenes/GestureDemo/QuestReactionGameLocal.unity",path))throw new Exception("Cannot copy reaction scene");
        EditorSceneManager.OpenScene(path);
        foreach(var r in UnityEngine.Object.FindObjectsByType<QuestXRHandReader>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {var s=new SerializedObject(r);s.FindProperty("useLocalClassifier").boolValue=true;s.FindProperty("localReactionThumbsFallback").boolValue=true;s.FindProperty("streamToMac").boolValue=false;s.FindProperty("recordJsonl").boolValue=true;s.ApplyModifiedPropertiesWithoutUndo();}
        var managers=UnityEngine.Object.FindObjectsByType<GestureReactionGameManager>(FindObjectsInactive.Include,FindObjectsSortMode.None);if(managers.Length!=1)throw new Exception("Expected one manager");
        var so=new SerializedObject(managers[0]);so.FindProperty("diagnosticTrace").boolValue=true;so.FindProperty("editorSimulation").boolValue=false;so.FindProperty("correctHoldSeconds").floatValue=0;so.ApplyModifiedPropertiesWithoutUndo();EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        string id=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),name=PlayerSettings.productName;
        try
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.fyp.reactiontiming.trial");PlayerSettings.productName="Reaction Timing Test";
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{path},locationPathName="Builds/QuestReactionTiming.apk",target=BuildTarget.Android,options=BuildOptions.None});
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Timing build failed");Debug.Log("REACTION_TIMING_BUILD: PASS com.fyp.reactiontiming.trial");
        }
        finally{PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,id);PlayerSettings.productName=name;}
    }
}
