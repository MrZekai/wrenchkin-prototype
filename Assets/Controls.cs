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
            if(scriptedInput || run==null || !run.Active) return;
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
        GUIStyle button,box;
        void OnGUI()
        {
            if(run==null) return;
            int size=Mathf.RoundToInt(Mathf.Min(Screen.safeArea.width/55,Screen.safeArea.height/26));
            if(button==null || button.fontSize!=size) {
                button=new GUIStyle(GUI.skin.button){fontSize=size,fontStyle=FontStyle.Bold};
                box=new GUIStyle(GUI.skin.box){fontSize=size,alignment=TextAnchor.MiddleCenter};
            }
            Color old=GUI.backgroundColor;
            if(run.State==Phase.Workshop) {
                GUI.Box(Area(.03f,.03f,.94f,.1f),"MOTE-01    /    RETRIEVE THE ENERGY CORE        "+build.credits+" CR",box);
                for(int i=0;i<4;i++) {
                    int id=build.Get((Socket)i);
                    GUI.backgroundColor=i==slot ? Color.cyan : Color.white;
                    if(GUI.Button(Area(.03f,.19f+.14f*i,.2f,.12f),Names[i]+(id>0?"  "+id:"  -"),button)) slot=i;
                }
                int selected=build.Get((Socket)slot);
                for(int j=0;j<2;j++) {
                    GUI.backgroundColor=selected==j+1 ? Color.cyan : Color.white;
                    if(GUI.Button(Area(.71f,.27f+.16f*j,.27f,.14f),Parts[slot,j],button)) SelectPart(slot,j+1);
                }
                GUI.backgroundColor=old;
                GUI.enabled=selected!=0;
                if(GUI.Button(Area(.71f,.59f,.27f,.11f),"REMOVE",button)) SelectPart(slot,0);
                GUI.enabled=true;
                GUI.Box(Area(.03f,.81f,.62f,.14f),build.Ready ?
                    build.Mass+" kg   /   Left: ridge    Right: 2.06 m" : "Choose a part for each socket",box);
                GUI.enabled=build.Ready;
                if(GUI.Button(Area(.68f,.81f,.29f,.14f),"TEST RUN",button)) Launch();
                GUI.enabled=true;
            } else if(run.Active) {
                GUI.Box(Area(.02f,.03f,.7f,.1f),(run.State==Phase.Loaded ?
                    "BACK to cyan dock    +54 kg" : "DRIVE to amber pad")+"    /    CELL "+Mathf.CeilToInt(run.Energy),box);
                if(GUI.Button(Area(.74f,.03f,.24f,.1f),"WORKSHOP",button)) Workshop();
                for(int i=0;i<4;i++) GUI.Box(Control(i),Labels[i],box);
                if(stall>1) GUI.Box(Area(.28f,.61f,.44f,.09f),"Blocked! Reverse and realign",box);
            } else {
                GUI.Box(Area(.05f,.35f,.9f,.18f),run.Hint ?? "CORE DELIVERED    +"+run.Reward+" CR",box);
                if(GUI.Button(Area(.2f,.57f,.29f,.16f),"MODIFY",button)) Workshop();
                if(GUI.Button(Area(.51f,.57f,.29f,.16f),"RETRY",button)) { Workshop(); Launch(); }
            }
            QaGui(button,box);
        }
    }
}
