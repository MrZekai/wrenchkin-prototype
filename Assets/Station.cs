using UnityEngine;

namespace Wrenchkin
{
    public sealed partial class Relay
    {
        Transform garage,track,core;
        Rigidbody shuttle;
        readonly Vector3 pickup=new Vector3(0,.68f,34);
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
            track=Group(transform,"Relay deck",Vector3.zero);
            Box(track,V(0,-.25f,17),V(11,.5f,43),Steel,true);
            foreach(int s in new[]{-1,1}) {
                Box(track,V(s*5.35f,.004f,17),V(.13f,.01f,43),Gold);
                for(int j=0;j<9;j++) {
                    Shape(track,V(s*5.45f,.42f,j*4),V(.09f,.86f,.1f),Mint);
                    Shape(track,V(s*8,-3,j*5),V(3,5+j%3,3),Ink);
                }
                // Top surfaces meet at z=14. The outer ends start below the deck.
                Box(track,V(-2.51f,.54f,14+s*2.5f),V(5,.2f,5.22f),Ice,true)
                    .localRotation=Quaternion.Euler(s*15,0,0);
            }
            // An open channel keeps the overhead camera unobstructed.
            Box(track,V(.48f,.55f,14),V(.96f,1.1f,10),Ink,true);
            Box(track,V(4.26f,.55f,14),V(2.48f,1.1f,10),Ink,true);
            foreach(float x in new[]{.88f,3.1f})
                Box(track,V(x,1.11f,14),V(.08f,.025f,10),Mint);
            for(int j=0;j<7;j++) Box(track,V(1.99f,.01f,8+j*2),V(.1f,.01f,.8f),Ice);
            Box(track,V(0,.007f,25),V(10,.01f,1),Ink);
            shuttle=Box(track,V(0,.51f,25),V(2.7f,1,.62f),Gold,true).gameObject.AddComponent<Rigidbody>();
            shuttle.isKinematic=true;
            Shape(track,V(0,0,0),V(4,.02f,4),Mint);
            Shape(track,V(0,0,34),V(4,.02f,4),Gold);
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
