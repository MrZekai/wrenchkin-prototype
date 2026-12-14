using UnityEngine;

namespace Wrenchkin
{
    public sealed partial class Relay : MonoBehaviour
    {
        public Shader lit;
        public const string SaveKey="wrenchkin.profile.1";
        public Profile build {get; private set;}
        public Contract run {get; private set;}
        Camera eye;
        float gas,steer,tilt,elapsed,stall;
        int slot;
        internal int Mission {get; private set;}
        bool mainMenu, paused;
        string MissionTitle => "0"+(Mission+1)+" / "+NamesOfJobs[Mission];
        public static Profile Decode(string json)
        {
            try {
                var p=JsonUtility.FromJson<Profile>(json);
                if(p!=null && p.Valid) return p;
            } catch(System.ArgumentException) { }
            return new Profile();
        }
        void Save()
        {
            PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(build));
            PlayerPrefs.Save();
        }
        void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.autorotateToLandscapeLeft=true;
            Screen.autorotateToLandscapeRight=true;
            Screen.autorotateToPortrait=false;
            Screen.autorotateToPortraitUpsideDown=false;
            Screen.orientation=ScreenOrientation.AutoRotation;
#endif
            Application.targetFrameRate=60;
            QaBegin();
            build=Decode(PlayerPrefs.GetString(SaveKey,"{}"));
            build.OpenCatalog();
            if(!build.Ready) for(int i=0;i<4;i++) if(build.Get((Socket)i)==0) build.Fit((Socket)i,1);

#if UNITY_EDITOR
            if(!lit && !UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline)lit=Shader.Find("Standard");
#endif
            if(!lit) lit=Shader.Find("Universal Render Pipeline/Lit");
            shell=Geometry.Chamfer(); rubber=Geometry.Lathe(true); hub=Geometry.Lathe(false);
            eye=Group(transform,"Orbit",Vector3.zero).gameObject.AddComponent<Camera>();
            InitSound();
            eye.clearFlags=CameraClearFlags.SolidColor;
            eye.backgroundColor=new Color32(23,39,58,255);
            eye.fieldOfView=46; eye.farClipPlane=90;
            var sun=Group(transform,"Key",Vector3.zero).gameObject.AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(48,-32,0);
            sun.shadows=LightShadows.Hard; sun.intensity=1.35f;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.52f,.59f,.69f);
            Station(); Workshop(); RefreshBay(); PopulateNest(); Follow(1);
            mainMenu=true;
        }
        internal bool ChooseMission(int mission)
        {
            if(!build.MissionUnlocked(mission)) return false;
            Mission=mission;
            Workshop();
            BuildCourse();
            track.gameObject.SetActive(false);
            page=0; RefreshBay();
            QaEvent("mission",mission.ToString());
            return true;
        }
        internal bool Equip(int index,int id) {
            if(run.State!=Phase.Workshop || index<0 || index>3 || id<1 || id>2)return false;
            if(!build.Owns(index,id) && !build.Purchase(index)) return false;
            SelectPart(index,id); Tone(0); return true;
        }
        internal void PauseRun(bool value)
        {
            CancelPad(); paused=value; Time.timeScale=value?0:1;
        }
        void ShowMenu()
        {
            Workshop(); mainMenu=true; page=0;
        }
        public void Workshop()
        {
            if(leg!=null && leg.result=="Running"){leg.result="Abandoned";QaEvent("abandon");}
            offer=-1; PauseRun(false); mainMenu=false; qaPanel=false;
            if(core) { core.gameObject.SetActive(false); Destroy(core.gameObject); }
            garage.gameObject.SetActive(true);
            track.gameObject.SetActive(false);
            run=new Contract(build,Mission);
            gas=steer=tilt=elapsed=stall=0;
            Assemble(false);
            QaEvent("workshop");
        }
        public void SelectPart(int index,int id)
        {
            if(run.State!=Phase.Workshop) return;
            if(id==0) build.Remove((Socket)index);
            else build.Fit((Socket)index,id);
            Save();
            Assemble(false,index);
            QaEvent("part", index+":"+id);
            slot=index;
            if(id!=0 && !build.Ready)
                for(int j=1;j<=4;j++) {
                    int next=(index+j)%4;
                    if(build.Get((Socket)next)==0) {slot=next;break;}
                }
        }
        public void Launch()
        {
            if(!run.Launch()) { QaEvent("launch_rejected"); return; }
            mainMenu=false; qaPanel=false;
            garage.gameObject.SetActive(false);
            track.gameObject.SetActive(true);
            SpawnCore(); Assemble(true); StartRescue(); Follow(1);
            QaLaunch();
        }
        void FixedUpdate()
        {
            if(lab!=null){LabPhysics();return;}
            if(run==null || !run.Active) return;
            float dt=Time.fixedDeltaTime;
            elapsed+=dt;
            if(rocker)rocker.MoveRotation(Quaternion.Euler(0,0,1.65f*Mathf.Sin(elapsed*2.1f)));
            if(shuttle) shuttle.MovePosition(V(3.95f*Mathf.Clamp(Mathf.Sin(elapsed*.61f)*3.2f,-1,1),.51f,34));
            ApplyPad();
            Drive();
            tilt=bot.up.y<.32f ? tilt+dt : 0;
            stall=gas!=0 && body.linearVelocity.sqrMagnitude<.045f ? stall+dt : 0;
            var p=body.position;
            RescueTick(p,dt);
            var priorPhase=run.State;
            bool empty=run.State==Phase.Outbound;
            run.Step(dt,gas,tilt>1.2f,p.y < -2,Vector3.Distance(p,pickup)<1.9f,p.magnitude<2.1f);
            if(empty && run.State==Phase.Loaded) {
                Carry(); OnLift();
            }
            // Allow the player to reverse out and recover rather than fail after three seconds.
            if(stall>5 && run.Active) ReturnToRoad();
            QaPhysics(priorPhase);
            if(!run.Active) {
                body.isKinematic=true;
                if(run.State==Phase.Delivered) { RestorePower(); Save(); } else Tone(3);
            }
        }
        void Follow(float blend)
        {
            bool bench=run.State==Phase.Workshop;
            Vector3 point=bot.position;
            if(run.State==Phase.Delivered) {
                // Keep the cargo in view during the whole pan, clear of the award panel.
                var finish=point+V(2.6f,2.4f,4.35f);
                eye.transform.position=Vector3.Lerp(eye.transform.position,finish,blend*.45f);
                eye.transform.LookAt(point+Vector3.up*.29f);
                eye.transform.Rotate(0,-Mathf.Atan(.47f*eye.aspect*Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f))*Mathf.Rad2Deg,0,Space.Self);
                return;
            }
            Vector3 offset=bench ? V(2.25f,1.7f,3.55f) : V(0,10.5f,-5.7f);
            eye.transform.position=Vector3.Lerp(eye.transform.position,point+offset,blend);
            eye.transform.LookAt(point+(bench?(mainMenu?V(1.05f,0,-.65f):Vector3.zero):Vector3.forward*(run.State==Phase.Loaded?-1.35f:1.55f)));
        }
        void LateUpdate()
        {
            if(lab!=null){LabFrame();return;}
            if(run.State==Phase.Workshop) {
                bot.Rotate(0,18*Time.deltaTime,0);
                if(movingParts.Count>0) {
                    snap=Mathf.Max(0,snap-Time.deltaTime*3);
                    for(int i=0;i<movingParts.Count;i++)
                        if(movingParts[i]) movingParts[i].localPosition=
                            movingPartHome[i]+Vector3.up*(snap*snap*.78f);
                    if(snap<=0) { movingParts.Clear(); movingPartHome.Clear(); }
                }
            }
            if(run.State==Phase.Outbound && Mission!=2) core.Rotate(0,65*Time.deltaTime,0);
            for(int i=0;i<wheels.Count;i++) {
                wheels[i].GetWorldPose(out var pos,out var rot);
                rims[i].SetPositionAndRotation(pos,rot*rimRotationOffsets[i]);
            }
            if(run.Active) GuideBeacon();
            AnimateStation();
            Follow(1-Mathf.Exp(-10*Time.deltaTime));
        }
    }
}
