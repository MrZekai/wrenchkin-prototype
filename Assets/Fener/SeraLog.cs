using System.Collections.Generic;
using System.Text;
using UnityEngine;
namespace Wrenchkin.Fener
{
    internal static class SeraLog
    {
        public static int rawBegan,rawEnded,rawCanceled,endedWithoutBegin,taps,drags,aims,moveAccepted,
            rejectClamped,rejectNav,upperAim,focusLost,orientationChanges;
        static string provider="?",version="?",identifier="?",orientation="?";
        static bool legacy,newInput,touchscreen;
        static int width,height;
        static readonly List<string> stages=new List<string>();
        const int Ring=2000;
        static readonly float[] times=new float[Ring];
        static int head,filled;
        public static void Begin(string providerName){
            provider=providerName;
            version=Application.version;
            identifier=Application.identifier;
            legacy=false;newInput=false;touchscreen=false;
#if ENABLE_LEGACY_INPUT_MANAGER
            legacy=true;
#endif
#if ENABLE_INPUT_SYSTEM
            newInput=true;
            touchscreen=UnityEngine.InputSystem.Touchscreen.current!=null;
#endif
            orientation=Screen.orientation.ToString();
            width=Screen.width;height=Screen.height;
            rawBegan=rawEnded=rawCanceled=endedWithoutBegin=taps=drags=aims=moveAccepted=0;
            rejectClamped=rejectNav=upperAim=focusLost=orientationChanges=0;
            stages.Clear();
            head=0;filled=0;
        }
        public static void Stage(string name){
            stages.Add(name+"@"+Time.realtimeSinceStartup.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture));
        }
        public static void Frame(float unscaledDt){
            times[head]=unscaledDt;
            head=(head+1)%Ring;
            if(filled<Ring)filled++;
        }
        public static float P95Ms(){
            if(filled==0)return 0;
            var copy=new float[filled];
            System.Array.Copy(times,copy,filled);
            System.Array.Sort(copy);
            int index=Mathf.Clamp(Mathf.CeilToInt(filled*.95f)-1,0,filled-1);
            return copy[index]*1000f;
        }
        public static string ToText(){
            var sb=new StringBuilder();
            sb.Append("provider: ").Append(provider).Append('\n');
            sb.Append("version: ").Append(version).Append('\n');
            sb.Append("identifier: ").Append(identifier).Append('\n');
            sb.Append("legacy: ").Append(legacy).Append('\n');
            sb.Append("inputsystem: ").Append(newInput).Append('\n');
            sb.Append("touchscreen: ").Append(touchscreen).Append('\n');
            sb.Append("orientation: ").Append(orientation).Append('\n');
            sb.Append("screen: ").Append(width).Append('x').Append(height).Append('\n');
            sb.Append("p95ms: ").Append(P95Ms().ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("rawBegan: ").Append(rawBegan).Append('\n');
            sb.Append("rawEnded: ").Append(rawEnded).Append('\n');
            sb.Append("rawCanceled: ").Append(rawCanceled).Append('\n');
            sb.Append("endedWithoutBegin: ").Append(endedWithoutBegin).Append('\n');
            sb.Append("taps: ").Append(taps).Append('\n');
            sb.Append("drags: ").Append(drags).Append('\n');
            sb.Append("aims: ").Append(aims).Append('\n');
            sb.Append("moveAccepted: ").Append(moveAccepted).Append('\n');
            sb.Append("rejectClamped: ").Append(rejectClamped).Append('\n');
            sb.Append("rejectNav: ").Append(rejectNav).Append('\n');
            sb.Append("upperAim: ").Append(upperAim).Append('\n');
            sb.Append("focusLost: ").Append(focusLost).Append('\n');
            sb.Append("orientationChanges: ").Append(orientationChanges).Append('\n');
            sb.Append("stages: ").Append(string.Join(" ",stages)).Append('\n');
            return sb.ToString();
        }
        public static void Copy(){
            string text=ToText();
            GUIUtility.systemCopyBuffer=text;
            try{System.IO.File.WriteAllText(Application.persistentDataPath+"/sera_report.txt",text);}
            catch(System.Exception e){Debug.Log("SERA_REPORT write failed: "+e.Message);}
            Debug.Log("SERA_REPORT\n"+text);
        }
    }
}
