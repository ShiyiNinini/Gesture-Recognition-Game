using System;
using System.Collections.Generic;

namespace Fyp.LocalGestures
{
    // Port of calibrated_meta_swipe.py + WristSwingRecognizer. World units below
    // are millimetres; angles are degrees; all clocks are input-frame seconds.
    sealed class LocalSwipeRule
    {
        sealed class Sample {public double T,A;public Point W;public Sample(double t,double a,Point w){T=t;A=a;W=w;}}
        readonly List<Sample> calibration=new List<Sample>();readonly Core core;
        double? reference,lastHeadTime;double lastHeadYaw;bool headValid;double headYaw;
        bool awaitingNeutral,hasCompleted;double? neutralSince;
        double returnOrigin,returnPeak,returnReadyAfter;
        public string State{get;private set;}public string Reason{get;private set;}
        public LocalSwipeRule(){core=new Core(this);Reset();}
        public void Reset()
        {
            reference=lastHeadTime=neutralSince=null;calibration.Clear();core.Reset();
            awaitingNeutral=hasCompleted=false;returnOrigin=returnPeak=returnReadyAfter=0;
            State="CALIBRATING";Reason="hold_natural_neutral";
        }
        bool Raw(Features f,out double yaw,out Point wrist,out string reason)
        {
            yaw=0;wrist=f.P[5];reason=null;
            if(!f.FingerValid){reason="invalid_finger_geometry";return false;}
            for(int i=0;i<4;i++)if(f.Curl[i]>.22||f.Extension[i]<.85){reason="swipe_fingers_not_extended";return false;}
            Point d=(f.P[8]+f.P[11]+f.P[14]+f.P[17])/4-f.P[5],n=Point.Cross(d,f.P[8]-f.P[17]);
            if(d.Length<1e-9||n.Length<1e-9){reason="degenerate_palm";return false;}
            d=d/d.Length;n=n/n.Length;
            if(Math.Abs(d.y)>.5){reason="fingers_not_horizontal";return false;}
            if(Math.Abs(n.y)>.75){reason="palm_not_vertical";return false;}
            if(!headValid){reason="head_pose_unavailable";return false;}
            yaw=MathEx.Wrap(Math.Atan2(d.x,d.z)*180/Math.PI-headYaw);return true;
        }
        bool Measure(Features f,out double angle,out Point wrist,out string reason)
        {
            bool ok=Raw(f,out angle,out wrist,out reason);if(!ok)return false;
            angle=MathEx.Wrap(angle-reference.Value);
            if(Math.Abs(angle)>110){reason="hand_points_backwards_relative_to_neutral";return false;}return true;
        }
        Recognition CoreUpdate(Features f)
        {
            string previousState=core.State,previousReason=core.Reason;
            var result=core.Update(f);
            if(previousReason=="await_outward_side"&&core.Reason=="reversal")
            {core.State="READY";core.Reason="retry_outward_after_return";core.Pending=null;}
            bool outsideOrigin=core.Pending.HasValue&&Math.Abs(core.OriginAngle)>30;
            bool outsideRest=core.State=="READY"&&!core.Pending.HasValue&&Math.Abs(core.SmoothAngle)>30&&
                (previousState!="READY"||Math.Abs(core.HasVelocity?core.Velocity:0)<=20);
            if(outsideOrigin||outsideRest){core.Wait("return_to_calibrated_neutral");return null;}
            if(result!=null&&core.Direction*core.RawAngle<(hasCompleted?20:10))
            {core.State="MOVING";core.Reason="await_outward_side";return null;}
            return result;
        }
        public Recognition Update(Features f,bool validHead,double yawHead)
        {
            headValid=validHead&&MathEx.Finite(yawHead);headYaw=yawHead;
            if(!headValid)
            {core.Reset();calibration.Clear();lastHeadTime=null;neutralSince=null;State="WAIT_HEAD";Reason="head_pose_unavailable";return null;}
            double t=f.Time;
            double? previousTime=lastHeadTime;double previousYaw=lastHeadYaw;lastHeadTime=t;lastHeadYaw=headYaw;
            if(previousTime.HasValue&&t>previousTime.Value&&Math.Abs(MathEx.Wrap(headYaw-previousYaw))/(t-previousTime.Value)>45)
            {core.Reset();calibration.Clear();neutralSince=null;State="WAIT_STABLE";Reason="head_turning";return null;}
            if(!reference.HasValue)
            {
                if(!Raw(f,out double yaw,out Point wrist,out string reason)){calibration.Clear();Reason=reason;return null;}
                if(Math.Abs(yaw)>20){calibration.Clear();State="CALIBRATING";Reason="point_hand_forward_for_calibration";return null;}
                if(calibration.Count>0&&(t<=calibration[calibration.Count-1].T||t-calibration[calibration.Count-1].T>.25))calibration.Clear();
                calibration.Add(new Sample(t,yaw,wrist));while(calibration.Count>1&&calibration[1].T<=t-.5)calibration.RemoveAt(0);
                double min=double.PositiveInfinity,max=double.NegativeInfinity,total=0,travel=0;
                foreach(var s in calibration){double a=MathEx.Wrap(s.A-calibration[0].A);min=Math.Min(min,a);max=Math.Max(max,a);total+=a;travel=Math.Max(travel,(s.W-calibration[0].W).Length);}
                if(max-min>8||travel>30){calibration.Clear();calibration.Add(new Sample(t,yaw,wrist));Reason="keep_neutral_still";}
                else Reason="hold_natural_neutral";
                if(t-calibration[0].T+1e-12>=.5)
                {reference=MathEx.Wrap(calibration[0].A+total/calibration.Count);calibration.Clear();core.Reset();Reason="neutral_calibrated";State="WAIT_STABLE";}
                return null;
            }
            if(awaitingNeutral)
            {
                CoreUpdate(f);
                if(!Raw(f,out double yaw,out Point wrist,out string reason))neutralSince=null;
                else
                {
                    double angle=MathEx.Wrap(yaw-reference.Value);
                    if(Math.Abs(angle-returnOrigin)>Math.Abs(returnPeak-returnOrigin))returnPeak=angle;
                    double excursion=Math.Abs(returnPeak-returnOrigin),recovery=excursion-Math.Abs(angle-returnOrigin);
                    bool returned=Math.Abs(angle)<=45&&(Math.Abs(angle)<=30||recovery>=excursion*.6)&&recovery>=Math.Min(10,excursion*.4);
                    bool stable=core.HasVelocity&&Math.Abs(core.Velocity)<=20&&core.WristSpeed<=100;
                    if(returned&&stable)
                    {
                        if(!neutralSince.HasValue)neutralSince=t;
                        if(t-neutralSince.Value>=.20&&t>=returnReadyAfter)
                        {
                            awaitingNeutral=false;
                            if(Math.Abs(angle)>30){reference=MathEx.Wrap(reference.Value+angle);core.Shift(angle);}
                            core.Wait("returned_to_neutral");core.State="READY";neutralSince=null;
                        }
                    }
                    else neutralSince=null;
                }
                State=awaitingNeutral?"WAIT_NEUTRAL":"READY";Reason=awaitingNeutral?"return_to_neutral_and_hold":"returned_to_neutral";
                return null;
            }
            var result=CoreUpdate(f);
            if(result!=null)
            {hasCompleted=true;awaitingNeutral=true;neutralSince=null;returnOrigin=core.OriginAngle;returnPeak=core.RawAngle;returnReadyAfter=t+.45;}
            State=core.State;Reason=core.Reason;return result;
        }
        sealed class Core
        {
            readonly LocalSwipeRule owner;readonly List<Sample> history=new List<Sample>();
            public string State,Reason;public double? Pending;
            public double SmoothAngle,OriginAngle,RawAngle,Velocity,WristSpeed;public int Direction;public bool HasVelocity;
            Point smoothWrist,lastRawWrist,originWrist;double? lastTime,stableSince;
            double lastRawAngle,originTime,maxWrist,previousDelta,path,peak,cooldownUntil;
            public Core(LocalSwipeRule owner){this.owner=owner;}
            public void Reset(){State="WAIT_STABLE";Reason="reset";HasVelocity=false;history.Clear();lastTime=stableSince=Pending=null;Direction=0;cooldownUntil=0;}
            public void Wait(string reason){State="WAIT_STABLE";Reason=reason;stableSince=Pending=null;}
            public void Shift(double a){SmoothAngle-=a;RawAngle-=a;lastRawAngle-=a;foreach(var s in history)s.A-=a;}
            public Recognition Update(Features f)
            {
                if(!owner.Measure(f,out double angle,out Point wrist,out string reason)){Reset();Reason=reason;return null;}
                double t=f.Time;
                if(lastTime.HasValue)
                {
                    double delta=t-lastTime.Value;
                    if(delta<=0||delta>.25||Math.Abs(angle-lastRawAngle)>75||(wrist-lastRawWrist).Length>150){Reset();Reason="discontinuity";}
                }
                if(!lastTime.HasValue)
                {SmoothAngle=angle;smoothWrist=wrist;lastTime=t;lastRawAngle=angle;lastRawWrist=wrist;history.Add(new Sample(t,angle,wrist));return null;}
                double dt=t-lastTime.Value,alpha=1-Math.Exp(-dt/.04);
                SmoothAngle+=alpha*(angle-SmoothAngle);smoothWrist+=(wrist-smoothWrist)*alpha;
                lastTime=t;lastRawAngle=angle;lastRawWrist=wrist;
                history.Add(new Sample(t,SmoothAngle,smoothWrist));while(history.Count>2&&history[1].T<=t-.10)history.RemoveAt(0);
                var old=history[0];Velocity=(SmoothAngle-old.A)/(t-old.T);WristSpeed=(smoothWrist-old.W).Length/(t-old.T);RawAngle=angle;HasVelocity=true;
                if(State=="COOLDOWN"){if(t>=cooldownUntil)Wait("cooldown_finished");return null;}
                if(State=="WAIT_STABLE")
                {
                    if(Math.Abs(Velocity)<=20&&WristSpeed<=100){if(!stableSince.HasValue)stableSince=t;if(t-stableSince.Value>=.20){State="READY";Reason="stable";}}
                    else stableSince=null;return null;
                }
                if(State=="READY")
                {
                    int sign=Velocity>0?1:-1;if(Math.Abs(Velocity)<60){Pending=null;return null;}
                    if(!Pending.HasValue||sign!=Direction)
                    {Pending=t;Direction=sign;originTime=old.T;OriginAngle=old.A;originWrist=old.W;maxWrist=0;}
                    maxWrist=Math.Max(maxWrist,(wrist-originWrist).Length);
                    if(maxWrist>80){Wait("wrist_translation");return null;}
                    if(t-Pending.Value<.04)return null;
                    State="MOVING";Reason="start_confirmed";previousDelta=SmoothAngle-OriginAngle;path=Math.Abs(previousDelta);peak=Math.Max(0,Direction*previousDelta);
                }
                else{double delta=SmoothAngle-OriginAngle;path+=Math.Abs(delta-previousDelta);previousDelta=delta;}
                double diff=SmoothAngle-OriginAngle,duration=t-originTime,progress=Direction*diff;peak=Math.Max(peak,progress);
                maxWrist=Math.Max(maxWrist,(wrist-originWrist).Length);
                if(maxWrist>80)Wait("wrist_translation");
                else if(duration>.9)Wait("timeout");
                else if(peak-progress>8)Wait("reversal");
                else if(duration>=.12&&progress>=20&&progress/duration>=50&&Math.Abs(diff)/Math.Max(path,1e-9)>=.8)
                {State="COOLDOWN";Reason="completed";cooldownUntil=t+.45;return new Recognition{Gesture=Direction>0?"swipe_right":"swipe_left",StartedAt=originTime};}
                return null;
            }
        }
    }
}
