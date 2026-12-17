using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class QuestReactionGameSetup
{
    const string ScenePath="Assets/Scenes/GestureDemo/QuestReactionGame.unity";
    [MenuItem("FYP/Reaction Game/Create or Open Scene")]
    public static void CreateOrOpen()
    {
        if(File.Exists(ScenePath)){EditorSceneManager.OpenScene(ScenePath);return;}
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene("Assets/Scenes/GestureDemo/QuestGalleryDemo.unity");
        // Save the copy before making changes to the gallery-derived hierarchy.
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),ScenePath,true);
        EditorSceneManager.OpenScene(ScenePath);
        foreach(var c in UnityEngine.Object.FindObjectsByType<QuestGalleryDemo>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(c);
        foreach(var c in UnityEngine.Object.FindObjectsByType<QuestGestureDisplay>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(c);
        foreach(var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))c.gameObject.SetActive(false);
        new GameObject("Gesture Reaction Game").AddComponent<GestureReactionGameManager>();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }
    [MenuItem("FYP/Reaction Game/Run State Checks")]
    public static void Check()
    {
        void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        var g=new GestureReactionSession(7){MinWait=1.5,MaxWait=1.5,CorrectHold=.1};
        g.Click(1,.01,.01);g.Tick(.1,true,true);g.Tick(.41,true,true);
        Assert(g.State==GestureReactionSession.Phase.Waiting,"Ready hold");
        g.Tick(1.90,true,true);Assert(g.State==GestureReactionSession.Phase.Waiting,"Minimum wait");
        g.Tick(1.92,true,true);Assert(g.State==GestureReactionSession.Phase.Recognizing,"Cue");
        g.Sample(1,1.8,g.Target,1.92);Assert(g.ScoresMs.Count==0,"Old result scored");
        g.Sample(2,1.93,g.Target,1.94);g.Sample(3,2.05,g.Target,2.06);
        Assert(g.State==GestureReactionSession.Phase.Success&&g.ScoresMs.Count==1,"Correct stable result");
        g.Click(2,2,2.1);Assert(g.State==GestureReactionSession.Phase.Success,"Old click skipped success");
        g.Click(3,2.11,2.12);Assert(g.State==GestureReactionSession.Phase.Preparing,"Continue");
        double t=3;long frame=10,evt=4;
        while(g.ScoresMs.Count<5)
        {
            g.Tick(t,true,true);g.Tick(t+.31,true,true);g.Tick(t+1.82,true,true);
            g.Sample(frame++,t+1.83,g.Target,t+1.84);g.Sample(frame++,t+1.95,g.Target,t+1.96);
            Assert(g.State==GestureReactionSession.Phase.Success,"Round did not finish");
            g.Click(evt++,t+2,t+2.01);t+=3;
        }
        Assert(g.State==GestureReactionSession.Phase.Results,"Final click results");
        Assert(new System.Collections.Generic.HashSet<string>(g.Targets).Count==5,"Duplicate targets");
        g.Click(evt++,t,t);g.Tick(t+.1,true,true);g.Tick(t+.5,true,true);g.Tick(t+.6,false,false);
        Assert(g.State==GestureReactionSession.Phase.Preparing,"Tracking loss recovery");
        for(int seed=0;seed<100;seed++)
        {
            var trial=new GestureReactionSession(seed){MinWait=1.5,MaxWait=3};
            trial.Click(1,.01,.01);trial.Tick(.1,true,true);trial.Tick(.41,true,true);
            trial.Tick(1.90,true,true);
            Assert(trial.State==GestureReactionSession.Phase.Waiting,"Random wait below minimum");
            trial.Tick(3.42,true,true);
            Assert(trial.State==GestureReactionSession.Phase.Recognizing,"Random wait above maximum");
            trial.Sample(1,3.43,trial.Target,3.44);
            trial.Sample(2,3.48,"wrong",3.49);
            trial.Sample(3,3.5,trial.Target,3.51);
            Assert(trial.ScoresMs.Count==0,"Wrong gesture did not reset stability");
            trial.Tick(3.52,false,false);
            Assert(trial.State==GestureReactionSession.Phase.Preparing&&trial.ScoresMs.Count==0,"Interrupted round scored");
        }
        var direct=new GestureReactionSession(1){MinWait=1.5,MaxWait=1.5,CorrectHold=0};
        direct.Click(1,.01,.01);direct.Tick(.1,true,true);direct.Tick(.41,true,true);direct.Tick(1.92,true,true);
        direct.Sample(1,1.80,direct.Target,1.925);
        Assert(direct.ScoresMs.Count==0,"Pre-cue stable result scored");
        direct.Sample(2,1.93,"wrong",1.94);
        Assert(direct.ScoresMs.Count==0,"Wrong active label scored");
        direct.Sample(3,1.95,direct.Target,1.97);
        Assert(direct.State==GestureReactionSession.Phase.Success,"Classifier active result incurred extra hold");
        Assert(Math.Abs(direct.ScoresMs[0]-50)<.001,"Score must use result arrival time, not source-frame time");
        Assert(!ReactionReadyPoseDetector.IsOpenPalm(new Vector3[21]),"Degenerate palm accepted");
        Debug.Log("REACTION_CHECK: PASS five rounds, min wait, stale frames/clicks, tracking recovery");
    }
    [MenuItem("FYP/Reaction Game/Build APK")]
    public static void BuildApk()
    {
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
            throw new InvalidOperationException("Select Android build target first.");
        if(!File.Exists(ScenePath))CreateOrOpen();
        ConfigureIcons();
        Directory.CreateDirectory("Builds");
        var target=UnityEditor.Build.NamedBuildTarget.Android;
        string originalId=PlayerSettings.GetApplicationIdentifier(target), originalName=PlayerSettings.productName;
        try
        {
            PlayerSettings.SetApplicationIdentifier(target,"com.fyp.gesturereaction");
            PlayerSettings.productName="Gesture Reaction";
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{ScenePath}, locationPathName="Builds/QuestReactionGame.apk",target=BuildTarget.Android,
                options=BuildOptions.None });
            if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new Exception("Reaction game APK build failed: "+report.summary.result);
            Debug.Log("REACTION_BUILD: success com.fyp.gesturereaction");
        }
        finally
        {
            PlayerSettings.SetApplicationIdentifier(target,originalId);
            PlayerSettings.productName=originalName;
        }
    }
    public static void Preview()
    {
        ConfigureIcons();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Preview camera").AddComponent<Camera>();camera.tag="MainCamera";
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.008f,.012f,.025f);
        var view=new GameObject("Preview UI").AddComponent<GestureReactionGameView>();
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        typeof(GestureReactionGameView).GetMethod("Awake",flags).Invoke(view,null);
        view.Recenter();
        Check();
        var game=new GestureReactionSession(1){MinWait=1.5,MaxWait=1.5};
        void Capture(string name)
        {
        view.Render(game,true,true,true);
        Canvas.ForceUpdateCanvases();
        foreach(var label in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
        {
            label.ForceMeshUpdate();
            if(label.isTextOverflowing)throw new Exception("Reaction text overflow: "+label.name+" in "+name);
        }
        var rt=new RenderTexture(1440,1000,24);camera.targetTexture=rt;camera.Render();
        RenderTexture.active=rt;var image=new Texture2D(1440,1000,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1440,1000),0,0);image.Apply();
        Directory.CreateDirectory("Builds/ReactionGameQA");File.WriteAllBytes("Builds/ReactionGameQA/"+name+".png",image.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
        }
        Capture("start");
        game.Click(1,.01,.01);Capture("preparing");
        game.Tick(.1,true,true);game.Tick(.41,true,true);Capture("waiting");
        game.Tick(1.92,true,true);Capture("target");
        string originalTarget=game.Targets[0];
        foreach(string gesture in new[]{"number_1","number_2","number_3","thumbs_up","thumbs_down"})
        {game.Targets[0]=gesture;Capture("target-"+gesture);}
        game.Targets[0]=originalTarget;
        game.Sample(1,1.93,game.Target,1.94);game.Sample(2,2.05,game.Target,2.06);Capture("success");
        game.Click(2,2.1,2.11);
        double t=3;long frame=3,evt=3;
        while(game.ScoresMs.Count<5)
        {
            game.Tick(t,true,true);game.Tick(t+.31,true,true);game.Tick(t+1.82,true,true);
            game.Sample(frame++,t+1.83,game.Target,t+1.84);game.Sample(frame++,t+1.95,game.Target,t+1.96);
            game.Click(evt++,t+2,t+2.01);t+=3;
        }
        Capture("results");
        Debug.Log("REACTION_PREVIEW: saved six states");
    }
    static void ConfigureIcons()
    {
        const string path="Assets/Resources/ReactionIcons/cartoon-hands-v1.png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        if(importer==null)throw new Exception("Missing approved cartoon atlas");
        importer.alphaIsTransparency=true;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Trilinear;importer.maxTextureSize=2048;
        var android=importer.GetPlatformTextureSettings("Android");android.overridden=true;android.maxTextureSize=2048;android.format=TextureImporterFormat.ASTC_4x4;importer.SetPlatformTextureSettings(android);importer.SaveAndReimport();
    }
    public static void ValidateAndBuild(){Preview();BuildApk();}
    public static void PrepareAndCheck(){Check();CreateOrOpen();Debug.Log("REACTION_SETUP: scene saved");}
}
