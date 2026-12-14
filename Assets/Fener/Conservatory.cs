using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
namespace Wrenchkin.Fener
{
    public sealed class Conservatory:MonoBehaviour
    {
        public Shader lit;
        static readonly Vector2 Door=new Vector2(1.417f,.79f),Radio=new Vector2(.46f,.742f);
        const float Pitch=54;
        static readonly float Elevation=Mathf.Sin(Pitch*Mathf.Deg2Rad);
        static Vector3 Ground(Vector2 p)=>new Vector3((p.x-1)*10,0,(p.y-.5f)*10/Elevation);
        static Vector2 Art(Vector3 p)=>new Vector2(1+p.x*.1f,.5f+(p.z*Elevation+p.y*Mathf.Cos(Pitch*Mathf.Deg2Rad))*.1f);
        readonly List<Material> mats=new List<Material>();
        readonly List<Transform> wheels=new List<Transform>();
        Camera cam;
        Light lamp;
        Material glass;
        Transform rover,visual;
        NavMeshAgent drive;
        NavMeshData data;
        NavMeshDataInstance instance;
        Vector2 axis=new Vector2(-1,.03f),start,goal;
        float hold,charge,iris,zoom,destination,age,storyAge,radio,fade;
        bool awake,heard,aiming,gesture,finished,epilogue,dragged,remembered;
        int blinks,replyBeat=-1;
        float echo,flash,answerTime,echoAge,breath;
        static readonly Vector2 Hand=new Vector2(.736f,.435f);
        internal bool Remembered=>remembered;
        internal int Blinks=>blinks;
        int touch=-1;
        bool moved,ready,reportedHand,reportedDoor,reportedOpen;
        Vector2 initial;
        bool spokeFirstNight,reportedMote;
        float ringTimer,motifTimer,idle;
        ScreenOrientation lastOrientation;
        internal bool Heard=>heard;
        internal Vector2 Pixel(Vector2 p)=>cam.WorldToScreenPoint(Ground(p));
        void Mark(string stage,Vector2 target){
            if(!Debug.isDebugBuild)return;
            var p=Pixel(target);
            Debug.Log($"SERA_CHECK {stage} {Mathf.RoundToInt(p.x)} {Screen.height-Mathf.RoundToInt(p.y)}");
        }
        string line;
        AudioSource hum,rain,chime,motif;
        float seconds,bucket,minFps=999;int frames,perSecond;
        bool stats;
        internal Vector2 Position=>Art(rover.position);
        internal bool Opened=>iris>.99f;
        internal bool Driving=>drive && drive.isOnNavMesh;
        void Start(){
            Application.targetFrameRate=60;
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.autorotateToLandscapeLeft=Screen.autorotateToLandscapeRight=true;
            Screen.autorotateToPortrait=Screen.autorotateToPortraitUpsideDown=false;
            Screen.orientation=ScreenOrientation.AutoRotation;
#endif
            cam=Node("Glasshouse camera",transform).gameObject.AddComponent<Camera>();
            cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.016f,.042f,.067f);
            cam.transform.rotation=Quaternion.Euler(Pitch,0,0);
            cam.nearClipPlane=.1f;cam.farClipPlane=60;
            var backdrop=Node("Painted cyclorama",transform);
            backdrop.rotation=cam.transform.rotation;
            backdrop.position=cam.transform.forward*10;
            backdrop.localScale=new Vector3(20,10,1);
            backdrop.gameObject.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            glass=new Material(Resources.Load<Shader>("Glasshouse"));mats.Add(glass);
            glass.mainTexture=Resources.Load<Texture2D>("plate");
            glass.SetTexture("_Vine",Resources.Load<Texture2D>("vines"));
            glass.SetTexture("_Ada",Resources.Load<Texture2D>("ada"));
            glass.SetTexture("_Beyond",Resources.Load<Texture2D>("beyond"));
            backdrop.gameObject.AddComponent<MeshRenderer>().sharedMaterial=glass;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.59f,.76f,.89f);
            rover=Node("MOTE-01",transform);rover.position=Ground(new Vector2(.837f,.253f));
            rover.rotation=Quaternion.Euler(0,125,0);
            visual=Node("Axles",rover);visual.localPosition=Vector3.up*.55f;
            var model=Instantiate(Resources.Load<GameObject>(MoteModelRig.ResourcePath),visual,false);
            var rig=MoteModelRig.ResolveRoot(model.transform);
            var profile=new Profile{wheels=2,motor=2,battery=1,carrier=2};
            if(!MoteModelRig.Configure(rig,profile,out var issue))throw new System.InvalidOperationException(issue);
            foreach(string corner in new[]{"FL","FR","RL","RR"})wheels.Add(MoteModelRig.Find(rig,"RIDGE_"+corner));
            lit=Resources.Load<Shader>("MoonRim");
            var palette=new Dictionary<string,Material>();
            foreach(var renderer in model.GetComponentsInChildren<Renderer>()){
                var list=renderer.sharedMaterials;
                for(int j=0;j<list.Length;j++){
                    string n=list[j].name.ToLowerInvariant();
                    if(!palette.TryGetValue(n,out var mat)){
                        mat=new Material(lit);palette[n]=mat;mats.Add(mat);
                        string hex=n.Contains("ceramic")?"#BBD9D6":n.Contains("rubber")?"#16232F":n.Contains("cyan")?"#61FFF6":
                            n.Contains("steel")?"#668DA7":n.Contains("amber")?"#E79B4B":"#294055";
                        ColorUtility.TryParseHtmlString(hex,out var color);mat.color=color;
                        mat.SetFloat("_Metallic",.17f);mat.SetFloat("_Smoothness",.35f);
                        mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*(n.Contains("cyan")?1.8f:.13f));
                    }
                    list[j]=mat;
                }
                renderer.sharedMaterials=list;
            }
            lamp=Node("Searchlight",rover).gameObject.AddComponent<Light>();
            lamp.type=LightType.Spot;lamp.spotAngle=32;lamp.range=9;
            lamp.color=new Color(1,.7f,.32f);lamp.shadows=LightShadows.None;
            var settings=NavMesh.GetSettingsByIndex(0);
            data=NavMeshBuilder.BuildNavMeshData(settings,new List<NavMeshBuildSource>{
                new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=Matrix4x4.Translate(new Vector3(0,-.15f,-1.43f)),size=new Vector3(13.45f,.3f,6.6f)}
            },new Bounds(Vector3.zero,new Vector3(20,6,16)),Vector3.zero,Quaternion.identity);
            instance=NavMesh.AddNavMeshData(data);
            drive=rover.gameObject.AddComponent<NavMeshAgent>();
            drive.radius=.7f;drive.speed=4.2f;drive.acceleration=10;drive.angularSpeed=300;
            drive.stoppingDistance=.07f;drive.autoBraking=true;
            if(!Application.isBatchMode)AudioSetup();
            Say("SERA 07     /     Tahliyeden 12 yıl sonra");
            initial=Position;
            Frame(0);
            ready=true;
