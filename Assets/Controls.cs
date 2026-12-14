using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wrenchkin
{
    public sealed partial class Relay
    {
        static readonly string[] Names={"WHEELS","MOTOR","CELL","CARRIER"};
        static readonly string[] Labels={"LEFT","CENTRE","RIGHT","REVERSE"};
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
        internal static Rect PadRect(int n,Rect a,float h)=>SafeRect(a,h,n==3?.81f:.02f+n*.25f,.765f,n==3?.17f:.24f,.204f);
        internal static int PadAt(Vector2 point,Rect safe,float height) {
            for(int i=0;i<4;i++)if(PadRect(i,safe,height).Contains(point))return i;
            return -1;
        }
        Rect Control(int n) => PadRect(n,Screen.safeArea,Screen.height);
        int drivePad=-1;
        int finger=-1;
        bool requireRelease;
        Rect lastSafe;
        internal bool scriptedInput;
        internal int SelectedPad=>drivePad;
        internal void CancelPad(){
            drivePad=finger=-1;
            requireRelease=true;
            SetDrive(0,0);
        }
        // Capture one finger. Sliding between lanes never engages the opposite pedal.
        internal void ReadPad(int id, Vector2 position, bool began, bool down, Rect safe,float height){
            if(!down){drivePad=finger=-1;requireRelease=false;SetDrive(0,0);return;}
            if(requireRelease || (finger!=-1 && finger!=id))return;
            if(finger==-1){
                if(!began)return;
                int next=PadAt(position,safe,height);
                if(next<0)return;
                finger=id;drivePad=next;
            }else if(drivePad!=3){
                float x=(position.x-safe.x)/safe.width;
                if(x>.795f){CancelPad();return;}
                drivePad=x<.265f?0:x<.515f?1:2;
            }else if(position.x<safe.x+.79f*safe.width)CancelPad();
        }
        void ApplyPad(){
            if(drivePad<0)return;
            bool home=run.State==Phase.Loaded;
            float target=drivePad==3?laneAim:drivePad==1?0:
                Mission==1?(drivePad==0?-2.70f:2.53f):(drivePad==0?-1:1)*(Mission==0?2.45f:2.85f);
            float z=body.position.z;
            if(drivePad!=3){
                // Funnel into the first scanner and the final recovery pad.
                if(Mission==0 && z>3.1f && z<8.5f)target=0;
                if(home?z<6.4f:z>pickup.z-5.5f)target=0;
            }
            float power=(home?-1:1)*(drivePad==3?-1:1);
            SetDrive(power,Mathf.Abs(target-laneAim)<.035f?0:Mathf.Sign(target-laneAim));
        }
        void OnApplicationFocus(bool focus){
            if(!focus && lab!=null && LabMoving)LabPause(true);
            if(!focus && run!=null && run.Active && !scriptedInput)CancelPad();
        }
        void PollPad(){
            Rect safe=Screen.safeArea;
            if(lastSafe!=safe){if(finger!=-1)CancelPad();lastSafe=safe;}
#if ENABLE_INPUT_SYSTEM
            var screen=Touchscreen.current;
            if(screen!=null){
                bool any=false;
                foreach(var t in screen.touches){
                    if(!t.press.isPressed)continue;
                    any=true;
                    int id=t.touchId.ReadValue();
                    if(finger!=-1 && finger!=id)continue;
                    var p=t.position.ReadValue();
                    ReadPad(id,new Vector2(p.x,Screen.height-p.y),t.press.wasPressedThisFrame,true,safe,Screen.height);
                    if(finger==id)return;
                }
                if(any){CancelPad();return;}
            }
            var m=Mouse.current;
            if(m!=null && m.leftButton.isPressed){
                var p=m.position.ReadValue();
                ReadPad(0,new Vector2(p.x,Screen.height-p.y),m.leftButton.wasPressedThisFrame,true,safe,Screen.height);
                return;
            }
#else
            for(int i=0;i<Input.touchCount;i++){
                var t=Input.GetTouch(i);
                if(t.phase==TouchPhase.Ended || t.phase==TouchPhase.Canceled || (finger!=-1 && finger!=t.fingerId))continue;
                ReadPad(t.fingerId,new Vector2(t.position.x,Screen.height-t.position.y),t.phase==TouchPhase.Began,true,safe,Screen.height);return;
            }
            if(Input.GetMouseButton(0)){
                ReadPad(0,new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y),Input.GetMouseButtonDown(0),true,safe,Screen.height);return;
            }
#endif
            if(drivePad>=0 || requireRelease)ReadPad(-1,Vector2.zero,false,false,safe,Screen.height);
        }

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
            if(lab!=null){LabInput();return;}
            if(scriptedInput || run==null || !run.Active || paused || qaPanel) return;
            PollPad();
            if(drivePad>=0 || requireRelease)return;
            bool left=false,right=false,back=false,drive=false;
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
            if(qaPanel){QaGui(button,box);return;}
            if(lab!=null){LabGui();return;}
            if(mainMenu) {Home();return;}
            if(run.State==Phase.Workshop) {Garage();if(offer<0)QaGui(button,box);return;}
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
                    Panel(Area(.25f,.2f,.50f,.71f),Navy);
                    Text(.3f,.23f,.4f,.08f,"MISSION PAUSED");
                    if(Tap(.29f,.33f,.42f,.13f,"RESUME",true))PauseRun(false);
                    if(Tap(.29f,.48f,.42f,.13f,"RESTART")){Workshop();Launch();}
                    if(Tap(.29f,.63f,.42f,.13f,"RETURN TO GARAGE"))Workshop();
                    if(qa!=null && Tap(.29f,.77f,.42f,.113f,"REPORT  /  RAPOR"))qaPanel=true;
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
                float x=view.z>0?Mathf.Clamp((view.x-Screen.safeArea.x)/Screen.safeArea.width,.28f,.72f):.5f;
                float y=loaded ? .59f : .287f;
                if(Mission==1 && bot.position.z>2 && bot.position.z<26) {
                    Panel(Area(.015f,.37f,.205f,.077f),Navy);
                    FitLabel(Area(.015f,.37f,.205f,.077f),"< RAMP",center);
                    Panel(Area(.78f,.37f,.205f,.077f),Navy);
                    FitLabel(Area(.78f,.37f,.205f,.077f),build.wheels==2?"TOO WIDE":"CHANNEL >",center);
                }
                if(Mission==2){
                    for(int i=0;i<2;i++)Panel(Area(.21f+i*.052f,.213f,.046f,.024f),(run.Fuses&(1<<i))!=0?Aqua:Amber);
                }
                Panel(Area(x-.092f,y,.184f,.067f),Navy);
                FitLabel(Area(x-.092f,y,.184f,.067f),direction+GoalName,center);
                for(int i=0;i<4;i++) {
                    var r=Control(i);
                    bool selected=i==drivePad;
                    bool teach=Mission==0 && build.deliveries==0 && i==1 && gas==0;
                    Panel(r,selected?Aqua:i==3?new Color(.44f,.18f,.12f,.97f):teach?Amber:Navy);
                    var stripe=r;stripe.height=r.height*.052f;
                    Panel(stripe,i==3?Amber:SteelTint);
                    string word=i==3?(loaded?"FORWARD":"REVERSE"):Labels[i];
                    FitLabel(r,i==3?word:word+"\n"+(loaded?"RETURN":"DRIVE"),selected||teach?dark:center);
                }
                string hint=elapsed<bannerEnd?banner:stall>1?"Release to brake. Use TOW to recover.":
                    Mission==0?(loaded?"Hold CENTRE to take the core home.":"Hold CENTRE to drive. Lift to brake. Slide to steer."):
                    Mission==2 && Mathf.Abs(bot.position.z-28.6f)<3?"Moving bridge. Stay near the centre.":
                    Mission==2 && Mathf.Abs(bot.position.z-17)<3?"Coolant spill. Steer gently.":
                    Mission==2 && !run.CanLift?"Cross both amber switches to unlock the reactor.":
                    Mission==1 && Mathf.Abs(bot.position.z-34)<5?"Brake at the stripe. Cross when clear.":
                    Mission==1 && bot.position.z<24?(build.wheels==2?"Ridge: use the LEFT ramp.":"Left ramp or narrow right channel."):
                    loaded?"Hold CENTRE to deliver.":"Steer toward the amber pad.";
                Panel(Area(.09f,.667f,.82f,.085f),Navy);
                FitLabel(Area(.1f,.667f,.80f,.085f),hint,center);
            } else {
                bool win=run.State==Phase.Delivered;
                Panel(Area(.025f,.055f,.53f,.89f),Navy);
                Text(.05f,.09f,.47f,.09f,win?Payoff[Mission]:"RECOVERY FAILED");
                FitLabel(Area(.05f,.18f,.48f,.12f),win?"+"+run.Reward+" CR":"TRY AGAIN",title);
                Text(.05f,.31f,.47f,.13f,win?"MEDALS "+run.Stars+"/3   |   SIGNALS "+CountSignals+"/3\n"+elapsed.ToString("0.0")+" s  /  "+Mathf.RoundToInt(run.Energy)+" cell left":run.Hint);
                Text(.05f,.44f,.47f,.11f,win?(Mission<2?"Next: "+Brief[Mission+1]:"Grid online. Replay for all nine medals."):
                    "Check your build or try another line.");
                if(Tap(.05f,.57f,.47f,.12f,win&&Mission<2?"NEXT CONTRACT":win?"MISSION BOARD":"RETRY",true)) {
                    if(!win){Workshop();Launch();} else if(Mission<2)ChooseMission(Mission+1); else {ShowMenu();page=1;}
                    return;
                }
                if(Tap(.05f,.72f,.22f,.13f,win?"UPGRADES":"MODIFY"))Workshop();
                if(Tap(.29f,.72f,.23f,.13f,win?"REPLAY":"MENU")) {if(win){Workshop();Launch();}else ShowMenu();}
            }
            GUI.backgroundColor=old;
            QaGui(button,box);
        }

        int page;
        bool showQA=true;
        GUIStyle center,dark;
        static readonly Color Navy=new Color(.025f,.065f,.104f,.96f);
        static readonly Color Aqua=new Color(.18f,.94f,.82f);
        static readonly Color Amber=new Color(1,.66f,.19f);
        readonly GUIContent caption=new GUIContent();
        void FitLabel(Rect bounds,string label,GUIStyle style)
        {
            caption.text=label;
            int normal=style.fontSize;
            try {
                while(style.fontSize>11 && (style.CalcHeight(caption,bounds.width)>bounds.height ||
                    (!style.wordWrap && style.CalcSize(caption).x>bounds.width)))style.fontSize--;
                GUI.Label(bounds,caption,style);
            } finally {style.fontSize=normal;}
        }
        void Text(float x,float y,float w,float h,string label) {FitLabel(Area(x,y,w,h),label,small);}
        bool Tap(float x,float y,float w,float h,string text,bool featured=false)
        {
            var r=Area(x,y,w,h);
            bool shine=featured && GUI.enabled;
            Panel(r,shine?Aqua:new Color(.103f,.195f,.26f,.98f));
            Panel(new Rect(r.x,r.y,r.width*.015f,r.height),shine?Amber:SteelTint);
            FitLabel(r,text,shine?dark:center);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        static readonly Color SteelTint=new Color(.39f,.64f,.69f);
        int NextJob=>!build.MissionCompleted(0)?0:!build.MissionCompleted(1)?1:2;
        internal int preview, offer=-1;
        internal int Page=>page;
        internal bool AtHome=>mainMenu;
        internal void OpenPage(int id) {
            page=id;preview=NextJob;Tone(0);
        }
        internal void Shop() {ChooseMission(NextJob);slot=2;}
        internal void RequestPart(int index) {
            if(run.State==Phase.Workshop && !mainMenu && index>=0 && index<5)offer=index;
        }
        internal bool ConfirmPart() {
            int id=offer; offer=-1;
            if(id<0 || run.State!=Phase.Workshop || mainMenu)return false;
            if(id<4)return !build.Owns(id,2) && Equip(id,2);
            if(!build.BuyReserve())return false;
            Save();Tone(1);return true;
        }
        static readonly string[] Benefits={
            "Wider grip on ice. Too wide for the channel.",
            "More pulling power uphill. Drains faster.",
            "Extra range for detours and heavy loads.",
            "Lower centre of mass on the rocking deck.",
            "One +35 cell boost per run. Tap it before empty."
        };
        void PurchasePanel(){
            int id=offer, price=id==4?100:Profile.Price(id);
            Panel(Area(.04f,.19f,.52f,.65f),Navy);
            Text(.07f,.22f,.46f,.09f,"UPGRADES    /    "+build.credits+" CR");
            string delta="Auxiliary reserve  /  +35 cell";
            if(id<4){
                var after=Decode(JsonUtility.ToJson(build));
                after.Fit((Socket)id,2);
                delta=(build.Get((Socket)id)==0?"Empty":Parts[id,0])+"   >   "+Parts[id,1]+"\n"+build.Mass+" kg   >   "+after.Mass+" kg";
            }
            Text(.07f,.32f,.46f,.14f,delta);
            Text(.07f,.46f,.46f,.14f,Benefits[id]);
            if(Tap(.07f,.635f,.2f,.14f,"CANCEL"))offer=-1;
            if(Tap(.29f,.635f,.24f,.14f,"BUY & FIT\n"+price+" CR",true))ConfirmPart();
        }
        static readonly string[] RouteNotes={
            "Hold CENTRE. Lift to brake. After pickup hold CENTRE again to return.",
            "Time the shuttle. Compact fits the tunnel. Ridge takes the climb.",
            "Hit both switches. Slow on ice and the moving deck. Use Long + Cradle."
        };
        void Board(){
            Panel(Area(.51f,.045f,.465f,.91f),Navy);
            for(int i=0;i<3;i++){
                string state=build.MissionCompleted(i)?build.Best(i)+" / 3":build.MissionUnlocked(i)?"OPEN":"LOCKED";
                if(Tap(.055f,.235f+i*.172f,.415f,.144f,"0"+(i+1)+"    "+NamesOfJobs[i]+"\n"+state,i==preview))preview=i;
            }
            int m=preview;
            Text(.54f,.08f,.4f,.115f,Brief[m]);
            // Plot the outward route from the dock to the payload.
            for(int j=0;j<=32;j++){
                float t=j/32f;
                float offset=m==2?(t<.35f?-.046f:t<.72f?.046f:0):0;
                bool fork=m==1&&t>.20f&&t<.42f;
                float x=.55f+t*.365f;
                Panel(Area(x,.29f+(fork?-.046f:offset),.012f,.012f),Aqua);
                if(fork)Panel(Area(x,.336f,.012f,.012f),Amber);
            }
            Panel(Area(.54f,.275f,.021f,.043f),Aqua);
            Panel(Area(.91f,.275f,.021f,.043f),Amber);
            Text(.54f,.38f,.402f,.144f,RouteNotes[m]);
            Text(.54f,.54f,.402f,.079f,(100+100*m)+" CR + bonuses  /  Best "+build.Best(m)+" of 3");
            Text(.54f,.62f,.402f,.13f,"Medals   /   Deliver   +   Find all 3 signals   +   Save 40% cell without a tow");
            GUI.enabled=build.MissionUnlocked(m);
            if(Tap(.54f,.78f,.4f,.126f,GUI.enabled?"PREPARE ROVER":"FINISH 0"+m+" FIRST",true))ChooseMission(m);
            GUI.enabled=true;
        }
        void Home()
        {
            Panel(Area(.025f,.045f,.46f,.91f),Navy);
            for(int i=0;i<3;i++)Panel(Area(.055f+i*.14f,.914f,.128f,.012f),build.MissionCompleted(i)?Aqua:SteelTint);
            FitLabel(Area(.055f,.069f,.415f,.12f),page==0?"WRENCHKIN":page==1?"MISSIONS":page==2?"SETTINGS":"PROGRESS",title);
            if(page==0) {
                Text(.055f,.189f,.403f,.065f,"KURTARMA LABORATUVARI    /    "+SavedCount+" / 10");
                Text(.055f,.257f,.403f,.116f,SavedCount==10?"Hepsi evde. 30 yıldızı toplayabilir misin?":"Yardım sinyali var! MOTE’a iki araç tak, küçük robotları eve getir.");
                if(Tap(.055f,.39f,.405f,.138f,SavedCount==0?"KURTARMAYA BAŞLA":"LABORATUVARA DÖN",true)){OpenLab(Mathf.Min(9,SavedCount));return;}
                if(Tap(.055f,.546f,.405f,.103f,"KLASİK SÜRÜŞ  /  MISSIONS"))OpenPage(1);
                if(Tap(.055f,.664f,.193f,.103f,"GARAGE"))ChooseMission(NextJob);
                if(Tap(.265f,.664f,.195f,.103f,"UPGRADES"))Shop();
                if(Tap(.055f,.783f,.193f,.103f,"PROGRESS"))OpenPage(3);
                if(Tap(.265f,.783f,.195f,.103f,"SETTINGS"))OpenPage(2);
            } else if(page==1)Board();
            else if(page==3) {
                Text(.055f,.2f,.41f,.09f,build.deliveries+" deliveries   /   "+build.credits+" CR");
                for(int i=0;i<3;i++){
                    Text(.055f,.31f+i*.145f,.412f,.076f,build.MissionCompleted(i)?Payoff[i]:NamesOfJobs[i]+"   /   OFFLINE");
                    for(int j=0;j<3;j++)Panel(Area(.055f+j*.14f,.395f+i*.145f,.127f,.024f),build.Best(i)>j?Amber:SteelTint);
                }
            } else {
                if(Tap(.055f,.21f,.4f,.097f,"SOUND    "+(build.muted?"OFF":"ON"))){build.muted=!build.muted;Save();Tone(0);}
                if(Tap(.055f,.324f,.4f,.097f,"MUSIC    "+(build.musicOff?"OFF":"ON"))){build.musicOff=!build.musicOff;Save();}
                if(Tap(.055f,.438f,.4f,.097f,"HAPTICS    "+(build.noHaptics?"OFF":"ON"))){build.noHaptics=!build.noHaptics;Save();Tone(1);}
                if(Tap(.055f,.552f,.4f,.097f,"STEERING    "+(build.steering==1?"GENTLE":build.steering==2?"FAST":"NORMAL"))){build.steering=(build.steering+1)%3;Save();}
                if(qa!=null && Tap(.055f,.666f,.4f,.097f,"REPORT  /  RAPOR",true))qaPanel=true;
            }
            if(page!=0 && Tap(.055f,.8f,.4f,.098f,"BACK"))page=0;
        }
        void Garage()
        {
            if(offer>=0){PurchasePanel();return;}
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
                if(Tap(.711f,.226f+.14f*(j-1),.259f,.126f,label,selected!=j)){if(owned)Equip(slot,j);else RequestPart(slot);}
                GUI.enabled=true;
            }
            if(Tap(.711f,.509f,.259f,.099f,"REMOVE"))SelectPart(slot,0);
            GUI.enabled=!build.reserveInstalled && build.credits>=100;
            if(Tap(.711f,.625f,.259f,.108f,build.reserveInstalled?"RESERVE FITTED":"RESERVE +35 / 100 CR"))RequestPart(4);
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
