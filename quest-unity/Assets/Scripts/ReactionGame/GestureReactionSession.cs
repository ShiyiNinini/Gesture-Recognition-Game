using System;
using System.Collections.Generic;

// Pure state machine: all times are Quest monotonic seconds, injected by caller.
public sealed class GestureReactionSession
{
    public enum Phase { Start, Preparing, Waiting, Recognizing, Success, Results }
    public Phase State { get; private set; }
    public readonly List<double> ScoresMs = new List<double>();
    public readonly string[] Targets = {"number_1", "number_2", "number_3", "thumbs_up", "thumbs_down"};
    public double MinWait = 1.5, MaxWait = 3, ReadyHold = .3, CorrectHold = .1;
    public int Round => ScoresMs.Count + 1;
    public string Target => Targets[Math.Min(ScoresMs.Count, Targets.Length-1)];
    public double CueTime { get; private set; }
    public double StateSince { get; private set; }
    public string Feedback { get; private set; } = "";
    readonly Random random;
    double readySince = -1, waitUntil, correctSince = -1, lastSample = -1;
    long lastFrame = -1, lastEvent = -1;
    public GestureReactionSession(int seed) { random = new Random(seed); }
    void Enter(Phase state, double now)
    { State = state; StateSince = now; correctSince = readySince = -1; Feedback = ""; }
    public void Click(long eventId, double startedAt, double now)
    {
        if (eventId <= lastEvent) return;
        lastEvent = eventId;
        if (startedAt <= StateSince) return;
        if (State == Phase.Start || State == Phase.Results)
        {
            ScoresMs.Clear();
            for (int i=Targets.Length-1; i>0; i--) { int j=random.Next(i+1); string t=Targets[i];Targets[i]=Targets[j];Targets[j]=t; }
            Enter(Phase.Preparing, now);
        }
        else if (State == Phase.Success)
            Enter(ScoresMs.Count == Targets.Length ? Phase.Results : Phase.Preparing, now);
    }
    public void Tick(double now, bool trackingAndServiceFresh, bool openPalm)
    {
        if (State == Phase.Start || State == Phase.Success || State == Phase.Results) return;
        if (!trackingAndServiceFresh)
        { Enter(Phase.Preparing, now); Feedback="Tracking or classifier unavailable"; return; }
        if (State == Phase.Preparing)
        {
            if (!openPalm) { readySince=-1; return; }
            if (readySince < 0) readySince=now;
            if (now-readySince >= ReadyHold)
            {
                Enter(Phase.Waiting, now);
                double min=Math.Max(0,MinWait);
                waitUntil=now+min+random.NextDouble()*(Math.Max(min,MaxWait)-min);
            }
        }
        else if (State == Phase.Waiting)
        {
            if (!openPalm) { Enter(Phase.Preparing,now); return; }
            if (now >= waitUntil) { Enter(Phase.Recognizing, now); CueTime=now; }
        }
        else if (State == Phase.Recognizing && lastSample >= CueTime && now-lastSample > .25)
            correctSince=-1;
    }
    public void Sample(long frameId, double capturedAt, string gesture, double now)
    {
        if (frameId <= lastFrame || capturedAt <= lastSample || capturedAt > now || now-capturedAt > .25) return;
        lastFrame=frameId;
        double gap=capturedAt-lastSample; lastSample=capturedAt;
        if (State != Phase.Recognizing || capturedAt <= CueTime) return;
        if (gesture != Target) { correctSince=-1; Feedback=gesture==null?"":"Try the shown gesture"; return; }
        Feedback="";
        if (correctSince < 0 || gap > .15) correctSince=capturedAt;
        if (capturedAt-correctSince < CorrectHold) return;
        ScoresMs.Add((now-CueTime)*1000);
        Enter(Phase.Success,now);
    }
    public void ResetInputHistory(double now)
    {
        lastEvent=lastFrame=-1;lastSample=-1;correctSince=-1;
        Interrupt(now);
    }
    public void Interrupt(double now)
    {
        if (State==Phase.Waiting || State==Phase.Preparing || State==Phase.Recognizing)
            Enter(Phase.Preparing,now);
    }
}
