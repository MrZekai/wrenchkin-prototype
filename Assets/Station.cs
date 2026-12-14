using UnityEngine;

namespace Wrenchkin
{
    public sealed partial class Relay
    {
        Transform garage,track,core;
        Rigidbody shuttle, rocker;
        Vector3 pickup => new Vector3(0,.68f,Mission==0?14:Mission==1?55:38);
        void Station()
        {
            garage=Group(transform,"Bay 07",Vector3.zero);
            Box(garage,V(0,-.8f,0),V(16,.2f,16),Ink);
            Shape(garage,V(0,-.4f,0),V(4,.68f,4),Steel);
            Shape(garage,V(0,-.09f,0),V(3.92f,.1f,3.92f),Mint);
            Shape(garage,V(0,-.04f,0),V(3.92f,.08f,3.92f),Ink);
            for(int i=-4;i<=4;i++) {
                float x=i*1.35f;
                Box(garage,V(x,1.3f,-3.6f),V(1.31f,4,.4f),Steel);
                Box(garage,V(x,2.4f,-3.35f),V(1.02f,.06f,.08f),Mint);
                for(int j=0;j<3;j++) {
                    Shape(garage,V(x,j*.43f,-2.85f),V(1.3f,.42f,1),j==2?Gold:Ink);
                    Box(garage,V(x,j*.43f+.05f,-2.34f),V(.5f,.05f,.04f),Ice);
                }
            }
            foreach(int s in new[]{-1,1}) {
                Shape(garage,V(s*3,1,1),V(.37f,4,.5f),Gold);
                Shape(garage,V(s*3,2.7f,.1f),V(.48f,.38f,2.6f),Steel);
                for(int j=0;j<6;j++)
                    Box(garage,V(s*1.5f,.006f,j*.25f-.63f),V(.24f,.01f,.04f),Gold);
            }
            for(int i=-4;i<=4;i++){
                float x=i*1.35f;
                Box(garage,V(x+.65f,1.35f,-3.28f),V(.09f,4,.13f),Ink);
                Box(garage,V(x,1.66f,-3.34f),V(1.18f,.57f,.17f),Ink);
                for(int j=0;j<4;j++)
                    Box(garage,V(-4.52f,1.45f+j*.14f,x),V(.12f,.067f,1.23f),j==3?Mint:Steel);
                Box(garage,V(-4.7f,1.3f,x),V(.23f,4,1.31f),Ink);
            }
            BuildCourse();
        }
        void BuildCourse()
        {
            if(track) { track.gameObject.SetActive(false); Destroy(track.gameObject); }
            shuttle=null;rocker=null;
            float end=pickup.z;
            const float near=-5f;
            float far=end+10f; // Recovery bay must accommodate loaded braking/turnaround.
            float length=far-near, center=(far+near)*.5f;
            track=Group(transform,"Relay deck",Vector3.zero);
            Box(track,V(0,-.25f,center),V(11,.5f,length),Mission==2?0x344259:Steel,true);
            arrows.Clear();
            for(float z=near;z<far;z+=3.8f) {
                Box(track,V(0,.004f,z),V(10.55f,.008f,.038f),Ink);
                for(int s=-1;s<=1;s+=2) {
                    Box(track,V(s*4.8f,.008f,z+.22f),V(.54f,.01f,.077f),Ice);
                    Box(track,V(s*4.8f,.008f,z+.40f),V(.54f,.01f,.077f),Gold);
                }
            }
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
            PrepareRescue();
            if(Mission==0) {
                // Introductory recovery: a generous, visibly marked gate.
                Gate(6,0,4.6f);
                for(int i=1;i<=4;i++) Arrow(0,i*2.7f,Mint);
            } else if(Mission==1) {
                // The high route clears the channel with either track width.
                Box(track,V(.35f,.60f,17),V(2.1f,1.2f,10),Ink,true);
                Box(track,V(4.58f,.60f,17),V(1.84f,1.2f,10),Ink,true);
                for(int i=0;i<5;i++) Arrow(2.53f,12+i*2,Mint);
                for(int i=12;i<=22;i+=2){
                    Box(track,V(2.53f,2.52f,i),V(2.67f,.18f,.31f),Ink);
                    Box(track,V(2.53f,2.414f,i),V(1.6f,.04f,.14f),Mint);
                    foreach(int s in new[]{-1,1})Box(track,V(2.53f+1.23f*s,1.8f,i),V(.18f,1.4f,.31f),Steel);
                }
                Ramp(-2.70f,12,3.98f,4f,0,.42f);
                Box(track,V(-2.70f,.32f,17),V(3.98f,.2f,2f),Ice,true);
                Ramp(-2.70f,18,3.98f,4f,.42f,0);
                Box(track,V(0,.012f,26),V(10,.02f,.27f),Gold);
                shuttle=Box(track,V(0,.51f,34),V(2.4f,1,.65f),Gold,true).gameObject.AddComponent<Rigidbody>();
                shuttle.isKinematic=true;
                Gate(41,-.84f,5.5f);
                Gate(47,.84f,5.5f);
                Arrow(-.84f,39,Mint); Arrow(.84f,45,Mint);
            } else {
                // Low corrugations, coolant and a rocking bridge with sloped lips.
                for(int i=0;i<5;i++)Ramp(0,2+i*.75f,10.6f,.56f,0,.045f);
                Box(track,V(0,.012f,17.1f),V(10.55f,.019f,4.2f),0x579BAA);
                for(int i=0;i<8;i++)Box(track,V(-4+i*1.15f,.027f,17.1f),V(.05f,.009f,3.7f),Ice);
                Ramp(0,26.6f,10.6f,1,0,.17f);
                rocker=Box(track,V(0,.086f,28.6f),V(10.6f,.17f,2),Gold,true).gameObject.AddComponent<Rigidbody>();
                rocker.isKinematic=true;
                for(int i=-4;i<=4;i++)Box(rocker.transform,V(i*.1f,.506f,0),V(.057f,.02f,.98f),Ink);
                Ramp(0,29.6f,10.6f,1,.17f,0);
                Gate(13,-.7f,7.6f);
                Gate(26,.7f,7.6f);
                Arrow(-2.8f,5,Gold); Arrow(2.8f,16,Gold); Arrow(0,27,Mint);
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
            var arrow=Group(track,"Direction",V(x,0,z));
            arrows.Add(arrow);
            Box(arrow,V(0,.032f,0),V(.16f,.018f,.7f),color);
            foreach(int side in new[]{-1,1})
                Box(arrow,V(side*.17f,.032f,.26f),V(.12f,.018f,.48f),color)
                    .localRotation=Quaternion.Euler(0,-side*45,0);
        }
        void SpawnCore()
        {
            core=Group(track,"Flux core",pickup);
            if(Mission==2) { MakeReactor(); return; }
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
