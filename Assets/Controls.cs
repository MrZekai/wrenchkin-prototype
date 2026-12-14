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
            var a=Screen.safeArea;
            return new Rect(a.x+x*a.width,Screen.height-a.yMax+y*a.height,w*a.width,h*a.height);
        }
        Rect Control(int n) => Area(n<2 ? .03f+n*.15f : .68f+(n-2)*.15f,.77f,.137f,.18f);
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
            int size=Mathf.Max(12,Mathf.RoundToInt(Mathf.Min(Screen.safeArea.width/48,Screen.safeArea.height/22)));
            if(button==null || button.fontSize!=size) {
                button=new GUIStyle(GUI.skin.button){fontSize=size,fontStyle=FontStyle.Bold,wordWrap=true};
                box=new GUIStyle(GUI.skin.box){fontSize=size,alignment=TextAnchor.MiddleCenter,wordWrap=true};
                title=new GUIStyle(GUI.skin.label){fontSize=size*2,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
                small=new GUIStyle(GUI.skin.label){fontSize=Mathf.Max(11,size-2),alignment=TextAnchor.MiddleLeft,wordWrap=true};
                title.normal.textColor=Color.white; small.normal.textColor=new Color(.8f,.92f,.95f);
            }
            Color old=GUI.backgroundColor;
            if(mainMenu) {
                Panel(Area(.02f,.04f,.47f,.92f),new Color(.035f,.07f,.11f,.97f));
                GUI.Label(Area(.05f,.075f,.41f,.13f),"WRENCHKIN",title);
                GUI.Label(Area(.05f,.20f,.41f,.07f),"BUILD. TEST. CONQUER.",small);
                GUI.Label(Area(.05f,.28f,.41f,.13f),"Recovery Division | Bay 07\nRecover lost energy cores. Engineer your rover to survive.",small);
                GUI.backgroundColor=Color.cyan;
                if(GUI.Button(Area(.05f,.43f,.41f,.15f),"01  FIRST RECOVERY\n"+(build.MissionCompleted(0)?"COMPLETED / REPLAY":"TRAINING / 14 m"),button)) ChooseMission(0);
                GUI.enabled=build.MissionUnlocked(1);
                if(GUI.Button(Area(.05f,.61f,.41f,.15f),"02  THE RELAY\n"+(GUI.enabled?(build.MissionCompleted(1)?"COMPLETED / REPLAY":"RAMP / CHANNEL / GATES"):"LOCKED - FINISH MISSION 01"),button)) ChooseMission(1);
                GUI.enabled=true; GUI.backgroundColor=old;
                GUI.Label(Area(.05f,.79f,.41f,.12f),"MISSIONS "+(build.MissionCompleted(0)?1+(build.MissionCompleted(1)?1:0):0)+"/2   |   "+build.credits+" CR",small);
                return;
            }
            if(run.State==Phase.Workshop) {
                Panel(Area(.02f,.02f,.96f,.14f),new Color(.035f,.07f,.11f,.94f));
                GUI.Label(Area(.04f,.025f,.62f,.075f),MissionTitle+"   /   ENGINEERING",small);
                GUI.Label(Area(.04f,.095f,.63f,.055f),Mission==0?"Fit a rover. Pass the gate, collect the core, return.":"Choose a route: wide ramp or 2.06 m channel.",small);
                if(GUI.Button(Area(.78f,.035f,.19f,.105f),"MISSIONS",button)) {ShowMenu();return;}
                for(int i=0;i<4;i++) {
                    int id=build.Get((Socket)i);
                    GUI.backgroundColor=i==slot ? Color.cyan : Color.white;
                    if(GUI.Button(Area(.03f,.20f+.135f*i,.21f,.115f),Names[i]+(id>0?"  "+id:"  -"),button)) slot=i;
                }
                int selected=build.Get((Socket)slot);
                for(int j=0;j<2;j++) {
                    GUI.backgroundColor=selected==j+1 ? Color.cyan : Color.white;
                    if(GUI.Button(Area(.70f,.25f+.15f*j,.28f,.13f),Parts[slot,j],button)) SelectPart(slot,j+1);
                }
                GUI.backgroundColor=old;
                GUI.enabled=selected!=0;
                if(GUI.Button(Area(.70f,.56f,.28f,.10f),"REMOVE",button)) SelectPart(slot,0);
                GUI.enabled=true;
                if(GUI.Button(Area(.70f,.67f,.28f,.10f),"AUTO FIT",button)) FitRecommended();
                GUI.Box(Area(.03f,.80f,.62f,.16f),build.Ready ?
                    build.Mass+" kg  |  "+build.Width.ToString("0.00")+" m wide  |  "+build.Capacity+" cell\n"+(Mission==1&&build.Width>2.06f?"Use the left ramp":"Compact route compatible") : "Install all four parts",box);
                GUI.enabled=build.Ready; GUI.backgroundColor=Color.cyan;
                if(GUI.Button(Area(.68f,.80f,.30f,.16f),"LAUNCH",button)) Launch();
                GUI.enabled=true; GUI.backgroundColor=old;
                QaGui(button,box);
                return;
            }
            if(run.Active) {
                bool loaded=run.State==Phase.Loaded;
                float distance=Vector2.Distance(new Vector2(bot.position.x,bot.position.z),new Vector2(0,loaded?0:pickup.z));
                Panel(Area(.02f,.02f,.72f,.18f),new Color(.035f,.07f,.11f,.94f));
                GUI.Label(Area(.035f,.028f,.69f,.06f),MissionTitle+"  |  "+(loaded?"2/2  RETURN TO CYAN DOCK":"1/2  REACH AMBER CORE")+"  "+distance.ToString("0.0")+" m",small);
                GUI.Label(Area(.035f,.085f,.68f,.05f),"CELL "+Mathf.CeilToInt(run.Energy)+"   |   "+(loaded?"CARGO +54 kg":"CARGO EMPTY")+"   |   "+elapsed.ToString("0")+" s",small);
                Bar(Area(.035f,.144f,.69f,.024f),run.Energy/build.Capacity,Color.cyan);
                if(GUI.Button(Area(.77f,.025f,.21f,.13f),paused?"RESUME":"PAUSE",button)) PauseRun(!paused);
                if(paused) {
                    Panel(Area(.27f,.26f,.46f,.46f),new Color(.035f,.07f,.11f,.98f));
                    GUI.Box(Area(.30f,.28f,.40f,.10f),"MISSION PAUSED",box);
                    if(GUI.Button(Area(.31f,.40f,.38f,.12f),"RESUME",button)) PauseRun(false);
                    if(GUI.Button(Area(.31f,.55f,.38f,.12f),"ABORT TO WORKSHOP",button)) Workshop();
                    return;
                }
                Vector3 target=loaded?V(0,.1f,0):pickup;
                Vector3 view=eye.WorldToScreenPoint(target);
                if(view.z>0) {
                    var r=new Rect(Mathf.Clamp(view.x-size*4,Screen.safeArea.x,Screen.safeArea.xMax-size*8),Mathf.Clamp(Screen.height-view.y-size*3,Screen.height*.22f,Screen.height*.68f),size*8,size*2.2f);
                    GUI.backgroundColor=loaded?Color.cyan:new Color(1,.65f,.2f);
                    GUI.Box(r,loaded?"HOME":"CORE",box); GUI.backgroundColor=old;
                }
                for(int i=0;i<4;i++) {
                    GUI.backgroundColor=Held(Control(i))?Color.cyan:Color.white;
                    GUI.Box(Control(i),Labels[i],button);
                }
                GUI.backgroundColor=old;
                string hint=stall>1?"Blocked: reverse, then realign." :
                    Mission==0?(loaded?"Hold BACK to return. Steer to stay on the deck.":"Hold DRIVE. Pass between the lit gate posts.") :
                    bot.position.z<22?(build.Width>2.06f?"Wide rover: left ramp.":"Compact: right channel or left ramp."):
                    "Watch the moving amber gate. Use the marked openings.";
                GUI.Box(Area(.32f,.78f,.36f,.15f),hint,box);
            } else {
                Panel(Area(.18f,.22f,.64f,.56f),new Color(.035f,.07f,.11f,.97f));
                bool won=run.State==Phase.Delivered;
                GUI.Box(Area(.21f,.24f,.58f,.13f),won?"CORE RECOVERED   +"+run.Reward+" CR":"RECOVERY FAILED",box);
                GUI.Box(Area(.22f,.38f,.56f,.13f),won?(Mission==0?"Mission 02 unlocked.":"Both missions completed."):(run.Hint??"Try a different build."),box);
                if(GUI.Button(Area(.21f,.53f,.27f,.11f),"WORKSHOP",button)) Workshop();
                if(GUI.Button(Area(.52f,.53f,.27f,.11f),"RETRY",button)) { Workshop(); Launch(); }
                if(GUI.Button(Area(.21f,.65f,.58f,.10f),won&&Mission==0?"NEXT MISSION":"MISSION SELECT",button)) {
                    if(won&&Mission==0) ChooseMission(1); else ShowMenu();
                }
            }
            QaGui(button,box);
        }
    }
}
