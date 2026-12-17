using System;
using System.Collections.Generic;

// Pure C#: no Unity, sockets, Python or inference runtime. Input is UmeTrack-21,
// Quest tracking-space metres. Double arithmetic matches the Python rule baseline.
namespace Fyp.LocalGestures
{
    public struct Point
    {
        public double x,y,z;
        public Point(double x,double y,double z){this.x=x;this.y=y;this.z=z;}
        public static Point operator +(Point a,Point b)=>new Point(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Point operator -(Point a,Point b)=>new Point(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Point operator *(Point a,double s)=>new Point(a.x*s,a.y*s,a.z*s);
        public static Point operator /(Point a,double s)=>a*(1/s);
        public double Length=>Math.Sqrt(Dot(this,this));
        public bool Finite=>MathEx.Finite(x)&&MathEx.Finite(y)&&MathEx.Finite(z);
        public static double Dot(Point a,Point b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        public static Point Cross(Point a,Point b)=>new Point(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
        public Point Unit(){double n=Length;if(n<1e-8||!MathEx.Finite(n))throw new ArgumentException("Degenerate bone");return this/n;}
    }
    public static class MathEx
    {
        public static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        public static double Clamp(double x,double lo,double hi)=>Math.Max(lo,Math.Min(hi,x));
        public static double Wrap(double x)=>x-360*Math.Floor((x+180)/360);
        public static double Angle(Point a,Point b,Point c)=>Math.Acos(Clamp(Point.Dot((a-b).Unit(),(c-b).Unit()),-1,1))*180/Math.PI;
    }
    public sealed class InputFrame
    {
        public long FrameId; public double Time; public int Segment; public int HandId=1;
        public string Handedness="right"; public bool Valid,HeadValid; public double HeadYaw;
        public Point[] TrackingMetres;
    }
    public sealed class Recognition
    {
        public string Gesture; public long EventId; public double Timestamp,StartedAt;
    }
    public sealed class Output
    {
        public long FrameId; public double Timestamp;
        public Recognition[] States=Array.Empty<Recognition>(),Events=Array.Empty<Recognition>();
    }
    public sealed class Features
    {
        public Point[] P; public readonly double[] Curl=new double[4],Extension=new double[4];
        public double Time,Width,ThumbAngle,ThumbPalm,ThumbIndexTip,ThumbPalmModel,Lateral,Clearance,ThumbUp;
        public double? PalmSpeed;
        public bool FingerValid=true,ThumbValid=true,BasisValid=true;
        public Features(InputFrame frame,Features previous)
        {
            Time=frame.Time; P=new Point[21];
            if(frame.TrackingMetres==null||frame.TrackingMetres.Length!=21)throw new ArgumentException("Expected 21 points");
            for(int i=0;i<21;i++){P[i]=frame.TrackingMetres[i]*1000;if(!P[i].Finite)throw new ArgumentException("Nonfinite point");}
            Width=(P[8]-P[17]).Length;if(Width<=1e-9)throw new ArgumentException("Palm scale");
            // Geometry extract_features validates this basis as well as finger bones.
            Point across=(P[8]-P[17]).Unit(),forward=P[11]-P[5];
            try{(forward-across*Point.Dot(forward,across)).Unit();}catch(ArgumentException){BasisValid=false;}
            try{
            for(int f=0;f<4;f++)
            {
                int a=8+f*3,b=a+1,c=a+2,d=f+1;
                Curl[f]=1-(MathEx.Angle(P[a],P[b],P[c])+MathEx.Angle(P[b],P[c],P[d]))/360;
                Extension[f]=(P[d]-P[a]).Length/((P[b]-P[a]).Length+(P[c]-P[b]).Length+(P[d]-P[c]).Length);
            }
            }catch(ArgumentException){FingerValid=false;}
            try{
            ThumbAngle=MathEx.Angle(P[6],P[7],P[0]);
            ThumbPalmModel=(P[0]-P[20]).Length/Width;
            Point centroid=(P[5]+P[8]+P[11]+P[14]+P[17])/5;
            ThumbPalm=(P[0]-centroid).Length/Width;ThumbIndexTip=(P[0]-P[1]).Length/Width;
            Lateral=Point.Dot(P[0]-P[8],P[8]-P[17])/(Width*Width);
            ThumbUp=(P[0]-P[6]).Unit().y;
            Clearance=double.PositiveInfinity;
            int[] chain={8,9,10,1};
            for(int i=0;i<3;i++)
            {
                Point edge=P[chain[i+1]]-P[chain[i]];double l2=Point.Dot(edge,edge)/(Width*Width);
                if(l2<=1e-12)throw new ArgumentException("Index skeleton collapsed");
                double t=MathEx.Clamp(Point.Dot(P[0]-P[chain[i]],edge)/Point.Dot(edge,edge),0,1);
                Clearance=Math.Min(Clearance,(P[0]-(P[chain[i]]+edge*t)).Length/Width);
            }
            }catch(ArgumentException){ThumbValid=false;}
            if(previous!=null&&Time>previous.Time)PalmSpeed=(P[20]-previous.P[20]).Length/(Time-previous.Time);
        }
    }
    sealed class NumberRule
    {
        string gesture;double started,lastMatch;bool active;
        public void Reset(){gesture=null;active=false;}
        public Recognition Update(Features f)
        {
            if(!f.FingerValid||!f.ThumbValid){Reset();return null;}
            int[] states=new int[4];bool ambiguous=false;
            for(int i=0;i<4;i++){states[i]=f.Curl[i]<=.18&&f.Extension[i]>=.90?1:f.Curl[i]>=.25&&f.Extension[i]<=.80?0:-1;ambiguous|=states[i]<0;}
            bool thumbOut=f.ThumbAngle>=150&&f.ThumbPalmModel>=.8&&f.Lateral>=.20;
            string raw=null;
            if(!ambiguous&&states[0]==1&&states[3]==0)
            {
                if(thumbOut){if(states[1]==1&&states[2]==0)raw="number_3";}
                else if(states[1]==0&&states[2]==0)raw="number_1";
                else if(states[1]==1&&states[2]==0)raw="number_2";
                else if(states[1]==1&&states[2]==1)raw="number_3";
            }
            if(raw==null){if(active&&ambiguous&&f.Time-lastMatch<=.10)return State();Reset();return null;}
            if(raw!=gesture){gesture=raw;started=f.Time;active=false;}
            lastMatch=f.Time;if(f.Time-started>=.15)active=true;
            return active?State():null;
        }
        Recognition State()=>new Recognition{Gesture=gesture,StartedAt=started};
    }
    sealed class ThumbsRule
    {
        string gesture;double started;bool active;double? diagonalSince;
        readonly bool reaction;
        readonly bool relaxedThumbsUp;
        public ThumbsRule(bool reaction,bool relaxedThumbsUp=false){this.reaction=reaction;this.relaxedThumbsUp=relaxedThumbsUp;}
        public void Reset(){gesture=null;active=false;diagonalSince=null;}
        public Recognition Update(Features f)
        {
            if(!f.FingerValid||!f.ThumbValid||!f.BasisValid){Reset();return null;}
            double q=f.ThumbUp;
            bool shape=f.ThumbPalm>=.75&&f.ThumbIndexTip>=.55;
            // Opt-in experiment: relax only upward poses and the first two fingers.
            // Downward poses and all production callers retain the original threshold.
            for(int i=0;i<4;i++)shape &= f.Curl[i]>=(relaxedThumbsUp&&q>=.20&&i<2?.32:.35)&&f.Extension[i]<=.8;
            bool gates=shape&&f.Clearance>=.35;
            string raw=null;
            if(gates)
            {
                if(q>=.70||(active&&gesture=="thumbs_up"&&q>=.60))raw="thumbs_up";
                else if(q<=-.70||(active&&gesture=="thumbs_down"&&q<=-.60)||q<=-.55)raw="thumbs_down";
                if(q>=(active&&gesture=="thumbs_up"?.50:.60))raw="thumbs_up";
            }
            if(raw!=null)
            {
                diagonalSince=null;
                if(raw!=gesture){gesture=raw;started=f.Time;active=false;}
                active=f.Time-started+1e-12>=.12;
                return active?new Recognition{Gesture=gesture,StartedAt=started}:null;
            }
            // ReactionThumbsRecognizer falls back only when the standard path
            // returned None, NOT while a standard proposal is still candidate.
            gesture=null;active=false;
            if(reaction&&shape&&q>=.20&&f.Clearance>=.28&&f.ThumbAngle>=150)
            {
                if(!diagonalSince.HasValue)diagonalSince=f.Time;
                if(f.Time-diagonalSince.Value+1e-12>=.12)return new Recognition{Gesture="thumbs_up",StartedAt=diagonalSince.Value};
            }
            else diagonalSince=null;
            return null;
        }
    }
    sealed class ClickRule
    {
        string state="disarmed";double? openSince,closedSince,lastClick;double pinchStarted,minDistance;
        bool confirmed;int closedSamples;
        readonly List<(double t,double d)> history=new List<(double,double)>();
        public void Reset(){state="disarmed";openSince=closedSince=lastClick=null;confirmed=false;closedSamples=0;history.Clear();}
        void Disarm(){state="disarmed";openSince=closedSince=null;confirmed=false;closedSamples=0;minDistance=double.PositiveInfinity;}
        bool FastTap()
        {
            if(history.Count<5)return false;int start=-1;
            for(int i=0;i<history.Count-1;i++)if(history[i].d>=.38)start=i;
            if(start<0||history.Count-start<5)return false;
            double duration=history[history.Count-1].t-history[start].t;if(duration<.06||duration>.45)return false;
            int valley=start;for(int i=start+1;i<history.Count;i++)if(history[i].d<history[valley].d)valley=i;
            if(history[valley].d>.25)return false;bool approach=false,rebound=false;
            for(int i=start;i<valley;i++){double d=history[i].d;approach|=d>.25&&d<.38;if(history[i+1].d-d>.05)return false;}
            for(int i=valley+1;i<history.Count;i++){double d=history[i].d;rebound|=d>.25&&d<.38;if(history[i-1].d-d>.05)return false;}
            return approach&&rebound;
        }
        public Recognition Update(Features f)
        {
            double now=f.Time,d=(f.P[0]-f.P[1]).Length/f.Width;bool open=d>=.38,closed=d<=.25;
            if(history.Count>0&&(now<=history[history.Count-1].t||now-history[history.Count-1].t>.25))history.Clear();
            history.Add((now,d));if(history.Count>24)history.RemoveAt(0);
            if(f.PalmSpeed.HasValue&&f.PalmSpeed.Value>300&&(closed||state=="pinched")){Disarm();history.Clear();return null;}
            if(state=="cooldown")
            {
                if(open){if(!openSince.HasValue)openSince=now;if(now-openSince.Value>=.12)state="ready";}
                else Disarm();return null;
            }
            if(state=="disarmed")
            {
                if(open){if(!openSince.HasValue)openSince=now;if(now-openSince.Value>=.12)state="ready";}else openSince=null;
                return null;
            }
            if(state=="ready")
            {
                if(!closed)return null;state="pinched";pinchStarted=now;closedSince=now;minDistance=d;confirmed=false;closedSamples=1;return null;
            }
            minDistance=Math.Min(minDistance,d);
            if(now-pinchStarted>.60){Disarm();return null;}
            if(closed)
            {
                if(!closedSince.HasValue){closedSince=now;closedSamples=0;}closedSamples++;
                if(now-closedSince.Value>=.04&&minDistance<=.22)confirmed=true;
            }
            else if(!confirmed)
            {
                if(open&&closedSince.HasValue&&closedSamples>=2&&now-closedSince.Value>=.04&&minDistance<=.22)confirmed=true;
                else{closedSince=null;closedSamples=0;}
            }
            if(open)
            {
                double started=pinchStarted;bool accepted=confirmed||FastTap();Disarm();
                if(!accepted){state="ready";return null;}
                if(lastClick.HasValue&&now-lastClick.Value<.25){state="ready";return null;}
                state="cooldown";lastClick=now;openSince=now;
                return new Recognition{Gesture="single_click",StartedAt=started};
            }
            return null;
        }
    }
    public sealed class LocalGestureEngine
    {
        readonly NumberRule number=new NumberRule();readonly ThumbsRule thumbs;readonly ClickRule click=new ClickRule();
        readonly LocalSwipeRule swipe=new LocalSwipeRule();
        Features previous;long lastFrame=-1,nextEvent=1;double lastTime=double.NegativeInfinity;
        int segment,hand;string handedness;
        public string SwipeState=>swipe.State;public string SwipeReason=>swipe.Reason;
        public LocalGestureEngine(bool reactionThumbsFallback=false,bool experimentalRelaxedThumbsUp=false){thumbs=new ThumbsRule(reactionThumbsFallback,experimentalRelaxedThumbsUp);}
        public void Reset(){ClearHand();lastFrame=-1;lastTime=double.NegativeInfinity;nextEvent=1;}
        void ClearHand(){previous=null;number.Reset();thumbs.Reset();click.Reset();swipe.Reset();}
        public Output Update(InputFrame frame)
        {
            var output=new Output{FrameId=frame.FrameId,Timestamp=frame.Time};
            if(!MathEx.Finite(frame.Time)||frame.Time<=lastTime||frame.FrameId<=lastFrame)throw new ArgumentException("Frames/timestamps must increase");
            bool discontinuity=previous!=null&&(frame.Segment!=segment||frame.HandId!=hand||frame.Handedness!=handedness||frame.Time-lastTime>.25);
            lastFrame=frame.FrameId;lastTime=frame.Time;
            if(!frame.Valid||discontinuity)ClearHand();
            if(!frame.Valid)return output;
            segment=frame.Segment;hand=frame.HandId;handedness=frame.Handedness;
            Features f;try{f=new Features(frame,previous);}catch(ArgumentException){ClearHand();return output;}
            previous=f;
            var a=thumbs.Update(f);var b=number.Update(f);
            if(a!=null&&b!=null&&a.Gesture!=b.Gesture){a=null;b=null;}
            var chosen=a??b;if(chosen!=null){chosen.Timestamp=frame.Time;output.States=new[]{chosen};}
            var motion=swipe.Update(f,frame.HeadValid,frame.HeadYaw);var tap=click.Update(f);
            if(motion!=null&&tap!=null&&motion.Gesture!=tap.Gesture){motion=null;tap=null;}
            chosen=motion??tap;if(chosen!=null){chosen.Timestamp=frame.Time;chosen.EventId=nextEvent++;output.Events=new[]{chosen};}
            return output;
        }
    }
}
