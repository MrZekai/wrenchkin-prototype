using UnityEngine;
using System.Collections.Generic;

namespace Wrenchkin
{
    public sealed partial class Relay
    {
        readonly List<Transform> arrows=new List<Transform>();
        readonly Transform[] sparks=new Transform[3];
        readonly Transform[] pads=new Transform[2];
        readonly List<Renderer> windows=new List<Renderer>();
        Transform lockGate, beacon, reactorRing;
        float gateLift, bannerEnd, towReady;
        string banner;
        Vector3 safeSpot;
        static readonly string[] NamesOfJobs={"FIRST RECOVERY","THE RELAY","BLACKOUT"};
        static readonly string[] Brief={
            "Bay 07 is dark. Bring the amber core back to power the homes.",
            "Restart the relay. Cross the ramp or channel and dodge the shuttle.",
            "Light both substations. Bring the heavy reactor back to restart the grid."
        };
        static readonly string[] Payoff={"BAY 07 HAS POWER","RELAY ONLINE","GRID RESTORED"};
        void PrepareRescue()
        {
            windows.Clear();
            District();
            reactorRing=null;
            lockGate=null;
            for(int s=-1;s<=1;s+=2) {
                for(int i=0;i<5;i++) {
                    float z=-2+i*3.1f, h=1.2f+.6f*((i+(s+1))%3);
                    Shape(track,V(s*6.92f,h*.5f-1,z),V(2.4f,h+2,2.7f),Ink);
                    Shape(track,V(s*6.92f,h,z),V(2.51f,.12f,2.76f),Steel);
                    for(int j=0;j<3;j++)
                        windows.Add(Box(track,V(s*6.85f,h+.08f,z-.72f+j*.72f),V(1.7f,.06f,.34f),Tire).GetComponent<Renderer>());
                }
            }
            float[,] placements=Mission==0 ? new float[,]{{-2.45f,3.1f},{0,6},{2.45f,10.5f}} :
                Mission==1 ? new float[,]{{-2.7f,17},{2.53f,17},{0,51}} :
                new float[,]{{-2.85f,8},{2.85f,21},{0,26}};
            for(int i=0;i<3;i++) {
                float y=Mission==1 && i==0?1.16f:.72f;
                var t=sparks[i]=Group(track,"Signal "+i,V(placements[i,0],y,placements[i,1]));
                Shape(t,Vector3.zero,V(.45f,.45f,.45f),Gold).localRotation=Quaternion.Euler(0,0,45);
                Shape(t,Vector3.zero,V(.22f,.52f,.22f),Ice);
            }
            beacon=Group(track,"Target beacon",pickup);
            for(int s=-1;s<=1;s+=2)
                Box(beacon,V(s*.16f,.12f,0),V(.11f,.55f,.11f),Mint).localRotation=Quaternion.Euler(0,0,-s*44);
            if(Mission!=2) return;
            for(int i=0;i<2;i++) {
                var at=i==0?V(-2.85f,.04f,8):V(2.85f,.04f,21);
                pads[i]=Box(track,at,V(3.2f,.04f,3.2f),Gold);
                Shape(track,at+Y(.05f),V(2.54f,.05f,2.54f),Ink);
                for(int j=0;j<=i;j++)
                    Box(track,at+V((j-i*.5f)*.65f,.09f,0),V(.33f,.03f,1.52f),Gold);
            }
            lockGate=Group(track,"Rescue lock",V(0,0,31));
            Box(lockGate,V(0,.61f,0),V(11,1.24f,.46f),Ink,true);
            for(int i=-5;i<=5;i++)
                Box(lockGate,V(i,.65f,-.245f),V(.31f,1.12f,.06f),Gold).localRotation=Quaternion.Euler(0,0,-32);
        }
        static Vector3 Y(float h)=>Vector3.up*h;
        void MakeReactor()
        {
            Shape(core,Vector3.zero,V(.44f,.56f,.44f),Mint);
            reactorRing=Group(core,"Containment",Vector3.zero);
            foreach(int s in new[]{-1,1}) {
                Shape(core,Y(.25f*s),V(.63f,.12f,.63f),Steel);
                Shape(core,Y(.31f*s),V(.48f,.05f,.48f),Gold);
                foreach(int j in new[]{-1,1})
                    Shape(reactorRing,V(s*.23f,0,j*.23f),V(.09f,.48f,.09f),Gold);
            }
        }
        void StartRescue()
        {
            beacon.gameObject.SetActive(true);
            laneAim=0; pulseTime=0; pulse.gameObject.SetActive(false);
            safeSpot=Vector3.zero;
            if(door)door.localPosition=V(0,0,6);
            checkpoint=false;
            foreach(var arrow in arrows)arrow.localRotation=Quaternion.identity;
            Tone(0);
            bannerEnd=towReady=gateLift=0;
            foreach(var r in windows) r.sharedMaterial=Paint(Tire);
            foreach(var t in sparks)t.gameObject.SetActive(true);
            if(lockGate) {
                lockGate.localPosition=V(0,0,31);
                foreach(var pad in pads) pad.GetComponent<Renderer>().sharedMaterial=Paint(Gold);
            }
            GuideBeacon();
        }
        void Announce(string text) { banner=text; bannerEnd=elapsed+1.6f; }
        void OnLift()
        {
            safeSpot=V(0,0,pickup.z);
            foreach(var arrow in arrows)arrow.localRotation=Quaternion.Euler(0,180,0);
            if(drivePad>=0)CancelPad();
            Tone(1); Announce("CORE SECURED  /  LIFT, THEN HOLD CENTRE");
        }
        void RestorePower()
        {
            foreach(var r in windows)r.sharedMaterial=Paint(Mint);
            RefreshBay(); Tone(2);
            beacon.gameObject.SetActive(false);
        }
        internal Vector3 Goal {
            get {
                if(run.State==Phase.Loaded)return Vector3.zero;
                if(Mission==2 && !run.CanLift)return pads[(run.Fuses&1)==0?0:1].position;
                return pickup;
            }
        }
        string GoalName => run.State==Phase.Loaded?"HOME":Mission!=2?"CORE":
            run.CanLift?"REACTOR":(run.Fuses&1)==0?"SWITCH 1":"SWITCH 2";
        void GuideBeacon()
        {
            beacon.position=Goal+Y(1.4f+.17f*Mathf.Sin(elapsed*4));
            if(reactorRing)reactorRing.Rotate(0,120*Time.deltaTime,0);
        }
        static bool NearXZ(Vector3 p,Vector3 target,float r) {
            var d=p-target;
            return d.x*d.x+d.z*d.z<r*r && Mathf.Abs(d.y)<1.9f;
        }
        void RescueTick(Vector3 p,float dt)
        {
            if(door && !checkpoint && p.z>2.3f) {
                checkpoint=true; Announce("GATE CLEAR  /  LIFT TO BRAKE"); Tone(0);
            }
            if(door && checkpoint)door.localPosition=Vector3.MoveTowards(door.localPosition,V(0,-1.7f,6),dt*4);
            for(int i=0;i<sparks.Length;i++) {
                var t=sparks[i];
                if(run.HasSignal(i))continue;
                t.Rotate(0,100*dt,0);
                if(NearXZ(p,t.position,1.1f) && run.Collect(i)) {
                    t.gameObject.SetActive(false); Tone(0);
                    Announce(run.Signals==7?"ALL SIGNALS  /  +60 ON DELIVERY":"SIGNAL FOUND");
                }
            }
            if(Mission==2) {
                for(int i=0;i<2;i++) {
                    if((run.Fuses&(1<<i))!=0 || !NearXZ(p,pads[i].position,1.65f)) continue;
                    run.Switch(i); Tone(1);
                    pads[i].GetComponent<Renderer>().sharedMaterial=Paint(Mint);
                    Announce(run.CanLift?"LOCK OPEN  /  FIND THE REACTOR":"SWITCH ON  /  FIND THE OTHER PAD");
                }
                if(run.CanLift && gateLift<1) {
                    gateLift=Mathf.Min(1,gateLift+dt*1.6f);
                    lockGate.localPosition=V(0,-1.6f*gateLift,31);
                }
            }
            // Only bank open stretches that were physically crossed, never a gate.
            if(Mission==1 && Mathf.Abs(p.z-24.2f)<.55f) safeSpot=V(0,0,24.2f);
            if(Mission==2 && Mathf.Abs(p.z-15)<.55f) safeSpot=V(0,0,15);
            if(Mission==2 && Mathf.Abs(p.z-21)<.55f) safeSpot=V(0,0,21);
        }
        internal void ReturnToRoad()
        {
            if(!run.Active || paused || elapsed<towReady)return;
            CancelPad(); laneAim=0;run.Tow();
            if(leg!=null){leg.tows++; QaEvent("tow","z="+body.position.z);}
            body.linearVelocity=Vector3.zero; body.angularVelocity=Vector3.zero;
            body.rotation=Quaternion.identity; body.position=safeSpot+Y(build.Radius+.25f);
            stall=tilt=0; towReady=elapsed+2;
            Announce("TOWED TO LAST SAFE POINT");
        }
        internal float CourseSeconds => elapsed;
        int CountSignals => (run.Signals&1)+((run.Signals>>1)&1)+((run.Signals>>2)&1);
    }
}