#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.Enable();
#endif
            bool hasLegacy=false,hasNew=false,hasScreen=false;
#if ENABLE_LEGACY_INPUT_MANAGER
            hasLegacy=true;
#endif
#if ENABLE_INPUT_SYSTEM
            hasNew=true;hasScreen=Touchscreen.current!=null;
#endif
            string provider=hasLegacy&&hasNew?"both":hasLegacy?"legacy":hasNew?"inputsystem":"none";
            SeraLog.Begin(provider);
            lastOrientation=Screen.orientation;
            Debug.Log($"SERA_INPUT {provider} legacy={hasLegacy} new={hasNew} touchscreen={hasScreen}");
            Mark("ready",new Vector2(1.12f,.38f));
        }
        static Transform Node(string name,Transform parent){
            var t=new GameObject(name).transform;t.SetParent(parent,false);return t;
        }
        void Say(string words){line=words;storyAge=0;}
        void AudioSetup(){
            if(!Object.FindFirstObjectByType<AudioListener>())cam.gameObject.AddComponent<AudioListener>();
            var rng=new System.Random(17);
            float last=0;
            rain=Sound(6,i=>last=.86f*last+.07f*((float)rng.NextDouble()-.5f));
            hum=Sound(1,i=>.22f*Mathf.Sin(2*Mathf.PI*76*i/16000)*(.75f+.25f*Mathf.Sin(2*Mathf.PI*3*i/16000)));
            chime=Sound(1,i=>Mathf.Sin(2*Mathf.PI*(i<5600?523:784)*i/16000)*.33f*Mathf.Exp(-5*(i<5600?i:i-5600)/16000f));
            chime.loop=false;chime.Stop();hum.volume=0;
            motif=Sound(2,i=>{
                int n=i/6400,j=i%6400;
                if(n>2||j>=4480)return 0f;
                float f=n==0?392f:n==1?523f:659f;
                float ph=2*Mathf.PI*f*j/16000f;
                float tone=Mathf.Sin(ph)+.22f*Mathf.Sign(Mathf.Sin(2*ph))+.1f*Mathf.Sin(3*ph);
                return tone*.2f*Mathf.Exp(-6f*j/16000f)*Mathf.Min(1f,j/80f);
            });
            motif.loop=false;motif.Stop();
        }
        AudioSource Sound(int length,System.Func<int,float> wave){
            var a=gameObject.AddComponent<AudioSource>();var samples=new float[length*16000];
            for(int i=0;i<samples.Length;i++)samples[i]=wave(i);
            a.clip=AudioClip.Create("Signal",samples.Length,1,16000,false);
            a.clip.SetData(samples,0);a.loop=true;a.Play();return a;
        }
        Vector2 Point(Vector2 pixel){
            var ray=cam.ScreenPointToRay(pixel);
            return Art(ray.origin+ray.direction*(-ray.origin.y/ray.direction.y));
        }
        internal void Press(Vector2 p){
            if(gesture)return;
            gesture=true;start=p;hold=0;dragged=false;idle=0;
            aiming=Vector2.Distance(p,Position+Vector2.up*.045f)<.16f;
            if(!awake){
                awake=true;SeraLog.Stage("awake");Say("«MOTE… Telsizimi hâlâ saklıyor musun?»");
                if(chime)chime.Play();
            }
        }
        internal void Drag(Vector2 p){
            if(!gesture)return;
            if((p-start).magnitude>.038f)dragged=true;
            if(aiming && dragged && (p-Position).magnitude>.064f)axis=(p-Position-Vector2.up*.04f).normalized;
        }
        internal void Release(Vector2 p){
            if(!gesture)return;
            gesture=false;
            if(hold>1.3f && start.x>1.72f && start.y>.82f){
                stats=!stats;
                if(stats){SeraLog.Copy();Say("Rapor panoya kopyalandı. Mesaja yapıştırabilirsin.");}
                return;
            }
            if(dragged)SeraLog.drags++;else SeraLog.taps++;
            if(!dragged && !heard && Vector2.Distance(p,Radio)<.13f){
                if(Vector2.Distance(Position,Radio)>.55f)MoveTo(new Vector2(.65f,.46f));
                return;
            }
            if(heard && !remembered && !dragged && Vector2.Distance(p,Hand)<.108f && Vector2.Distance(Position,Hand)>=.142f){
                aiming=false;
            }
            if(aiming){
                SeraLog.aims++;
                if(!dragged && hold<.58f){
                    flash=.32f;
                    if(chime){chime.pitch=.8f+blinks*.13f;chime.Play();}
                    if(heard && !remembered){
                        if(Vector2.Distance(Position,Hand)<.142f){
                            blinks++;
                            Mark("blink"+blinks,Position);
                            if(blinks==3){
                                remembered=true;answerTime=0;SeraLog.Stage("remembered");
                                Say("«İşte buradasın. Şimdi de beni bul.»");
#if UNITY_ANDROID && !UNITY_EDITOR
                                Handheld.Vibrate();
#endif
                            }
                        }else Say("«Biraz yaklaş, MOTE. Tıpkı ilk geceki gibi.»");
                    }
                }
                return;
            }
            if(finished && epilogue && Vector2.Distance(p,Door)<.14f){
                epilogue=false;Say("Yağmurluk burada. Fener hâlâ sıcak.");return;
            }
            if(p.y>.62f){
                SeraLog.upperAim++;
                axis=(p-Position-Vector2.up*.04f).normalized;
                return;
            }
            MoveTo(p);
        }
        static Vector2 ClampGoal(Vector2 p)=>new Vector2(Mathf.Clamp(p.x,.43f,1.57f),Mathf.Clamp(p.y,.198f,.58f));
        void MoveTo(Vector2 p){
            goal=ClampGoal(p);
            if((goal-p).magnitude>.02f)SeraLog.rejectClamped++;
            if(!drive.SetDestination(Ground(goal))){
                SeraLog.rejectNav++;flash=.12f;
                if(chime){chime.pitch=.6f;chime.Play();}
                Debug.Log("SERA_REJECT nav");
                return;
            }
            SeraLog.moveAccepted++;
            destination=1;
        }
        // Keep ownership until this finger ends. A second finger cannot steal a drag.
        internal void Sample(int id,Vector2 pixel,bool began,bool ended,bool canceled){
            if(touch==-1){
                if(canceled)return;
                if(began){
                    touch=id;
                    Press(Point(pixel));
                }else if(ended){
                    SeraLog.endedWithoutBegin++;
                    var q=Point(pixel);
                    Press(q);Release(q);
                    return;
                }else return;
            }
            if(id!=touch)return;
            if(canceled){CancelTouch();return;}
            var p=Point(pixel);
            Drag(p);
            if(ended){Release(p);touch=-1;}
        }
        void CancelTouch(){gesture=false;touch=-1;}
        static void Raw(bool began,bool ended,bool canceled){
            if(began)SeraLog.rawBegan++;
            if(ended)SeraLog.rawEnded++;
            if(canceled)SeraLog.rawCanceled++;
        }
        void ReadInput(){
            int handled=0;
#if ENABLE_LEGACY_INPUT_MANAGER
            int count=Input.touchCount;
            for(int i=0;i<count;i++){
                var t=Input.GetTouch(i);
                bool b=t.phase==UnityEngine.TouchPhase.Began,e=t.phase==UnityEngine.TouchPhase.Ended,c=t.phase==UnityEngine.TouchPhase.Canceled;
                Raw(b,e,c);handled++;
                Sample(t.fingerId,t.position,b,e,c);
            }
#endif
#if ENABLE_INPUT_SYSTEM
            if(handled==0){
                foreach(var nt in UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches){
                    bool b=nt.phase==UnityEngine.InputSystem.TouchPhase.Began,e=nt.phase==UnityEngine.InputSystem.TouchPhase.Ended,c=nt.phase==UnityEngine.InputSystem.TouchPhase.Canceled;
                    Raw(b,e,c);handled++;
                    Sample(nt.touchId,nt.screenPosition,b,e,c);
                }
            }
#endif
            if(handled>0)return;
            if(touch>=0)CancelTouch();
#if ENABLE_LEGACY_INPUT_MANAGER
            if(!Application.isMobilePlatform && (Input.GetMouseButton(0)||Input.GetMouseButtonUp(0)))
                Sample(-2,Input.mousePosition,Input.GetMouseButtonDown(0),Input.GetMouseButtonUp(0),false);
#elif ENABLE_INPUT_SYSTEM
            var mouse=Mouse.current;
            if(mouse!=null && (mouse.leftButton.isPressed||mouse.leftButton.wasReleasedThisFrame))
                Sample(-2,mouse.position.ReadValue(),mouse.leftButton.wasPressedThisFrame,mouse.leftButton.wasReleasedThisFrame,false);
#endif
        }
        void Update(){
            ReadInput();
            SeraLog.Frame(Time.unscaledDeltaTime);
            var orientation=Screen.orientation;
            if(orientation!=lastOrientation){
                lastOrientation=orientation;
                SeraLog.orientationChanges++;
                CancelTouch();
            }
            Frame(Time.deltaTime);
        }
        void Frame(float dt){
            age+=dt;storyAge+=dt;hold+=dt;
            if(age>1 && seconds<180 && dt>0){
                float real=Time.unscaledDeltaTime;
                seconds+=real;bucket+=real;frames++;perSecond++;
                if(bucket>=1){minFps=Mathf.Min(minFps,perSecond/bucket);bucket=0;perSecond=0;}
            }
            float v=drive.velocity.magnitude;
            foreach(var wheel in wheels)wheel.Rotate(rover.right,v*dt/.46f*Mathf.Rad2Deg,Space.World);
            if(hum){hum.volume=Mathf.Clamp01(v*.16f);hum.pitch=.7f+v*.28f;}
            var foot=Position;
            var origin=foot+Vector2.up*.04f;
            if(!moved && Vector2.Distance(initial,foot)>.09f){
                moved=true;SeraLog.Stage("moved");
                Mark("moved",Radio);
            }
            if(moved && !reportedMote && !drive.pathPending && v<.02f){
                reportedMote=true;Mark("mote",Position+Vector2.up*.045f);
            }
            flash=Mathf.Max(0,flash-dt);
            idle+=dt;
            if(awake && !heard && idle>8f){
                if(chime){chime.pitch=.7f;chime.Play();}
                flash=Mathf.Max(flash,.1f);
                idle=0;
            }
            ringTimer-=dt;
            if(!moved && age>4f && ringTimer<=0 && !drive.hasPath){
                ringTimer=3;
                goal=ClampGoal(Position+axis*.12f);
                destination=.7f;
            }
            if(heard && !remembered){
                motifTimer-=dt;
                if(motifTimer<=0){motifTimer=7;if(motif)motif.Play();}
            }
            float strength=awake?1+flash*6:.1f+.06f*Mathf.Sin(age*4);
            if(heard)echoAge+=dt;
            if(remembered){
                answerTime+=dt;
                int beat=Mathf.FloorToInt(answerTime/.57f);
                if(beat<3 && beat!=replyBeat){
                    replyBeat=beat;
                    if(chime){chime.pitch=1.36f-.1f*beat;chime.Play();}
                }
            }
            echo=Mathf.MoveTowards(echo,heard && (!remembered || answerTime<2.1f)?1:0,dt*.72f);
            breath=Mathf.Sin(age*2.7f)*.012f;
            visual.localPosition=Vector3.up*(.55f+breath+.28f*flash);
            visual.localRotation=Quaternion.Euler(-flash*20,0,Mathf.Sin(age*1.6f)*.9f);
            var direction=Ground(origin+axis)-Ground(origin);
            lamp.transform.position=rover.position+direction.normalized*.94f+Vector3.up*.82f;
            lamp.transform.rotation=Quaternion.LookRotation(direction.normalized+Vector3.down*.14f);
            lamp.intensity=strength*3;
            float litDoor=Hit(origin,Door);
            float litRadio=Hit(origin,Radio);
            if(awake && !finished){
                fade=Mathf.MoveTowards(fade,litDoor,dt*(litDoor>fade?.96f:.2f));
                charge=Mathf.Clamp01(charge+dt*(remembered && answerTime>1.8f && litDoor>.75f && fade>.65f?.63f:-.36f));
                radio=Mathf.Clamp01(radio+dt*(litRadio>.65f?1.3f:-.6f));
                if(radio>=1 && !heard){
                    heard=true;SeraLog.Stage("heard");motifTimer=7;if(motif)motif.Play();Say("ADA, 32   /   Sera mühendisi   •   12 yıl önce\n«Seni ilk çalıştırdığım geceyi hatırlıyor musun?»");if(chime)chime.Play();
                }
                if(heard && !remembered && echoAge>4.8f && storyAge>4.5f){
                    if(!spokeFirstNight && Vector2.Distance(Position,Hand)<.142f && blinks==0){
                        spokeFirstNight=true;Say("«İlk gece de bana böyle cevap vermiştin.»");
                    }
                }
                if(charge>=1){
                    finished=true;SeraLog.Stage("finished");if(chime)chime.Play();
                    Say("Ada’nın yağmurluğu. On iki yıl sonra feneri hâlâ yanıyor.");
                }
            }
            if(finished){iris=Mathf.MoveTowards(iris,1,dt*.63f);zoom=Mathf.MoveTowards(zoom,epilogue && storyAge>3?0:1,dt*.46f);}
            if(finished && storyAge>6 && !epilogue){
                epilogue=true;
                Say("CANLI SİNYAL   /   «MOTE? On iki yıldır o üç ışığı bekliyorum.»");
            }
            float focus=Mathf.SmoothStep(0,1,zoom);
            float close=echo*Mathf.SmoothStep(0,1,1-Vector2.Distance(Position,Hand)/.4f);
            cam.orthographicSize=Mathf.Lerp(Mathf.Lerp(Mathf.Max(4.46f,8.48f/cam.aspect),3.05f,close),2.52f,focus);
            Vector3 center=Ground(Vector2.Lerp(Vector2.Lerp(new Vector2(1,.5f),new Vector2(.77f,.505f),close),new Vector2(1.358f,.733f),focus));
            cam.transform.position=center-cam.transform.forward*24;
            if(heard && !remembered && echoAge>1.6f && !reportedHand){
                reportedHand=true;Mark("ada",Hand);
            }
            if(heard && !remembered && !drive.pathPending && v<.02f && Vector2.Distance(Position,Hand)<.142f && !reportedDoor){
                reportedDoor=true;Mark("beside",Position+Vector2.up*.04f);
            }
            if(remembered && answerTime>2.5f && answerTime-dt<=2.5f)Mark("route",new Vector2(1.22f,.47f));
            if(remembered && reportedDoor && answerTime>2.5f && v<.02f && Vector2.Distance(origin,Door)<.52f){
                reportedDoor=false;Mark("near",Door);
            }
            if(finished && iris>=1 && zoom>=1 && !epilogue && !reportedOpen){reportedOpen=true;Mark("opened",Door);}
            destination=Mathf.MoveTowards(destination,0,dt*1.2f);
            float reply=remembered && answerTime<1.7f?1-Mathf.SmoothStep(0,1,Mathf.Repeat(answerTime,.57f)/.38f):0;
            glass.SetVector("_Echo",new Vector4(echo,flash*3,reply,remembered?1:0));
            glass.SetVector("_Foot",new Vector4(foot.x,foot.y,0,0));
            glass.SetVector("_Goal",new Vector4(goal.x,goal.y,destination,0));
            glass.SetVector("_Beam",new Vector4(origin.x,origin.y,axis.x,axis.y));
            glass.SetVector("_State",new Vector4(strength,fade,iris,radio));
        }
        float Hit(Vector2 origin,Vector2 point){
            Vector2 ray=point-origin;
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.955f,.996f,Vector2.Dot(ray.normalized,axis)))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.81f,ray.magnitude)));
        }
        GUIStyle caption;
        void OnGUI(){
            if(!ready || !cam)return;
            var safe=Screen.safeArea;
            if(caption==null)caption=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,wordWrap=true};
            caption.fontSize=Mathf.Max(14,Mathf.RoundToInt(Mathf.Min(safe.width/46,safe.height/23)));
            caption.normal.textColor=new Color(.86f,.99f,1);
            if(storyAge<5.8f || stats){
                var r=new Rect(safe.x+safe.width*.1f,Screen.height-safe.y-safe.height*.15f,safe.width*.8f,safe.height*.13f);
                GUI.color=new Color(.01f,.055f,.093f,.89f);GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;
                GUI.Label(r,stats?seconds.ToString("0")+" / 180 sn    •    FPS "+(frames/Mathf.Max(.01f,seconds)).ToString("0.0")+"    •    En düşük 1 sn "+(minFps==999?"—":minFps.ToString("0.0"))+"    •    p95 "+SeraLog.P95Ms().ToString("0.0")+" ms":line,caption);
            }
        }
        void OnApplicationFocus(bool focus){if(!focus){SeraLog.focusLost++;CancelTouch();}}
        void OnDestroy(){
#if ENABLE_INPUT_SYSTEM
            if(ready)UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.Disable();
#endif
            if(instance.valid)instance.Remove();
            if(data)Destroy(data);
            foreach(var m in mats)Destroy(m);
            foreach(var a in GetComponents<AudioSource>())if(a.clip)Destroy(a.clip);
        }
    }
}
