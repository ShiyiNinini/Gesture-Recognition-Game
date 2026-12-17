using System;
using System.IO;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Fyp.LocalGestures;

// Independent intended-pose protocol. Both classifiers see exactly the same sampled frame.
public sealed class ThumbABTest : MonoBehaviour
{
    enum Phase { Start,Ready,Window,Rest,Done }
    Phase phase;
    public static string[] CreateTargets()
    {
        var values=new List<string>();for(int i=0;i<10;i++)values.Add("thumbs_up");
        foreach(string t in new[]{"number_1","number_2","number_3","thumbs_down","open_palm","half_fist","relaxed_hand"}){values.Add(t);values.Add(t);}
        var random=new System.Random(3164);for(int i=values.Count-1;i>0;i--){int j=random.Next(i+1);string v=values[i];values[i]=values[j];values[j]=v;}return values.ToArray();
    }
    readonly string[] targets=CreateTargets();
    readonly LocalGestureEngine a=new LocalGestureEngine(true),b=new LocalGestureEngine(true,true);
    QuestXRHandReader reader;QuestHandTcpBridge bridge;
    TMP_FontAsset font;TMP_Text title,pose,status,footer,progress;
    Transform anchor;bool placed,failed;float trackedSince=-1;
    readonly List<UnityEngine.XR.XRNodeState> nodes=new List<UnityEngine.XR.XRNodeState>();
    StreamWriter trials,frames;string session;
    int index,attempt,aHits,bHits,aFalseTrials,bFalseTrials,completedPositive,completedNegative;
    double readySince=-1,waitUntil=-1,windowStart,restUntil,firstA=-1,firstB=-1;
    int validFrames,aUp,bUp;string lastA="none",lastB="none";
    double Now=>Time.realtimeSinceStartupAsDouble;
    string Target=>targets[Math.Min(index,targets.Length-1)];
    [Serializable] class Trial
    {
        public string session,target,status="completed",profileA="baseline",profileB="upward_index_middle_curl_032";
        public int trial,attempt,validFrames,aUpFrames,bUpFrames;
        public double cueTime,firstAUpMs,firstBUpMs,durationSeconds;
    }
    [Serializable] class Frame
    {
        public string phase,target,A,B;public int trial,attempt;public long frame;public double time;public bool valid;
        public double indexCurl,middleCurl,thumbUpCosine;
    }
    void Start()
    {
        reader=FindAnyObjectByType<QuestXRHandReader>();
        var source=Resources.Load<Font>("ReactionFonts/Inter-Regular");font=source!=null?TMP_FontAsset.CreateFontAsset(source):TMP_Settings.defaultFontAsset;
        anchor=new GameObject("Thumb AB panel").transform;anchor.SetParent(transform,false);
        var go=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas));go.transform.SetParent(anchor,false);
        var r=go.GetComponent<RectTransform>();r.sizeDelta=new Vector2(1440,1000);r.localScale=Vector3.one*.00165f;go.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
        title=Text(r,320,80,39);pose=Text(r,160,140,72);status=Text(r,-20,150,32);footer=Text(r,-240,150,25);progress=Text(r,-370,60,23);
        try
        {
            session=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N").Substring(0,8);
            string folder=Path.Combine(Application.persistentDataPath,"ThumbABTests");Directory.CreateDirectory(folder);
            trials=new StreamWriter(Path.Combine(folder,session+"_trials.jsonl"));frames=new StreamWriter(Path.Combine(folder,session+"_frames.jsonl"));
            Debug.Log("THUMB_AB: started session="+session+" trials=24; A=baseline B=upward index/middle 0.32");
        }
        catch(Exception e){RecordingFailure(e);}
        Render();
    }
    TMP_Text Text(Transform parent,float y,float h,float size)
    {
        var go=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);
        var t=go.GetComponent<TextMeshProUGUI>();t.rectTransform.sizeDelta=new Vector2(1380,h);t.rectTransform.anchoredPosition=new Vector2(0,y);t.font=font;t.fontSize=size;t.alignment=TextAlignmentOptions.Center;t.color=new Color(.93f,.95f,.92f);t.raycastTarget=false;return t;
    }
    void Update()
    {
        if(failed)return;
        if(bridge==null&&reader!=null){bridge=reader.GetComponent<QuestHandTcpBridge>();if(bridge!=null){bridge.LocalFrameObserved+=Observe;bridge.GestureReceived+=Gesture;}}
        var cam=Camera.main;
        if(!placed&&cam!=null)
        {
            bool tracked=false;UnityEngine.XR.InputTracking.GetNodeStates(nodes);foreach(var n in nodes)if(n.nodeType==UnityEngine.XR.XRNode.Head&&n.tracked){tracked=true;break;}
#if UNITY_EDITOR
            tracked=true;
#endif
            if(!tracked)trackedSince=-1;else if(trackedSince<0)trackedSince=Time.unscaledTime;
            else if(Time.unscaledTime-trackedSince>.7f){var forward=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up).normalized;if(forward.sqrMagnitude>.1f){anchor.SetPositionAndRotation(cam.transform.position+forward*3,Quaternion.LookRotation(forward));placed=true;}}
        }
        bool fresh=reader!=null&&reader.HasFreshTracking&&bridge!=null&&bridge.HasFreshResults;
        if(phase==Phase.Ready)
        {
            if(!fresh||!reader.IsReactionReadyPose){readySince=waitUntil=-1;}
            else if(readySince<0)readySince=Now;
            else if(Now-readySince>=.3)
            {
                if(waitUntil<0)waitUntil=Now+1.5;
                else if(Now>=waitUntil){phase=Phase.Window;windowStart=Now;attempt++;firstA=firstB=-1;validFrames=aUp=bUp=0;a.Reset();b.Reset();Debug.Log("THUMB_AB: cue trial="+(index+1)+" target="+Target);}
            }
        }
        else if(phase==Phase.Window)
        {
            if(!fresh){Finish("tracking_interrupted");phase=Phase.Ready;readySince=waitUntil=-1;}
            else if(Now-windowStart>=(Target=="thumbs_up"?5:3))
            {
                Finish("completed");if(Target=="thumbs_up"){completedPositive++;if(firstA>=0)aHits++;if(firstB>=0)bHits++;}
                else{completedNegative++;if(aUp>0)aFalseTrials++;if(bUp>0)bFalseTrials++;}
                index++;phase=index==targets.Length?Phase.Done:Phase.Rest;restUntil=Now+1.5;
            }
        }
        else if(phase==Phase.Rest&&Now>=restUntil){phase=Phase.Ready;readySince=waitUntil=-1;}
        Render();
    }
    void Gesture(string g)
    {
        if(g!="single_click"||failed||!placed)return;
        if(phase==Phase.Start){phase=Phase.Ready;readySince=waitUntil=-1;}
    }
    static string Label(Output o)=>o.States.Length==1?o.States[0].Gesture:"none";
    void Observe(InputFrame input)
    {
        if(failed)return;
        lastA=Label(a.Update(input));lastB=Label(b.Update(input));
        if(phase==Phase.Window&&input.Time>windowStart&&input.Valid)
        {
            validFrames++;
            if(lastA=="thumbs_up"){aUp++;if(firstA<0)firstA=(Now-windowStart)*1000;}
            if(lastB=="thumbs_up"){bUp++;if(firstB<0)firstB=(Now-windowStart)*1000;}
        }
        var row=new Frame{phase=phase.ToString(),target=phase==Phase.Window?Target:"",trial=index+1,attempt=attempt,frame=input.FrameId,time=input.Time,valid=input.Valid,A=lastA,B=lastB};
        if(input.Valid)try{var f=new Features(input,null);row.indexCurl=f.Curl[0];row.middleCurl=f.Curl[1];row.thumbUpCosine=f.ThumbUp;}catch(ArgumentException){}
        try{frames.WriteLine(JsonUtility.ToJson(row));}catch(Exception e){RecordingFailure(e);}
    }
    void Finish(string result)
    {
        try
        {
            var row=new Trial{session=session,target=Target,status=result,trial=index+1,attempt=attempt,validFrames=validFrames,aUpFrames=aUp,bUpFrames=bUp,cueTime=windowStart,firstAUpMs=firstA,firstBUpMs=firstB,durationSeconds=Now-windowStart};
            string json=JsonUtility.ToJson(row);trials.WriteLine(json);trials.Flush();frames.Flush();Debug.Log("THUMB_AB_TRIAL: "+json);
        }
        catch(Exception e){RecordingFailure(e);}
    }
    public void Render()
    {
        if(failed){title.text="RECORDING UNAVAILABLE";pose.text="Test stopped";status.text="Check device storage and logs.";return;}
        title.text=phase==Phase.Start?"THUMBS UP / A-B TEST":phase==Phase.Done?"TEST COMPLETE":"TRIAL "+(index+1)+" / "+targets.Length;
        pose.text=phase==Phase.Start?"Single Click to start":phase==Phase.Done?"Thank you":phase==Phase.Window?Target.ToUpperInvariant().Replace('_',' '):phase==Phase.Rest?"Rest":"Open your right palm";
        status.text=phase==Phase.Done?$"Thumbs Up detected: A {aHits}/{completedPositive}   B {bHits}/{completedPositive}\nControl trials with Thumbs Up: A {aFalseTrials}/{completedNegative}   B {bFalseTrials}/{completedNegative}"
            :phase==Phase.Window?$"A: {lastA}     B: {lastB}\n{Math.Max(0,(Target=="thumbs_up"?5:3)-(Now-windowStart)):F1}s remaining":phase==Phase.Ready?"Keep your palm open until the target appears":"A and B read the same hand at the same time";
        footer.text=phase==Phase.Window?"Hold the requested pose until the timer ends.\nHALF FIST: bend fingers halfway, thumb relaxed.\nRELAXED HAND: visible, naturally relaxed fingers."
            :phase==Phase.Done?"Results saved on this headset. Tell us when finished.\nDo not compare these times with the five-round game.":"24 trials · about 3 minutes\n10 Thumbs Up + 14 control poses\nKeep your right hand visible and use your natural pose.";
        progress.text="A: original     /     B: upward index + middle curl 0.32";
        foreach(var cam in Camera.allCameras){cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.045f,.065f,.055f);}
    }
    void RecordingFailure(Exception e){failed=true;Debug.LogError("THUMB_AB: recording failed "+e.Message);}
    void OnApplicationPause(bool paused)
    {
        if(!paused)return;if(phase==Phase.Window){Finish("paused");phase=Phase.Ready;}readySince=waitUntil=-1;
        trials?.Flush();frames?.Flush();
    }
    void OnDestroy()
    {
        if(bridge!=null){bridge.LocalFrameObserved-=Observe;bridge.GestureReceived-=Gesture;}trials?.Dispose();frames?.Dispose();
        if(font!=null&&font!=TMP_Settings.defaultFontAsset){if(font.material!=null)Destroy(font.material);foreach(var t in font.atlasTextures)if(t!=null)Destroy(t);Destroy(font);}
    }
}
