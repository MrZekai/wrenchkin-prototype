using UnityEngine;

namespace Wrenchkin
{
    public sealed partial class Relay
    {
        Transform garage,track,core;
        Rigidbody shuttle;
        Vector3 pickup => new Vector3(0,.68f,Mission==0?14:38);
        void Station()
        {
            garage=Group(transform,"Bay 07",Vector3.zero);
            Box(garage,V(0,-.8f,0),V(16,.2f,16),Ink);
            Shape(garage,V(0,-.4f,0),V(4,.68f,4),Steel);
            Shape(garage,V(0,-.09f,0),V(3.92f,.1f,3.92f),Mint);
            Shape(garage,V(0,-.04f,0),V(3.92f,.08f,3.92f),Ink);
            for(int i=-4;i<=4;i++) {
                float x=i*1.35f;
                Box(garage,V(x,1.3f,4),V(1.31f,4,.4f),Steel);
                Box(garage,V(x,2.4f,3.75f),V(1.02f,.06f,.08f),Mint);
                for(int j=0;j<3;j++) {
                    Shape(garage,V(x,j*.43f,3.25f),V(1.3f,.42f,1),j==2?Gold:Ink);
                    Box(garage,V(x,j*.43f+.05f,2.74f),V(.5f,.05f,.04f),Ice);
                }
            }
            foreach(int s in new[]{-1,1}) {
                Shape(garage,V(s*3,1,1),V(.37f,4,.5f),Gold);
                Shape(garage,V(s*3,2.7f,.1f),V(.48f,.38f,2.6f),Steel);
                for(int j=0;j<6;j++)
                    Box(garage,V(s*1.5f,.006f,j*.25f-.63f),V(.24f,.01f,.04f),Gold);
            }
            BuildCourse();
        }
        void BuildCourse()
        {
            if(track) { track.gameObject.SetActive(false); Destroy(track.gameObject); }
            shuttle=null;
            float end=pickup.z;
            const float near=-5f;
            float far=end+10f; // Recovery bay must accommodate loaded braking/turnaround.
            float length=far-near, center=(far+near)*.5f;
            track=Group(transform,"Relay deck",Vector3.zero);
            Box(track,V(0,-.25f,center),V(11,.5f,length),Steel,true);
            Box(track,V(0,.51f,far-.25f),V(11,1.02f,.5f),Ink,true);
            Box(track,V(0,.013f,far-2f),V(10,.02f,.25f),Gold);
            for(int side=-1;side<=1;side+=2) {
                Box(track,V(side*5.35f,.004f,center),V(.13f,.01f,length),Gold);
                for(float z=near+1;z<far;z+=3) {
                    Shape(track,V(side*5.45f,.42f,z),V(.09f,.86f,.1f),Mint);
                    Shape(track,V(side*8,-3,z),V(3,5,3),Ink);
                }
            }
            Pad(0,Mint); Pad(end,Gold);
            if(Mission==0) {
                // Introductory recovery: a generous, visibly marked gate.
                Gate(6,0,3.8f);
                for(int i=1;i<=4;i++) Arrow(0,i*2.7f,Mint);
            } else {
                // Branching route: a shallow elevated left route or 2.06 m right channel.
                // Central wall separates the routes; right edge is blocked.
                Box(track,V(.15f,.60f,14),V(.8f,1.2f,10),Ink,true);
                Box(track,V(4.53f,.60f,14),V(1.94f,1.2f,10),Ink,true);
                // Inner faces at .55 and 3.56 -> add a true 2.06 m lane wall.
                Box(track,V(1.025f,.60f,14),V(.95f,1.2f,10),Ink,true);
                // Right lane now runs from 1.50 to 3.56 = 2.06 m.
                for(int i=0;i<5;i++) { Arrow(2.53f,9+i*2,Mint); Arrow(-2.55f,9+i*2,Gold); }
                Ramp(-2.55f,9,3.5f,4f,0,.48f);
                Box(track,V(-2.55f,.38f,14.25f),V(3.5f,.2f,2.5f),Ice,true);
                Ramp(-2.55f,15.5f,3.5f,4f,.48f,0);
                // Clearly marked moving gate, then two alternating wide passages.
                Box(track,V(0,.012f,23),V(10,.02f,1),Gold);
                shuttle=Box(track,V(0,.51f,25),V(2.4f,1,.65f),Gold,true).gameObject.AddComponent<Rigidbody>();
                shuttle.isKinematic=true;
                Gate(29,-1.25f,3.6f);
                Gate(33,1.25f,3.6f);
                Arrow(-1.25f,27,Mint); Arrow(1.25f,31,Mint);
            }
        }
        void Gate(float z,float center,float gap)
        {
            float left=center-gap*.5f, right=center+gap*.5f;
            float a=left+5.5f,b=5.5f-right;
            if(a>0) Box(track,V(-5.5f+a*.5f,.48f,z),V(a,.96f,.55f),Ink,true);
            if(b>0) Box(track,V(right+b*.5f,.48f,z),V(b,.96f,.55f),Ink,true);
            foreach(float x in new[]{left-.12f,right+.12f}) {
                Shape(track,V(x,.65f,z),V(.22f,1.3f,.6f),Gold);
                Box(track,V(x,1.31f,z),V(.26f,.08f,.65f),Mint);
            }
            Box(track,V(center,.013f,z),V(gap,.02f,.3f),Mint);
        }
        void Ramp(float x,float start,float width,float length,float h0,float h1)
        {
            float angle=Mathf.Atan2(h1-h0,length);
            float slopeLength=Mathf.Sqrt(length*length+(h1-h0)*(h1-h0));
            float thick=.20f;
            var t=Box(track,V(x,(h0+h1)*.5f-thick*.5f*Mathf.Cos(angle),start+length*.5f-thick*.5f*Mathf.Sin(angle)),
                V(width,thick,slopeLength),Ice,true);
            t.localRotation=Quaternion.Euler(-angle*Mathf.Rad2Deg,0,0);
        }
        void Pad(float z,int color)
        {
            Box(track,V(0,.012f,z),V(3.8f,.02f,3.8f),color);
            Box(track,V(0,.025f,z),V(3.35f,.012f,3.35f),Ink);
            for(int side=-1;side<=1;side+=2) {
                Box(track,V(side*1.64f,.035f,z),V(.12f,.025f,3.3f),color);
                Shape(track,V(side*1.95f,.50f,z),V(.18f,1,.18f),color);
            }
            Arrow(0,z,color);
        }
        void Arrow(float x,float z,int color)
        {
            Box(track,V(x,.032f,z),V(.16f,.018f,.7f),color);
            foreach(int side in new[]{-1,1})
                Box(track,V(x+side*.17f,.032f,z+.26f),V(.12f,.018f,.48f),color)
                    .localRotation=Quaternion.Euler(0,side*45,0);
        }
        void SpawnCore()
        {
            core=Group(track,"Flux core",pickup);
            Shape(core,Vector3.zero,Vector3.one*.49f,Mint);
            foreach(int s in new[]{-1,1})
                Shape(core,V(0,s*.23f,0),V(.54f,.09f,.54f),Gold);
            for(int i=0;i<4;i++) {
                float a=i*Mathf.PI/2;
                Shape(core,V(.24f*Mathf.Cos(a),0,.24f*Mathf.Sin(a)),V(.06f,.46f,.06f),Steel);
            }
        }
    }
}
