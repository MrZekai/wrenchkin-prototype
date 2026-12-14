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
            Application.targetFrameRate=60;
            QaBegin();
            build=Decode(PlayerPrefs.GetString(SaveKey,"{}"));
            if(!lit) lit=Shader.Find("Universal Render Pipeline/Lit");
            shell=Geometry.Chamfer(); rubber=Geometry.Lathe(true); hub=Geometry.Lathe(false);
            eye=Group(transform,"Orbit",Vector3.zero).gameObject.AddComponent<Camera>();
            eye.clearFlags=CameraClearFlags.SolidColor;
            eye.backgroundColor=new Color32(23,39,58,255);
            eye.fieldOfView=46; eye.farClipPlane=90;
            var sun=Group(transform,"Key",Vector3.zero).gameObject.AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(48,-32,0);
            sun.shadows=LightShadows.Hard; sun.intensity=1.35f;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.52f,.59f,.69f);
            Station(); Workshop(); Follow(1);
        }
        public void Workshop()
        {
            if(core) { core.gameObject.SetActive(false); Destroy(core.gameObject); }
            garage.gameObject.SetActive(true);
            track.gameObject.SetActive(false);
            run=new Contract(build);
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
            garage.gameObject.SetActive(false);
            track.gameObject.SetActive(true);
            SpawnCore(); Assemble(true); Follow(1);
            QaLaunch();
        }
        void FixedUpdate()
        {
            if(run==null || !run.Active) return;
            float dt=Time.fixedDeltaTime;
            elapsed+=dt;
            shuttle.MovePosition(V(3.75f*Mathf.Sin(elapsed*1.45f),.51f,25));
            Drive();
            tilt=bot.up.y<.32f ? tilt+dt : 0;
            stall=gas!=0 && body.linearVelocity.sqrMagnitude<.045f ? stall+dt : 0;
            var p=body.position;
            var priorPhase=run.State;
            bool empty=run.State==Phase.Outbound;
            run.Step(dt,gas,tilt>1.2f,p.y < -2,Vector3.Distance(p,pickup)<1.9f,p.magnitude<2.1f);
            if(empty && run.State==Phase.Loaded) Carry();
            if(stall>3) run.Stalled(build.Width>2.06f && p.x>0 && p.z>7 && p.z<21);
            QaPhysics(priorPhase);
            if(!run.Active) {
                body.isKinematic=true;
                if(run.State==Phase.Delivered) Save();
            }
        }
        void Follow(float blend)
        {
            bool bench=run.State==Phase.Workshop;
            Vector3 point=bot.position;
            Vector3 offset=bench ? V(2.7f,2,-3.85f) : V(0,8,-4.2f);
            eye.transform.position=Vector3.Lerp(eye.transform.position,point+offset,blend);
            eye.transform.LookAt(point+(bench?Vector3.zero:Vector3.forward*(run.State==Phase.Loaded?-1.35f:1.55f)));
        }
        void LateUpdate()
        {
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
            if(run.State==Phase.Outbound) core.Rotate(0,65*Time.deltaTime,0);
            for(int i=0;i<wheels.Count;i++) {
                wheels[i].GetWorldPose(out var pos,out var rot);
                rims[i].SetPositionAndRotation(pos,rot*rimRotationOffsets[i]);
            }
            Follow(1-Mathf.Exp(-10*Time.deltaTime));
        }
    }
}
