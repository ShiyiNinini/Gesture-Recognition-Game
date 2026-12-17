using System;
using System.IO;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class GestureReactionGameManager : MonoBehaviour
{
    [SerializeField, Min(0)] float minWaitSeconds=1.5f;
    [SerializeField, Min(0)] float maxWaitSeconds=3f;
    [SerializeField, Min(.05f)] float readyHoldSeconds=.3f;
    [SerializeField, Min(0)] float correctHoldSeconds=0f;
    [SerializeField, Min(1f)] float panelDistanceMeters=3f;
    [SerializeField] bool editorSimulation=true;
    [SerializeField] bool diagnosticTrace=false;
    ReactionLatencyTrace trace;
    GestureReactionSession game;
    GestureReactionGameView view;
    QuestXRHandReader reader;
    QuestHandTcpBridge bridge;
    long simulatedFrame, simulatedEvent;
    int connectionGeneration=-1;
    bool palm=true, saved;
    string simulatedGesture;
    double Now => Time.realtimeSinceStartupAsDouble;
    bool Simulation {
        get {
#if UNITY_EDITOR
            return editorSimulation;
#else
            return false;
#endif
        }
    }
    void Start()
    {
        game=new GestureReactionSession(Environment.TickCount);
        view=gameObject.AddComponent<GestureReactionGameView>();
        view.DistanceMeters=panelDistanceMeters;
        reader=FindAnyObjectByType<QuestXRHandReader>();
        if(diagnosticTrace){trace=gameObject.AddComponent<ReactionLatencyTrace>();trace.Initialize();}
    }
    void Update()
    {
        if(game==null)return;
        game.MinWait=minWaitSeconds; game.MaxWait=maxWaitSeconds;
        game.ReadyHold=readyHoldSeconds;game.CorrectHold=correctHoldSeconds;
        if(bridge==null&&reader!=null)
        { bridge=reader.GetComponent<QuestHandTcpBridge>(); if(bridge!=null){bridge.ResultReceived+=Receive;trace?.Bind(bridge);} }
        view.LocalClassifierTiming=bridge!=null&&bridge.IsLocalClassifier;
        bool fresh=reader!=null&&reader.HasFreshTracking&&bridge!=null&&bridge.HasFreshResults;
        bool ready=reader!=null&&reader.IsReactionReadyPose;
        if(Simulation)
        {
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;
            if(k!=null)
            {
                if(k.oKey.wasPressedThisFrame)palm=!palm;
                simulatedGesture=k.digit1Key.isPressed?"number_1":k.digit2Key.isPressed?"number_2":k.digit3Key.isPressed?"number_3":k.uKey.isPressed?"thumbs_up":k.dKey.isPressed?"thumbs_down":null;
                if(k.spaceKey.wasPressedThisFrame)game.Click(++simulatedEvent,Now,Now);
                fresh=!k.lKey.isPressed;
            }
            else fresh=true;
#endif
            ready=palm&&simulatedGesture==null;
        }
        var prior=game.State;int priorRound=game.Round;string priorTarget=game.Target;
        game.Tick(Now, fresh,ready);
        if(game.State!=prior)trace?.RecordGame("tick",game,prior,priorRound,priorTarget,null,Now);
        if(Simulation)game.Sample(++simulatedFrame,Now,simulatedGesture,Now);
        view.Render(game,Simulation,fresh,ready);
        trace?.RecordView(game);
        if(game.State==GestureReactionSession.Phase.Results&&!saved){Save();saved=true;}
        if(game.State!=GestureReactionSession.Phase.Results)saved=false;
    }
    void Receive(QuestHandTcpBridge.GestureSnapshot result)
    {
        if(Simulation||game==null||reader==null||!reader.HasFreshTracking){trace?.Ignored(result,"tracking_or_simulation");return;}
        double now=Now;
        var prior=game.State;int priorRound=game.Round;string priorTarget=game.Target;
        if(connectionGeneration!=bridge.ConnectionGeneration)
        { connectionGeneration=bridge.ConnectionGeneration;game.ResetInputHistory(now); }
        // Process events first: a click in the same snapshot as success cannot skip it.
        if(result.events!=null)foreach(var e in result.events)
            if(e.gesture=="single_click"&&now-result.timestamp_s<=.25&&result.timestamp_s<=now)
                game.Click(e.event_id,e.started_at_s,now);
        game.Sample(result.frame_id,result.timestamp_s,
            result.states!=null&&result.states.Length==1?result.states[0].gesture:null,now);
        trace?.RecordGame("receive",game,prior,priorRound,priorTarget,result,now);
    }
    [Serializable] class ScoreRecord
    { public string recordedUtc; public bool simulation; public string classifier_backend; public string metric="gesture_response_ms"; public string timing_policy="classifier_active_no_extra_hold_v2"; public string[] targets; public double[] responseMs; }
    void Save()
    {
        try
        {
            var r=new ScoreRecord {recordedUtc=DateTime.UtcNow.ToString("o"),simulation=Simulation,
                classifier_backend=bridge!=null&&bridge.IsLocalClassifier?"unity_csharp_v1":"python_tcp",
                timing_policy=bridge!=null&&bridge.IsLocalClassifier?"local_classifier_active_v1":"classifier_active_no_extra_hold_v2",
                targets=(string[])game.Targets.Clone(),responseMs=game.ScoresMs.ToArray()};
            File.AppendAllText(Path.Combine(Application.persistentDataPath,"gesture-reaction-results.jsonl"),JsonUtility.ToJson(r)+"\n");
        }
        catch(Exception e){Debug.LogWarning("REACTION: Could not save score: "+e.Message);}
    }
    void OnApplicationPause(bool paused){if(paused){trace?.Lifecycle("pause");game?.Interrupt(Now);}}
    void OnApplicationFocus(bool focused){if(!focused){trace?.Lifecycle("focus_lost");game?.Interrupt(Now);}}
    void OnDestroy(){if(bridge!=null)bridge.ResultReceived-=Receive;}
}
