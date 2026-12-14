using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wrenchkin
{
    public sealed partial class Relay
    {
        enum Stage { Fit, Travel, Reunion, Won, Lost }
        // 0 folding span, 1 magnetic hoist, 2 pulse shield
        static readonly string[] Paths={"0","1","2","01","20","12","010","212","1001","20202"};
        static readonly string[] Friends={"PİP","MİNA","VOLT","BİT","KİVİ","FİZ","NOKTA","LUMİ","KUKİ","NOVA"};
        static readonly string[] ToolNames={"KÖPRÜ","MIKNATIS","KALKAN"};
        static readonly string[] Hazards={"Uçurum","Enkaz","Akım"};
        static readonly string[] Actions={"AÇ","BASILI TUT","ATEŞLE"};
        static readonly int[] Palette={0xFFAB32,0xF26B55,0x57E3EE,0xA28DFF,0xA6E963};
        sealed class Lab {
            public int id, step, kit=3, perfect, payout, stars;
            public float clock, animation, charge, wait, glow, jam;
            public bool held, pressed, blocked, moving;
            public Stage state;
            public Vector3 childStart;
            public Transform world, child, equipment, field;
            public Transform[] devices;
            public string message="";
            public string Path=>Paths[id];
            public int Tool=>step<Path.Length?Path[step]-'0':-1;
            public float Marker=>10+step*11;
            public float End=>10+Path.Length*11;
        }
        Lab lab;
        Transform nest;
        int LabBest(int i)=>(build.rescueStars>>(i*2))&3;
        internal int SavedCount {
            get {int n=0;while(n<10 && LabBest(n)>0)n++;return n;}
        }
        internal bool LabMoving=>lab!=null && lab.state==Stage.Travel;
        internal bool LabWon=>lab!=null && lab.state==Stage.Won;
        internal int LabTool=>lab.Tool;
        internal float DistanceToTool=>lab.Marker-bot.position.z;
        internal float PulsePhase=>Mathf.Sin(lab.clock*2.9f);
        internal int LabStars=>lab.stars;
        internal bool OpenLab(int id){
            if(id<0 || id>=Paths.Length || id>SavedCount)return false;
            if(lab!=null)ExitLab();
            Workshop();
            for(int i=0;i<4;i++)if(build.Get((Socket)i)==0)build.Fit((Socket)i,1);
            lab=new Lab{id=id};
            BuildLab();
            LabPreview();
            QaEvent("lab_open",Friends[id]);
            return true;
        }
        internal void LabPreview(){
            LabPause(false);
            if(leg!=null && leg.result=="Running")leg.result="Abandoned";
            garage.gameObject.SetActive(true);lab.world.gameObject.SetActive(false);
            Assemble(false);
            lab.state=Stage.Fit;lab.message="";lab.animation=0;
            EquipTools();
            eye.transform.position=V(3.2f,2.4f,3.8f);
            eye.transform.LookAt(V(1.05f,.77f,-.89f));
        }
        internal void ExitLab(){
            if(lab==null)return;
            LabPause(false);
            lab.world.gameObject.SetActive(false);Destroy(lab.world.gameObject);
            lab=null;ShowMenu();PopulateNest();Follow(1);
        }
        internal void SelectKit(int mask){
            if(lab.state!=Stage.Fit || (mask!=3 && mask!=5 && mask!=6))return;
            lab.kit=mask;lab.message="";EquipTools();Tone(0);
        }
        internal bool StartLab(){
            if(lab.state!=Stage.Fit && lab.state!=Stage.Lost)return false;
            foreach(char symbol in lab.Path){
                int k=symbol-'0';
                if((lab.kit&(1<<k))==0){lab.message=Hazards[k]+" için "+ToolNames[k]+" tak.";Tone(3);return false;}
            }
            LabPause(false);
            garage.gameObject.SetActive(false);lab.world.gameObject.SetActive(true);
            lab.step=lab.perfect=0;
            lab.animation=lab.clock=lab.charge=lab.wait=lab.glow=lab.jam=0;
            lab.message="";lab.blocked=lab.moving=false;
            lab.state=Stage.Travel;
            for(int i=0;i<lab.devices.Length;i++)DevicePose(i,0);
            Assemble(true);EquipTools();
            // The rails take lateral loads. Wheels and suspension still drive the vehicle.
            body.constraints=RigidbodyConstraints.FreezePositionX|RigidbodyConstraints.FreezeRotationY|RigidbodyConstraints.FreezeRotationZ;
            gas=steer=stall=elapsed=laneAim=0;
            LabCamera(1);
            QaLaunch();
            if(leg!=null){leg.mission=101+lab.id;leg.lowestEnergy=0;}
            QaEvent("lab_start",Friends[lab.id]+" kit="+lab.kit);Tone(0);
            return true;
        }
        internal void LabPause(bool value){
            lab.held=lab.pressed=false;lab.blocked=true;
            paused=value;Time.timeScale=value?0:1;
        }
        internal void LabTouch(bool down){
            if(!LabMoving||paused)return;
            if(!down){lab.blocked=false;lab.held=false;return;}
            if(lab.blocked)return;
            if(!lab.held)lab.pressed=true;
            lab.held=true;
        }
        void LabInput(){
            if(!LabMoving || paused || scriptedInput)return;
            bool down=false;
#if ENABLE_INPUT_SYSTEM
            var screen=Touchscreen.current;
            if(screen!=null)foreach(var touch in screen.touches)
                if(touch.press.isPressed && touch.position.ReadValue().y<Screen.height*.8f)down=true;
            var mouse=Mouse.current;
            if(mouse!=null && mouse.leftButton.isPressed && mouse.position.ReadValue().y<Screen.height*.8f)down=true;
            if(Keyboard.current!=null && Keyboard.current.spaceKey.isPressed)down=true;
#else
            down=Input.GetMouseButton(0) && Input.mousePosition.y<Screen.height*.8f;
#endif
            LabTouch(down);
        }
        void LabPhysics(){
            if(!LabMoving || paused)return;
            float dt=Time.fixedDeltaTime;
            lab.clock+=dt; elapsed=lab.clock;
            lab.glow=Mathf.Max(0,lab.glow-dt);
            float z=body.position.z, gap=lab.Marker-z;
            int k=lab.Tool;
            float speed=lab.id<3?2.45f:lab.id<7?3.15f:3.65f;
            if(body.position.y<-.65f || bot.up.y<.5f){LabEnd(false,"Denge kayboldu. Aracı daha erken hazırla.");return;}
            if(z>=lab.End-2.1f){
                body.isKinematic=true;lab.state=Stage.Reunion;lab.animation=0;
                lab.childStart=lab.child.position;Tone(1);return;
            }
            if(k>=0){
                if(lab.moving){
                    lab.animation=Mathf.MoveTowards(lab.animation,1,dt*2.6f);
                    DevicePose(lab.step,lab.animation);
                    if(lab.animation>=1){
                        lab.step++;lab.moving=false;lab.animation=lab.wait=lab.charge=0;
                        lab.blocked=lab.held;
                    }
                } else {
                    if(gap<=6.5f){
                        speed=Mathf.Min(speed,lab.id<3?1.55f:2.1f);
                        if(k==1){
                            lab.charge=Mathf.Clamp01(lab.charge+(lab.held?1.46f:-2)*dt);
                            DevicePose(lab.step,lab.charge*.72f);
                        }
                        bool fire=k==1?lab.charge>=1:lab.pressed && (k!=2||Mathf.Abs(PulsePhase)<=.68f);
                        if(fire){
                            bool precise=k==2?Mathf.Abs(PulsePhase)<.32f:gap>=3.55f && gap<=5.2f;
                            if(precise)lab.perfect++;
                            lab.message=precise?"TAM İSABET!":ToolNames[k]+" DEVREDE";
                            lab.glow=.9f;lab.moving=true;lab.animation=lab.charge*.72f;
                            QaEvent("lab_tool",k+" @ "+gap.ToString("0.0"));Tone(1);
                        }else if(k==2 && lab.pressed){lab.message="Işık ortadayken dokun";lab.glow=.45f;Tone(3);}
                    }else if(lab.pressed){lab.message="Biraz daha yaklaş";lab.glow=.5f;}
                    if(gap<=3.35f && !lab.moving){
                        speed=0;lab.wait+=dt;
                        if(lab.wait>(lab.id<3?12:5)){
                            LabEnd(false,k==1?"Mıknatısı dolana kadar basılı tut.":k==2?"Işık turkuaz bölgedeyken dokun.":"Uçurumdan önce köprüyü aç.");return;
                        }
                    }
                }
            }
            lab.pressed=false;
            float v=body.linearVelocity.z;
            float power=speed<=0?0:Mathf.Clamp01((speed-v)*1.6f);
            gas=power;
            foreach(var w in wheels){
                w.brakeTorque=speed==0?200:v>speed+.12f?36:0;
                w.motorTorque=build.Torque*power;
            }
            lab.jam=speed>0 && Mathf.Abs(v)<.09f?lab.jam+dt:0;
            if(lab.jam>3){LabEnd(false,"Tekerlekler sıkıştı. Tek dokunuşla yeniden dene.");return;}
            QaPhysics(run.State);
        }
        void LabEnd(bool win,string reason){
            if(!LabMoving && lab.state!=Stage.Reunion)return;
            body.isKinematic=true;
            lab.state=win?Stage.Won:Stage.Lost;lab.message=reason;lab.animation=0;
            if(win){
                int best=LabBest(lab.id);
                lab.stars=1+(lab.perfect>0?1:0)+(lab.perfect==lab.Path.Length && lab.Path.Length>1?1:lab.Path.Length==1 && lab.clock<11?1:0);
                lab.payout=(best==0?60:0)+20*Mathf.Max(0,lab.stars-best);
                if(lab.stars>best){
                    int shift=lab.id*2;
                    build.rescueStars=(build.rescueStars&~(3<<shift))|(lab.stars<<shift);
                    build.credits+=lab.payout;Save();
                }
            }
            if(qa!=null){
                if(win)qa.deliveries++;else qa.failures++;
                leg.result=win?"Delivered":"Failed";leg.creditsAfter=build.credits;
                leg.reward=lab.payout;leg.medals=lab.stars;
                QaEvent("lab_end",Friends[lab.id]+" "+reason);QaSave();
            }
            Tone(win?2:3);
        }
    }
}
