using UnityEngine;

namespace Wrenchkin
{
    public sealed partial class Relay
    {
        Transform MakeFriend(Transform parent,int id,Vector3 at){
            var t=Group(parent,Friends[id],at);
            int paint=Palette[id%Palette.Length];
            Shape(t,Vector3.zero,V(.82f,.72f,.96f),paint);
            Shape(t,V(.32f,.07f,0),V(.31f,.49f,.87f),Ink);
            foreach(int s in new[]{-1,1}){
                Shape(t,V(.482f,.08f,s*.18f),V(.063f,.22f,.13f),Mint);
                Shape(t,V(0,-.32f,s*.39f),V(.75f,.34f,.23f),Tire);
                Shape(t,V(.37f,-.32f,s*.39f),V(.08f,.18f,.15f),Steel);
                Box(t,V(0,.37f,s*.29f),V(.1f,.31f,.105f),Steel).localRotation=Quaternion.Euler(25*s,0,0);
                Shape(t,V(0,.52f,s*.36f),Vector3.one*.16f,Ice);
            }
            return t;
        }
        void PopulateNest(){
            if(nest){nest.gameObject.SetActive(false);Destroy(nest.gameObject);}
            nest=Group(garage,"Shelter",Vector3.zero);
            for(int i=0;i<SavedCount;i++){
                var child=MakeFriend(nest,i,V((i%5-2)*1.25f,1.52f+i/5*.7f,-2.62f));
                child.localScale=Vector3.one*.59f;child.localRotation=Quaternion.Euler(0,-64,0);
            }
        }
        void EquipTools(){
            if(lab.equipment){lab.equipment.gameObject.SetActive(false);Destroy(lab.equipment.gameObject);}
            lab.equipment=Group(bot,"Rescue rack",V(0,.68f,-.47f));
            int side=-1;
            for(int k=0;k<3;k++){
                if((lab.kit&(1<<k))==0)continue;
                var pod=Group(lab.equipment,ToolNames[k],V(side*.29f,0,0));
                side=1;
                Shape(pod,Vector3.zero,V(.54f,.23f,.74f),Ink);
                if(k==0)for(int j=0;j<3;j++)
                    Shape(pod,V(0,.12f+j*.07f,0),V(.48f,.057f,.64f-j*.06f),j==1?Steel:Gold);
                if(k==1){
                    Shape(pod,V(0,.21f,0),V(.45f,.34f,.24f),Steel);
                    for(int j=-1;j<2;j+=2)Shape(pod,V(0,.22f,j*.2f),V(.47f,.31f,.15f),Palette[1]);
                }
                if(k==2)for(int j=-2;j<3;j++)Shape(pod,V(0,.16f,j*.115f),V(.42f,.4f-.05f*Mathf.Abs(j),.07f),j%2==0?Mint:Steel);
            }
        }
        void Deck(float a,float b){
            float len=b-a;
            Box(lab.world,V(0,-.23f,(a+b)*.5f),V(4,.46f,len),Steel,true);
            Box(lab.world,V(1.97f,-.31f,(a+b)*.5f),V(.12f,.29f,len),Ink);
            for(float z=a+.55f;z<b-.45f;z+=1.35f){
                Box(lab.world,V(0,.006f,z),V(3.96f,.012f,.026f),Ink);
                foreach(int s in new[]{-1,1})Box(lab.world,V(s*1.72f,.015f,z),V(.12f,.02f,.77f),Gold);
                Box(lab.world,V(2.04f,-.32f,z),V(.045f,.06f,.93f),Mint);
            }
            for(float z=a+1;z<b;z+=4)Shape(lab.world,V(0,-2.36f,z),V(3.4f,4,1),Ink);
        }
        void BuildLab(){
            lab.world=Group(transform,"Rescue sector",Vector3.zero);
            lab.devices=new Transform[lab.Path.Length];
            float start=-5;
            for(int i=0;i<lab.Path.Length;i++){
                float z=10+i*11;
                int type=lab.Path[i]-'0';
                var d=lab.devices[i]=Group(lab.world,Hazards[type],V(0,0,z));
                if(type==0){
                    Deck(start,z);start=z+3.6f;
                    Box(d,V(0,-.12f,1.8f),V(3.85f,.24f,3.6f),Gold,true);
                    for(int n=0;n<8;n++)Box(d,V(0,.012f,.21f+n*.45f),V(3.67f,.025f,.24f),Ink);
                    for(int n=0;n<3;n++)Box(lab.world,V(0,-2.5f,z+.46f+n*1.18f),V(4,.09f,.71f),Palette[1]);
                }else if(type==1){
                    Shape(d,V(0,.77f,0),V(3.6f,1.55f,1.48f),Palette[1],null,true);
                    for(int j=-1;j<=1;j++)Box(d,V(0,.77f,.49f*j),V(3.68f,1.64f,.105f),Steel);
                    Shape(d,V(0,1.65f,0),V(1,.25f,.76f),Mint);
                    Shape(lab.world,V(-2.2f,2,z),V(.36f,5,.53f),Gold);
                    Box(lab.world,V(-.76f,4.55f,z),V(3.16f,.34f,.53f),Gold);
                }else{
                    for(int j=0;j<6;j++)Box(d,V(0,.19f+j*.32f,0),V(3.84f,.07f,.07f),j%2==0?Mint:Ice);
                    Box(d,V(0,.95f,0),V(3.65f,1.9f,.11f),0x298EA4,true);
                    foreach(int s in new[]{-1,1})Shape(lab.world,V(s*1.95f,1,z),V(.35f,2.4f,.55f),Ink);
                }
                DevicePose(i,0);
            }
            Deck(start,lab.End+6);
            int accent=Palette[lab.id%5];
            for(int i=-2;i<lab.End/3+5;i++){
                float z=i*3;
                float high=2+Mathf.Abs(Mathf.Sin(i*2.7f+lab.id))*5;
                Shape(lab.world,V(-9,high*.5f-3,z),V(3.6f,high+3,2.94f),0x263953);
                for(int j=0;j<3;j++)Box(lab.world,V(-7.17f,high-2.4f-j*.51f,z),V(.09f,.11f,2.1f),j==0?accent:Steel);
                if(i%3==0){
                    Shape(lab.world,V(-4,-.8f,z),V(1.25f,5.5f,1.7f),Ink);
                    Shape(lab.world,V(-4,1.95f,z),V(1.36f,.25f,1.86f),accent);
                }
            }
            Box(lab.world,V(-2,-4,lab.End*.5f),V(35,.14f,lab.End+34),0x162938);
            lab.child=MakeFriend(lab.world,lab.id,V(0,.52f,lab.End));
            lab.field=Group(lab.world,"Signal",V(0,1.7f,lab.End));
            for(int s=-1;s<2;s+=2)Box(lab.field,V(0,0,s*.15f),V(.14f,.12f,.49f),Gold).localRotation=Quaternion.Euler(-s*38,0,0);
        }
        void DevicePose(int i,float progress){
            var t=lab.devices[i];
            t.gameObject.SetActive(true);
            switch(lab.Path[i]){
                case '0':t.localRotation=Quaternion.Euler(85*(1-progress),0,0);break;
                case '1':t.localPosition=V(0,2.55f*progress,10+i*11);break;
                case '2':t.localScale=V(1,Mathf.Max(.001f,1-progress),1);t.gameObject.SetActive(progress<1);break;
            }
        }
        void LabCamera(float blend){
            bool close=lab.state==Stage.Reunion || LabWon;
            var target=bot.position+V(0,.4f,close?.28f:2.55f);
            var position=target+(close?V(4.6f,1.7f,2.8f):V(Mathf.Max(7.7f,13.4f/eye.aspect),3.7f,1.5f));
            eye.transform.position=Vector3.Lerp(eye.transform.position,position,blend);
            eye.transform.rotation=Quaternion.Slerp(eye.transform.rotation,Quaternion.LookRotation(target-position),blend);
        }
        void LabFrame(){
            Mix();
            if(paused)return;
            float dt=Time.deltaTime;
            if(lab.state==Stage.Fit){bot.Rotate(0,17*dt,0);return;}
            for(int i=0;i<wheels.Count;i++){
                wheels[i].GetWorldPose(out var pos,out var rot);
                rims[i].SetPositionAndRotation(pos,rot*rimRotationOffsets[i]);
            }
            LabCamera(1-Mathf.Exp(-6*dt));
            bool happy=lab.state==Stage.Reunion || LabWon;
            lab.field.gameObject.SetActive(!happy);
            if(!happy){
                lab.field.localPosition=V(0,1.68f+.14f*Mathf.Sin(elapsed*5),lab.End);
                lab.child.localRotation=Quaternion.Euler(0,0,5*Mathf.Sin(elapsed*4));
                lab.child.localPosition=V(0,.52f,lab.End);
            }else{
                lab.animation+=dt;
                float t=Mathf.Clamp01(lab.animation/1.1f);
                if(LabWon)t=1;
                lab.child.position=Vector3.Lerp(lab.childStart,bot.position+V(0,1.5f,-.47f),t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*1.1f+.09f*Mathf.Sin(elapsed*7+lab.animation*7));
                lab.child.localRotation=Quaternion.Euler(0,t*360,9*Mathf.Sin(lab.animation*7));
                if(!LabWon && t>=1)LabEnd(true,"");
            }
        }
    }
}
