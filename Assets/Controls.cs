using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wrenchkin
{
    public sealed partial class Relay
    {
        static readonly string[] Names={"WHEELS","MOTOR","CELL","CARRIER"};
        static readonly string[] Labels={"<",">","BACK","DRIVE"};
        static readonly string[,] Parts={
            {"Compact / 1.78 m","Ridge / 2.40 m"},
            {"Eco / 30 Nm","Climb / 68 Nm"},
            {"Light / 58","Long / 110"},
            {"Mast / light","Cradle / stable"}
        };
        Rect Area(float x,float y,float w,float h)
        {
            return SafeRect(Screen.safeArea,Screen.height,x,y,w,h);
        }
        internal static Rect SafeRect(Rect a,float height,float x,float y,float w,float h)
        {
            return new Rect(a.x+x*a.width,height-a.yMax+y*a.height,w*a.width,h*a.height);
        }
        internal static Rect PadRect(int n,Rect a,float h)=>SafeRect(a,h,n<2 ? .03f+n*.15f : .68f+(n-2)*.15f,.77f,.137f,.18f);
        Rect Control(int n) => PadRect(n,Screen.safeArea,Screen.height);
        bool Inside(Rect r,Vector2 p) => r.Contains(new Vector2(p.x,Screen.height-p.y));
        bool Held(Rect r)
        {
#if ENABLE_INPUT_SYSTEM
            if(Touchscreen.current!=null)
                foreach(var touch in Touchscreen.current.touches)
                    if(touch.press.isPressed && Inside(r,touch.position.ReadValue())) return true;
            return Mouse.current!=null && Mouse.current.leftButton.isPressed && Inside(r,Mouse.current.position.ReadValue());
#else
            for(int i=0;i<Input.touchCount;i++)
                if(Inside(r,Input.GetTouch(i).position)) return true;
            return Input.GetMouseButton(0) && Inside(r,Input.mousePosition);
#endif
        }
        internal bool scriptedInput;
        internal void SetDrive(float power,float turn)
        {
            float nextGas=Mathf.Clamp(power,-1,1), nextSteer=Mathf.Clamp(turn,-1,1);
            if(nextGas!=gas || nextSteer!=steer) QaInput(nextGas,nextSteer);
            gas=nextGas;
            steer=nextSteer;
        }
        void Update()
        {
            QaFrame();
            if(scriptedInput || run==null || !run.Active || paused || qaPanel) return;
            bool left=Held(Control(0)),right=Held(Control(1)),back=Held(Control(2)),drive=Held(Control(3));
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;
            if(k!=null) { left|=k.aKey.isPressed; right|=k.dKey.isPressed; back|=k.sKey.isPressed; drive|=k.wKey.isPressed; }
#else
            left|=Input.GetKey(KeyCode.A); right|=Input.GetKey(KeyCode.D);
            back|=Input.GetKey(KeyCode.S); drive|=Input.GetKey(KeyCode.W);
#endif
            SetDrive((drive?1:0)-(back?1:0),(right?1:0)-(left?1:0));
        }
        GUIStyle button,box,title,small;
        void Panel(Rect r,Color color)
        {
            var previous=GUI.color; GUI.color=color;
            GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=previous;
        }
        void Bar(Rect r,float fraction,Color color)
        {
            Panel(r,new Color(.05f,.09f,.13f,.95f));
            r.width*=Mathf.Clamp01(fraction); Panel(r,color);
        }
        void OnGUI()
        {
            if(run==null) return;
            int size=Mathf.Max(12,Mathf.RoundToInt(Mathf.Min(Screen.safeArea.width/51,Screen.safeArea.height/24)));
            if(button==null || button.fontSize!=size) {
                button=new GUIStyle(GUI.skin.button){fontSize=size,fontStyle=FontStyle.Bold,wordWrap=true};
                box=new GUIStyle(GUI.skin.box){fontSize=size,alignment=TextAnchor.MiddleCenter,wordWrap=true};
                title=new GUIStyle(GUI.skin.label){fontSize=size*2,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
                small=new GUIStyle(GUI.skin.label){fontSize=Mathf.Max(11,size-2),alignment=TextAnchor.MiddleLeft,wordWrap=true};
                title.normal.textColor=Color.white; small.normal.textColor=new Color(.8f,.92f,.95f);
            }
            if(center==null || center.fontSize!=size){
                center=new GUIStyle(small){alignment=TextAnchor.MiddleCenter,fontSize=size,fontStyle=FontStyle.Bold};
                center.normal.textColor=Color.white;
                dark=new GUIStyle(center);dark.normal.textColor=Navy;
            }
            Color old=GUI.backgroundColor;
            if(mainMenu) {Home();return;}
            if(run.State==Phase.Workshop) {Garage();QaGui(button,box);return;}
            if(run.Active) {
                bool loaded=run.State==Phase.Loaded;
                
                Vector3 target=Goal;
                float distance=Vector2.Distance(new Vector2(bot.position.x,bot.position.z),new Vector2(target.x,target.z));
                Panel(Area(.02f,.02f,.72f,.175f),Navy);
                Text(.04f,.031f,.68f,.055f,MissionTitle+"   /   "+GoalName+"   "+distance.ToString("0.0")+" m");
                Text(.04f,.083f,.69f,.05f,"CELL "+Mathf.CeilToInt(run.Energy)+"    |    "+(loaded?run.LoadKg+" kg":"OUTBOUND")+"   |   SIGNALS "+CountSignals+"/3   |   "+elapsed.ToString("0")+" s");
                Bar(Area(.04f,.145f,.675f,.021f),run.Energy/build.Capacity,Aqua);
                if(Tap(.76f,.023f,.22f,.13f,paused?"RESUME":"PAUSE",true)) {PauseRun(!paused);return;}
                if(paused) {
                    Panel(Area(.25f,.2f,.50f,.65f),Navy);
                    Text(.3f,.23f,.4f,.08f,"MISSION PAUSED");
                    if(Tap(.29f,.33f,.42f,.13f,"RESUME",true))PauseRun(false);
                    if(Tap(.29f,.48f,.42f,.13f,"RESTART")){Workshop();Launch();}
                    if(Tap(.29f,.63f,.42f,.13f,"RETURN TO GARAGE"))Workshop();
                    return;
                }
                GUI.enabled=elapsed>=towReady;
                if(Tap(.02f,.225f,.16f,.105f,"TOW")) ReturnToRoad();
                GUI.enabled=true;
                if(build.reserveInstalled && !run.UsedReserve && Tap(.82f,.225f,.16f,.105f,"+35 CELL") && run.Reserve()) {
                    Announce("RESERVE CONNECTED"); Tone(0);
                }
                var view=eye.WorldToScreenPoint(target);
                string direction=target.x<bot.position.x-1?"< ":target.x>bot.position.x+1?"> ":"";
                float x=view.z>0?Mathf.Clamp((view.x-Screen.safeArea.x)/Screen.safeArea.width,.22f,.78f):.5f;
                float y=loaded ? .665f : .287f;
                if(Mission==1 && bot.position.z>2 && bot.position.z<26) {
                    Panel(Area(.015f,.37f,.205f,.077f),Navy);
                    GUI.Label(Area(.015f,.37f,.205f,.077f),"< RAMP",center);
                    Panel(Area(.78f,.37f,.205f,.077f),Navy);
                    GUI.Label(Area(.78f,.37f,.205f,.077f),build.wheels==2?"TOO WIDE":"CHANNEL >",center);
                }
                if(Mission==2){
                    for(int i=0;i<2;i++)Panel(Area(.21f+i*.052f,.213f,.046f,.024f),(run.Fuses&(1<<i))!=0?Aqua:Amber);
                }
                Panel(Area(x-.092f,y,.184f,.067f),Navy);
                GUI.Label(Area(x-.092f,y,.184f,.067f),direction+GoalName,center);
                for(int i=0;i<4;i++) {
                    var r=Control(i);
                    Panel(r,Held(r)?Aqua:(i==3?Amber:Navy));
                    GUI.Label(r,Labels[i],Held(r)||i==3?dark:center);
                }
                string hint=elapsed<bannerEnd?banner:stall>1?"Release DRIVE. Reverse or tap TOW.":
                    Mission==0?(loaded?"Hold BACK to return the core.":"Hold DRIVE. Release to brake."):
                    Mission==2 && !run.CanLift?"Cross both amber switches to unlock the reactor.":
                    Mission==1 && Mathf.Abs(bot.position.z-34)<5?"Brake at the stripe. Cross when clear.":
                    Mission==1 && bot.position.z<24?(build.wheels==2?"Ridge: use the LEFT ramp.":"Left ramp or narrow right channel."):
                    loaded?"Hold BACK to deliver.":"Steer toward the amber pad.";
                Panel(Area(.321f,.775f,.351f,.17f),Navy);
                GUI.Label(Area(.33f,.775f,.334f,.17f),hint,center);
            } else {
                bool win=run.State==Phase.Delivered;
                Panel(Area(.025f,.055f,.53f,.89f),Navy);
                Text(.05f,.09f,.47f,.09f,win?Payoff[Mission]:"RECOVERY FAILED");
                GUI.Label(Area(.05f,.18f,.48f,.12f),win?"+"+run.Reward+" CR":"TRY AGAIN",title);
                Text(.05f,.31f,.47f,.13f,win?"MEDALS "+run.Stars+"/3   |   SIGNALS "+CountSignals+"/3\n"+elapsed.ToString("0.0")+" s  /  "+Mathf.RoundToInt(run.Energy)+" cell left":run.Hint);
                Text(.05f,.44f,.47f,.11f,win?(Mission<2?"Next: "+Brief[Mission+1]:"Grid online. Replay for all nine medals."):
                    "Check your build or try another line.");
                if(Tap(.05f,.57f,.47f,.12f,win&&Mission<2?"NEXT CONTRACT":win?"MISSION BOARD":"RETRY",true)) {
                    if(!win){Workshop();Launch();} else if(Mission<2)ChooseMission(Mission+1); else {ShowMenu();page=1;}
                    return;
                }
                if(Tap(.05f,.72f,.22f,.13f,"GARAGE"))Workshop();
                if(Tap(.29f,.72f,.23f,.13f,win?"REPLAY":"MENU")) {if(win){Workshop();Launch();}else ShowMenu();}
            }
            GUI.backgroundColor=old;
            QaGui(button,box);
        }

        int page;
        bool showQA;
        GUIStyle center,dark;
        static readonly Color Navy=new Color(.025f,.065f,.104f,.96f);
        static readonly Color Aqua=new Color(.18f,.94f,.82f);
        static readonly Color Amber=new Color(1,.66f,.19f);
        void Text(float x,float y,float w,float h,string label) {GUI.Label(Area(x,y,w,h),label,small);}
        bool Tap(float x,float y,float w,float h,string text,bool featured=false)
        {
            var r=Area(x,y,w,h);
            bool shine=featured && GUI.enabled;
            Panel(r,shine?Aqua:new Color(.103f,.195f,.26f,.98f));
            Panel(new Rect(r.x,r.y,r.width*.015f,r.height),shine?Amber:SteelTint);
            GUI.Label(r,text,shine?dark:center);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        static readonly Color SteelTint=new Color(.39f,.64f,.69f);
        int NextJob=>!build.MissionCompleted(0)?0:!build.MissionCompleted(1)?1:2;
        void Home()
        {
            Panel(Area(.025f,.045f,.482f,.91f),Navy);
            for(int i=0;i<3;i++)Panel(Area(.055f+i*.142f,.913f,.132f,.012f),build.MissionCompleted(i)?Aqua:SteelTint);
            GUI.Label(Area(.055f,.069f,.43f,.12f),page==0?"WRENCHKIN":page==1?"CONTRACTS":"SETTINGS",title);
            if(page==0) {
                Text(.055f,.189f,.425f,.065f,"BUILD. TEST. CONQUER.    /    "+build.credits+" CR");
                Text(.055f,.259f,.42f,.124f,build.MissionCompleted(2)?"Station restored. Find 3 signals. Save 40% charge without a tow.":Brief[NextJob]);
                if(Tap(.055f,.408f,.42f,.16f,build.deliveries==0?"PLAY  /  FIRST RECOVERY":"CONTINUE  /  "+NamesOfJobs[NextJob],true)) {ChooseMission(NextJob);return;}
                if(Tap(.055f,.59f,.42f,.135f,"MISSION BOARD"))page=1;
                if(Tap(.055f,.75f,.2f,.134f,"GARAGE"))ChooseMission(NextJob);
                if(Tap(.27f,.75f,.205f,.134f,"SETTINGS"))page=2;
            } else if(page==1) {
                Text(.055f,.19f,.43f,.07f,"POWER RESTORED   "+(build.MissionCompleted(2)?3:NextJob)+" / 3");
                for(int i=0;i<3;i++) {
                    GUI.enabled=build.MissionUnlocked(i);
                    if(Tap(.055f,.28f+i*.166f,.42f,.144f,"0"+(i+1)+"   "+NamesOfJobs[i]+"    /    "+(GUI.enabled?build.Best(i)+" of 3":"LOCKED"),i==NextJob)) {ChooseMission(i);break;}
                }
                GUI.enabled=true;
            } else {
                if(Tap(.055f,.24f,.42f,.117f,"SOUND    "+(build.muted?"OFF":"ON"))){build.muted=!build.muted;Save();Tone(0);}
                if(Tap(.055f,.375f,.42f,.117f,"HAPTICS    "+(build.noHaptics?"OFF":"ON"))){build.noHaptics=!build.noHaptics;Save();Tone(1);}
                if(Debug.isDebugBuild && Tap(.055f,.509f,.42f,.11f,"DEVICE QA    "+(showQA?"ON":"OFF")))showQA=!showQA;
                Text(.055f,.64f,.42f,.11f,"Hold arrows to set your line. Release DRIVE to brake. TOW brings you to safety.");
            }
            if(page!=0 && Tap(.055f,.8f,.42f,.105f,"BACK"))page=0;
        }
        void Garage()
        {
            Panel(Area(.02f,.02f,.96f,.16f),Navy);
            Text(.035f,.023f,.74f,.067f,MissionTitle+"   /   "+build.credits+" CR   /   "+(Mission==2?86:54)+" kg cargo");
            Text(.035f,.085f,.73f,.086f,Brief[Mission]);
            if(Tap(.79f,.045f,.17f,.11f,"MENU")){ShowMenu();return;}
            for(int i=0;i<4;i++)
                if(Tap(.02f,.21f+.137f*i,.204f,.119f,Names[i]+"  /  "+build.Get((Socket)i),i==slot))slot=i;
            int selected=build.Get((Socket)slot);
            Panel(Area(.7f,.21f,.28f,.545f),Navy);
            for(int j=1;j<=2;j++) {
                bool owned=build.Owns(slot,j);
                int price=Profile.Price(slot);
                string label=Parts[slot,j-1]+"\n"+(selected==j?"FITTED":owned?"FIT":build.credits>=price?"BUY  "+price+" CR":price+" CR NEEDED");
                GUI.enabled=(owned||build.credits>=price)&&selected!=j;
                if(Tap(.711f,.226f+.14f*(j-1),.259f,.126f,label,selected!=j))Equip(slot,j);
                GUI.enabled=true;
            }
            if(Tap(.711f,.509f,.259f,.099f,"REMOVE"))SelectPart(slot,0);
            GUI.enabled=!build.reserveInstalled && build.credits>=100;
            if(Tap(.711f,.625f,.259f,.108f,build.reserveInstalled?"RESERVE FITTED":"RESERVE +35 / 100 CR") && build.BuyReserve()){Save();Tone(0);}
            GUI.enabled=true;
            Panel(Area(.02f,.779f,.64f,.199f),Navy);
            Text(.036f,.78f,.61f,.07f,build.Ready?build.Mass+" kg  /  "+build.Width.ToString("0.00")+" m  /  "+build.Torque+" Nm  /  "+build.Capacity+" cell  /  "+(build.carrier==2?"LOW":"HIGH"):"Fit all four modules first.");
            Text(.036f,.85f,.61f,.115f,Mission==0?"Starter fits. Collect 3 signals for +60 CR.":Mission==1?(build.wheels==2?"2.26 m channel too narrow. Use the left ramp.":"Ramp left / channel right. Climb adds torque."):"Heavy load: low cradle and long cell recommended.");
            GUI.enabled=build.Ready;
            if(Tap(.68f,.78f,.30f,.195f,"LAUNCH",true))Launch();
            GUI.enabled=true;
        }
    }
}
