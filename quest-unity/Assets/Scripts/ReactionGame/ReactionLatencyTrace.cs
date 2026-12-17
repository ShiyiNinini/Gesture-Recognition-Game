using System;
using System.IO;
using UnityEngine;
using Fyp.LocalGestures;

// Opt-in observational trace. It does not inject poses, alter rules, or change the game state.
public sealed class ReactionLatencyTrace : MonoBehaviour
{
    [Serializable] sealed class Row
    {
        public string kind,phase,before,target,label,reason;
        public int match,round,unityFrame,segment;
        public long frame;
        public double at,captured,produced,cue,deltaMs,callbackMs;
        public bool valid;
        public double thumbCosine,thumbAngle,clearance,thumbPalm,thumbIndex;
        public double[] curl,extension;
    }
    StreamWriter writer;QuestHandTcpBridge bridge;
    string phase="Start",target="",renderKey="",pendingRender="";
    int match,round=1;double cue,lastFlush;bool failed;
    public void Initialize()
    {
        try
        {
            string folder=Path.Combine(Application.persistentDataPath,"ReactionTiming");Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".jsonl");
            writer=new StreamWriter(path);writer.AutoFlush=false;Application.onBeforeRender+=BeforeRender;
            Debug.Log("REACTION_TIMING: recording "+path+"; original rules and five-round game");Lifecycle("trace_start");
        }
        catch(Exception e){Fail(e);}
    }
    public void Bind(QuestHandTcpBridge value)
    {
        if(bridge==value)return;if(bridge!=null)bridge.LocalResultObserved-=Produced;
        bridge=value;if(bridge!=null)bridge.LocalResultObserved+=Produced;
    }
    static string Label(QuestHandTcpBridge.GestureSnapshot s)=>s?.states!=null&&s.states.Length==1?s.states[0].gesture:"none";
    Row New(string kind)=>new Row{kind=kind,at=Time.realtimeSinceStartupAsDouble,phase=phase,target=target,round=round,match=match,cue=cue,unityFrame=Time.frameCount,deltaMs=Time.unscaledDeltaTime*1000};
    void Produced(InputFrame input,QuestHandTcpBridge.GestureSnapshot output)
    {
        var row=New("produced");row.frame=input.FrameId;row.captured=input.Time;row.produced=output.producedAt;row.valid=input.Valid;row.segment=input.Segment;row.label=Label(output);
        if(input.Valid)try
        {
            var f=new Features(input,null);row.curl=f.Curl;row.extension=f.Extension;row.thumbCosine=f.ThumbUp;row.thumbAngle=f.ThumbAngle;row.clearance=f.Clearance;row.thumbPalm=f.ThumbPalm;row.thumbIndex=f.ThumbIndexTip;
        }catch(ArgumentException e){row.reason=e.Message;}
        Write(row);
    }
    public void RecordGame(string kind,GestureReactionSession game,GestureReactionSession.Phase before,int priorRound,string priorTarget,QuestHandTcpBridge.GestureSnapshot snapshot,double receivedAt)
    {
        if((before==GestureReactionSession.Phase.Start||before==GestureReactionSession.Phase.Results)&&game.State==GestureReactionSession.Phase.Preparing)match++;
        phase=game.State.ToString();round=game.Round;target=game.Target;cue=game.CueTime;
        var row=New(kind);row.before=before.ToString();row.round=priorRound;row.target=priorTarget;row.at=receivedAt;
        if(snapshot!=null){row.frame=snapshot.frame_id;row.captured=snapshot.timestamp_s;row.produced=snapshot.producedAt;row.label=Label(snapshot);}
        Write(row);
        if(before!=game.State)Debug.Log("REACTION_TIMING: match="+match+" round="+priorRound+" target="+priorTarget+" "+before+" -> "+game.State);
    }
    public void RecordView(GestureReactionSession game)
    {
        string key=match+"/"+game.State+"/"+game.Round+"/"+game.StateSince;
        if(renderKey==key)return;renderKey=key;pendingRender=key;
        var row=New("view_render_called");row.phase=game.State.ToString();row.target=game.Target;row.round=game.Round;Write(row);
    }
    void BeforeRender(){if(pendingRender=="")return;pendingRender="";Write(New("before_render_callback"));}
    public void Ignored(QuestHandTcpBridge.GestureSnapshot result,string reason)
    {var row=New("ignored");row.reason=reason;row.frame=result.frame_id;row.captured=result.timestamp_s;row.produced=result.producedAt;row.label=Label(result);Write(row);}
    public void Lifecycle(string reason){var row=New("lifecycle");row.reason=reason;Write(row);try{writer?.Flush();}catch(Exception e){Fail(e);}}
    void Write(Row row)
    {
        if(writer==null||failed)return;double start=Time.realtimeSinceStartupAsDouble;
        try{row.callbackMs=(start-row.at)*1000;writer.WriteLine(JsonUtility.ToJson(row));if(start-lastFlush>=2){writer.Flush();lastFlush=start;}}
        catch(Exception e){Fail(e);}
    }
    void Fail(Exception e){failed=true;Debug.LogError("REACTION_TIMING: trace failed "+e.Message);}
    void OnDestroy(){Application.onBeforeRender-=BeforeRender;if(bridge!=null)bridge.LocalResultObserved-=Produced;try{writer?.Dispose();}catch(Exception e){Debug.LogWarning(e.Message);}}
}
