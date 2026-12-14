using UnityEngine;
using System.Collections.Generic;

namespace Wrenchkin
{
    public sealed partial class Relay
    {
        readonly List<WheelCollider> wheels=new List<WheelCollider>();
        readonly List<Transform> rims=new List<Transform>();
        readonly List<Quaternion> rimRotationOffsets=new List<Quaternion>();
        Rigidbody body;
        Transform bot;
        readonly List<Transform> movingParts=new List<Transform>();
        readonly List<Vector3> movingPartHome=new List<Vector3>();
        float snap;
        void Assemble(bool driving,int changed=-1)
        {
            if(bot) { bot.gameObject.SetActive(false); Destroy(bot.gameObject); }
            wheels.Clear(); rims.Clear(); rimRotationOffsets.Clear(); movingParts.Clear(); movingPartHome.Clear(); body=null;
            if(TryAssembleImportedModel(driving,changed)) return;
            float radius=build.wheels==0 ? .46f : build.Radius;
            bot=Group(transform,"MOTE-01",V(0,radius+.09f,0));
            Shape(bot,V(0,0,0),V(1.12f,.4f,1.83f),Ink,null,true);
            Shape(bot,V(0,.18f,.41f),V(1.2f,.34f,.93f),Gold,null,true);
            Shape(bot,V(0,.23f,.86f),V(.99f,.25f,.12f),Tire);
            Shape(bot,V(-.12f,.24f,.93f),V(.51f,.065f,.025f),Mint);
            Shape(bot,V(.29f,.24f,.93f),V(.10f,.065f,.025f),Mint);
            Shape(bot,V(0,.03f,-.91f),V(.8f,.08f,.1f),Mint);
            foreach(int s in new[]{-1,1}) {
                Shape(bot,V(s*.56f,.03f,0),V(.09f,.18f,1.51f),Ice);
                for(int j=0;j<4;j++) Shape(bot,V(s*.61f,.04f,-.25f+j*.14f),V(.05f,.11f,.065f),Steel);
            }
            if(driving) {
                body=bot.gameObject.AddComponent<Rigidbody>();
                body.mass=build.Mass;
                body.interpolation=RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            }
            for(int i=0;i<4;i++) {
                Socket socket=(Socket)i;
                int id=build.Get(socket);
                if(id==0) continue;
                var part=Group(bot,socket+"-"+id,Vector3.zero);
                if(i==changed) { movingParts.Add(part); movingPartHome.Add(part.localPosition); snap=1; }
                switch(socket) {
                    case Socket.Wheels:
                        foreach(int side in new[]{-1,1})
                        foreach(int end in new[]{-1,1}) Wheel(part,side,end,driving);
                        break;
                    case Socket.Motor:
                        Shape(part,V(0,-.015f,-.92f),V(.48f*id,.29f,.23f),Steel);
                        for(int j=0;j<id;j++)
                            Shape(part,V((j-(id-1)*.5f)*.42f,0,-1.04f),V(.3f,.14f,.03f),Gold);
                        break;
                    case Socket.Battery:
                        for(int j=0;j<id;j++) {
                            float x=(j-(id-1)*.5f)*.42f;
                            Shape(part,V(x,.4f,.276f),V(.41f,.19f,.6f),Ice);
                            Shape(part,V(x,.5f,.276f),V(.22f,.02f,.36f),Mint);
                        }
                        break;
                    case Socket.Carrier:
                        float y=build.PayloadHeight;
                        if(id==1) Shape(part,V(0,.41f,.45f),V(.29f,.48f,.29f),Steel,null,true);
                        Shape(part,V(0,y-.28f,-.45f),V(.79f,.12f,.78f),Steel,null,true);
                        foreach(int side in new[]{-1,1})
                            Shape(part,V(.36f*side,y-.16f,-.45f),V(.12f,.28f,.61f),Gold);
                        break;
                }
            }
            if(driving) body.centerOfMass=V(0,-.09f,0);
        }
        void Wheel(Transform axle,int side,int end,bool driving)
        {
            float r=build.Radius;
            var point=V(side*build.Track,-.09f,end*.64f);
            Shape(axle,V(side*.58f,-.09f,end*.64f),V(.72f,.08f,.08f),Steel,hub);
            var rim=Group(axle,"Hub",point);
            rims.Add(rim);
            rimRotationOffsets.Add(Quaternion.identity);
            Shape(rim,Vector3.zero,V(.3f,r,r),Tire,rubber);
            Shape(rim,Vector3.zero,V(.32f,.63f*r,.63f*r),Steel,hub);
            Shape(rim,V(side*.165f,0,0),V(.038f,.29f*r,.29f*r),Gold,hub);
            for(int i=0;i<3;i++)
                Shape(rim,V(side*.164f,0,0),V(.015f,.045f,r),Ice).localRotation=Quaternion.Euler(60*i,0,0);
            if(!driving) return;
            var guard=bot.gameObject.AddComponent<BoxCollider>();
            guard.center=point+Vector3.up*.04f;
            guard.size=V(.30f,.25f,r*1.45f);
            var w=Group(axle,"Suspension",point+Vector3.up*.12f).gameObject.AddComponent<WheelCollider>();
            w.radius=r; w.mass=6; w.suspensionDistance=.2f;
            w.suspensionSpring=new JointSpring {spring=9500,damper=920,targetPosition=.55f};
            var friction=w.forwardFriction;
            friction.stiffness=build.wheels==2 ? 1.55f : .95f;
            w.forwardFriction=friction;
            w.ConfigureVehicleSubsteps(5,5,3);
            wheels.Add(w);
        }
        internal float laneAim;
        void Drive()
        {
            float speed=Vector3.Dot(body.linearVelocity,bot.forward);
            // Brake before changing direction. Reversing motor torque alone is
            // insufficient to stop the loaded rover within the recovery bay.
            bool changingDirection=gas!=0 && speed*gas<-.25f;
            float limit=Mission==0?3.8f:4.6f;
            bool overspeed=gas!=0 && speed*gas>limit+.15f;
            laneAim=Mathf.Clamp(laneAim+steer*Time.fixedDeltaTime*(build.steering==1?2.25f:build.steering==2?4.6f:3.35f),-4.55f,4.55f);
            float sign=gas<0?-1:1;
            float error=laneAim-body.position.x;
            float desired=sign*Mathf.Clamp(error*23f,-34f,34f);
            float correction=Mathf.Clamp(sign*Mathf.DeltaAngle(body.rotation.eulerAngles.y,desired)*1.8f,-26,26);
            foreach(var w in wheels) {
                if(Mission==2){
                    float z=w.transform.position.z;
                    bool ice=z>=15 && z<=19.2f;
                    var grip=w.forwardFriction;
                    grip.stiffness=(build.wheels==2?1.55f:.95f)*(ice?.48f:1);
                    w.forwardFriction=grip;
                    grip=w.sidewaysFriction;
                    grip.stiffness=ice?(build.wheels==2?.72f:.5f):(build.wheels==2?1.45f:1.05f);
                    w.sidewaysFriction=grip;
                }
                w.steerAngle=w.transform.localPosition.z>0 ? correction : 0;
                w.brakeTorque=gas==0||changingDirection?180f:overspeed?65f:0f;
                w.motorTorque=changingDirection||overspeed?0f:gas*build.Torque*Mathf.Clamp01((limit-speed*gas)/1.2f);
            }
            QaInputApplied();
        }
        void Carry()
        {
            var socket=MoteModelRig.CoreSocket(bot,build);
            Vector3 cargoPosition=socket ? bot.InverseTransformPoint(socket.position) :
                V(0,build.PayloadHeight,-.45f);
            Quaternion cargoRotation=socket ? Quaternion.Inverse(bot.rotation)*socket.rotation :
                Quaternion.identity;
            core.SetParent(bot,false);
            core.localPosition=cargoPosition;
            core.localRotation=cargoRotation;
            body.mass=build.Mass+run.LoadKg;
            var cargo=core.gameObject.AddComponent<BoxCollider>();
            cargo.size=Vector3.one*.54f;
            body.centerOfMass=(V(0,-.09f,0)*build.Mass+cargoPosition*run.LoadKg)/body.mass;
            body.ResetInertiaTensor();
        }
    }
}
