using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

// Owned by QuestXRHandReader; all socket operations stay off Unity's main thread.
public sealed class QuestHandTcpBridge : MonoBehaviour
{
    private sealed class Session
    {
        public readonly object Gate = new object();
        public readonly ConcurrentQueue<string> Messages = new ConcurrentQueue<string>();
        public bool Running = true;
        public string Pending;
        public TcpClient Client;
        public Thread Worker;
    }
    public bool UseLocalClassifier { get; set; }
    public bool ReactionThumbsFallback { get; set; }
    private bool localRunning;
    private Fyp.LocalGestures.LocalGestureEngine localEngine;
    private readonly System.Collections.Generic.Queue<GestureSnapshot> localResults =
        new System.Collections.Generic.Queue<GestureSnapshot>();
    public bool IsLocalClassifier => localRunning;
    private Session session;
    private double nextSend;
    private bool wasValid;
    public string LastGesture { get; private set; }
    public event Action<string> GestureReceived;
    public string ActiveStaticGesture { get; private set; }
    public event Action<string> StaticGestureChanged;

    private void SetStaticGesture(string gesture)
    {
        if (ActiveStaticGesture == gesture) return;
        ActiveStaticGesture = gesture;
        Debug.Log("U21_STATE: " + (gesture ?? "none"));
        StaticGestureChanged?.Invoke(gesture);
    }

    [Serializable] public class EventData
    {
        public string gesture;
        public long event_id;
        public double timestamp_s;
        public double started_at_s;
    }
    [Serializable] public class GestureSnapshot
    {
        public long frame_id;
        public double timestamp_s;
        public EventData[] events;
        public EventData[] states;
        [NonSerialized] public double producedAt;
    }
    public event Action<GestureSnapshot> ResultReceived;
    // Optional diagnostics see the identical sampled input; production output stays unchanged.
    public event Action<Fyp.LocalGestures.InputFrame> LocalFrameObserved;
    public event Action<Fyp.LocalGestures.InputFrame,GestureSnapshot> LocalResultObserved;
    public int ConnectionGeneration { get; private set; }
    public double LastResultReceivedAt { get; private set; } = double.NegativeInfinity;
    public bool HasFreshResults => (session != null || localRunning) &&
        Time.realtimeSinceStartupAsDouble - LastResultReceivedAt < 0.5;

    [Serializable] private class ResultData
    {
        public string schema_version;
        public long frame_id;
        public double timestamp_s;
        public EventData[] events;
        public EventData[] states;
    }

    public void StartBridge()
    {
        StopBridge();
        nextSend = 0;
        wasValid = false;
        if (UseLocalClassifier)
        {
            localEngine = new Fyp.LocalGestures.LocalGestureEngine(ReactionThumbsFallback);
            localRunning = true;
            ConnectionGeneration++;
            Debug.Log("U21_LOCAL: started, reaction_fallback=" + ReactionThumbsFallback);
            return;
        }
        session = new Session();
        Session owner = session;
        owner.Worker = new Thread(() => Run(owner));
        owner.Worker.IsBackground = true;
        owner.Worker.Name = "Quest USB gesture bridge";
        owner.Worker.Start();
    }

    public void StopBridge()
    {
        localRunning = false;
        localEngine = null;
        localResults.Clear();
        Session owner = session;
        session = null;
        LastResultReceivedAt = double.NegativeInfinity;
        SetStaticGesture(null);
        if (owner == null) return;
        lock (owner.Gate)
        {
            owner.Running = false;
            owner.Pending = null;
            owner.Client?.Close();
            Monitor.PulseAll(owner.Gate);
        }
        // Closing the socket interrupts blocked I/O; do not wait on the render thread.
    }

    public bool WantsFrame(double timestamp, bool valid)
    {
        if (session == null && !localRunning) return false;
        return timestamp >= nextSend || (wasValid && !valid);
    }

    public void OfferFrame(string json, double timestamp, bool valid)
    {
        Session owner = session;
        if (owner == null) return;
        nextSend = Math.Max(nextSend + 1.0 / 30.0, timestamp);
        wasValid = valid;
        lock (owner.Gate)
        {
            if (!owner.Running) return;
            // Latest data wins under backpressure. Segment IDs on recovery
            // prevent motion from crossing loss even if an invalid frame is replaced.
            owner.Pending = json;
            Monitor.PulseAll(owner.Gate);
        }
    }

    // Called on Unity's main thread with fresh tracking-space metres. Never opens
    // a socket or serializes joint data in local mode; outputs retain the old API.
    public void OfferLocalFrame(Vector3[] points, long frameId, double timestamp,
        int segment, bool valid, bool headValid, float headYaw)
    {
        if (!localRunning || localEngine == null) return;
        nextSend = Math.Max(nextSend + 1.0 / 30.0, timestamp);
        wasValid = valid;
        var input = new Fyp.LocalGestures.InputFrame {
            FrameId=frameId, Time=timestamp, Segment=segment, Valid=valid,
            HeadValid=headValid, HeadYaw=headYaw };
        if (valid)
        {
            input.TrackingMetres = new Fyp.LocalGestures.Point[21];
            for (int i=0;i<21;i++) input.TrackingMetres[i] =
                new Fyp.LocalGestures.Point(points[i].x,points[i].y,points[i].z);
        }
        try
        {
            var result=localEngine.Update(input);
            var snapshot=new GestureSnapshot {frame_id=result.FrameId,
                timestamp_s=result.Timestamp, events=ConvertLocal(result.Events), states=ConvertLocal(result.States),producedAt=Time.realtimeSinceStartupAsDouble};
            localResults.Enqueue(snapshot);
            LocalFrameObserved?.Invoke(input);
            LocalResultObserved?.Invoke(input,snapshot);
        }
        catch (ArgumentException error)
        {
            localEngine.Reset();ConnectionGeneration++;SetStaticGesture(null);
            LastResultReceivedAt=double.NegativeInfinity;
            Debug.LogWarning("U21_LOCAL: input reset: "+error.Message);
        }
    }
    private static EventData[] ConvertLocal(Fyp.LocalGestures.Recognition[] values)
    {
        var output=new EventData[values.Length];
        for(int i=0;i<values.Length;i++)output[i]=new EventData {gesture=values[i].Gesture,
            event_id=values[i].EventId,timestamp_s=values[i].Timestamp,started_at_s=values[i].StartedAt};
        return output;
    }
    private void Publish(GestureSnapshot result)
    {
        LastResultReceivedAt=Time.realtimeSinceStartupAsDouble;
        ResultReceived?.Invoke(result);
        SetStaticGesture(result.states!=null&&result.states.Length==1?result.states[0].gesture:null);
        if(result.events==null)return;
        foreach(EventData gestureEvent in result.events)
        {
            LastGesture=gestureEvent.gesture;
            Debug.Log((localRunning?"U21_LOCAL_GESTURE: ":"U21_GESTURE: ")+LastGesture);
            GestureReceived?.Invoke(LastGesture);
        }
    }

    private static void Run(Session owner)
    {
        while (true)
        {
            TcpClient client;
            lock (owner.Gate)
            {
                if (!owner.Running) return;
                client = new TcpClient();
                owner.Client = client;
            }
            try
            {
                var connect = client.BeginConnect("127.0.0.1", 8765, null, null);
                using (connect.AsyncWaitHandle)
                {
                    if (!connect.AsyncWaitHandle.WaitOne(1500))
                        throw new IOException("USB TCP connect timed out");
                    client.EndConnect(connect);
                }
                client.NoDelay = true;
                client.ReceiveTimeout = 1500;
                client.SendTimeout = 1500;
                owner.Messages.Enqueue("connected");
                using (NetworkStream stream = client.GetStream())
                using (var reader = new StreamReader(stream, new UTF8Encoding(false)))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true })
                {
                    while (true)
                    {
                        string frame;
                        lock (owner.Gate)
                        {
                            while (owner.Running && owner.Pending == null)
                                Monitor.Wait(owner.Gate, 500);
                            if (!owner.Running) return;
                            frame = owner.Pending;
                            owner.Pending = null;
                        }
                        writer.WriteLine(frame);
                        string reply = reader.ReadLine();
                        if (reply == null) throw new IOException("Mac closed connection");
                        // Empty states clear a previously active static gesture.
                        // Queue every result snapshot, including states=[]/events=[].
                        owner.Messages.Enqueue(reply);
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is SocketException || error is ObjectDisposedException)
            {
                lock (owner.Gate)
                    if (!owner.Running) return;
                owner.Messages.Enqueue("reconnecting: " + error.Message);
            }
            finally
            {
                client.Close();
                lock (owner.Gate)
                    if (owner.Client == client) owner.Client = null;
            }
            lock (owner.Gate)
            {
                if (!owner.Running) return;
                Monitor.Wait(owner.Gate, 1000);
            }
        }
    }

    void Update()
    {
        if(localRunning)
        {
            while(localResults.Count>0) Publish(localResults.Dequeue());
            if(Time.realtimeSinceStartupAsDouble-LastResultReceivedAt>.25)SetStaticGesture(null);
            return;
        }
        Session owner = session;
        if (owner == null) return;
        while (owner.Messages.TryDequeue(out string message))
        {
            if (!message.StartsWith("{"))
            {
                if(message == "connected")ConnectionGeneration++;
                LastResultReceivedAt = double.NegativeInfinity;
                SetStaticGesture(null);
                Debug.Log("U21_TCP: " + message);
                continue;
            }
            ResultData result = JsonUtility.FromJson<ResultData>(message);
            if (result == null || result.schema_version != "gesture_result_v1") continue;
            Publish(new GestureSnapshot {frame_id=result.frame_id,
                timestamp_s=result.timestamp_s,events=result.events,states=result.states});
        }
    }

    void OnDisable() { StopBridge(); }
    void OnDestroy() { StopBridge(); }
}
