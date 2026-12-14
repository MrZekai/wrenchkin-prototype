using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

namespace Wrenchkin
{
    [Serializable] internal sealed class QaFrameStats
    {
        public int frames, over33ms, over50ms, over100ms;
        public float totalMs, maxMs;
        [NonSerialized] readonly int[] histogram=new int[501];
        public void Add(float seconds)
        {
            if(seconds<=0 || float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
            float ms=seconds*1000f;
            frames++; totalMs+=ms; maxMs=Mathf.Max(maxMs,ms);
            if(ms>33.333f) over33ms++;
            if(ms>50f) over50ms++;
            if(ms>100f) over100ms++;
            histogram[Mathf.Clamp(Mathf.CeilToInt(ms),0,500)]++;
        }
        public float AverageFps => totalMs>0 ? frames*1000f/totalMs : 0;
        public float Percentile(float p)
        {
            if(frames==0) return 0;
            int rank=Mathf.Max(1,Mathf.CeilToInt(p*frames)), count=0;
            for(int i=0;i<histogram.Length;i++) {
                count+=histogram[i]; if(count>=rank) return i;
            }
            return 500;
        }
    }

    [Serializable] internal sealed class QaReport
    {
        public string schema="wrenchkin-qa-v2", appVersion, unity, device, os, gpu;
        public int ramMB, gpuMB, width, height, targetFps, attempts, deliveries, failures, markers, errors, droppedSamples, droppedEvents;
        public float seconds, averageFps, p95FrameMs, p99FrameMs, maxFrameMs, maxUnityAllocatedMB, maxManagedUsedMB, inputToPhysicsMeanMs, inputToPhysicsMaxMs;
        public int frames, over33ms, over50ms, over100ms, appliedInputs, supersededInputs, cancelledInputs;
        public string revision="lab-01";
        public List<QaLeg> legs=new List<QaLeg>();
        public List<QaEventRow> events=new List<QaEventRow>();
        public List<QaSampleRow> samples=new List<QaSampleRow>();
    }
    [Serializable] internal sealed class QaLeg
    {
        public int mission, attempt, tows, stalls, creditsBefore, creditsAfter, medals, reward, frames, hitches;
        public float seconds, distance, lowestEnergy, maxSpeed, worstStall, nearRollSeconds, airSeconds, loadedSeconds, peakBrakeDistance, p95Ms;
        public string result="Running";
        [NonSerialized] public QaFrameStats performance=new QaFrameStats();
        [NonSerialized] bool stuck, braking;
        [NonSerialized] float stopDistance;
        public void Step(float dt,float speed,float stall,float upright,int grounded,bool loaded,float power) {
            seconds+=dt;
            distance+=speed*dt;
            if(loaded)loadedSeconds+=dt;
            if(grounded==0)airSeconds+=dt;
            if(upright<.65f)nearRollSeconds+=dt;
            if(stall>=1 && !stuck) { stalls++; stuck=true; }
            if(stall<.05f)stuck=false;
            maxSpeed=Mathf.Max(maxSpeed,speed);
            worstStall=Mathf.Max(worstStall,stall);
            if(power!=0 || speed<.15f){braking=false;stopDistance=0;}
            else if(loaded && (braking || speed>1)){
                braking=true;stopDistance+=speed*dt;
                peakBrakeDistance=Mathf.Max(peakBrakeDistance,stopDistance);
            }
        }
    }
    [Serializable] internal sealed class QaEventRow
    {
        public float t; public int attempt; public string type, phase, detail;
    }
    [Serializable] internal sealed class QaSampleRow
    {
        public float t, attemptSeconds, x,y,z, speedMps, upright, energy, throttle, steer, mass, stallSeconds, unityAllocatedMB, managedUsedMB;
        public int attempt, wheels, motor, battery, carrier, grounded;
        public string phase;
    }

    public sealed partial class Relay
    {
        // Only instrument actual development builds on devices, not editor CI tests.
        QaReport qa;
        QaLeg leg;
        QaFrameStats qaFrames;
        double qaStart, qaNextSample, qaNextSave, qaPendingInput=-1;
        double qaInputTotal;
        bool qaPanel, qaPaused, qaSkipFrame;
        string qaStatus="";
        string QaPath => Path.Combine(Application.persistentDataPath,"wrenchkin-qa.json");
        string QaPrevious => Path.Combine(Application.persistentDataPath,"wrenchkin-qa-previous.json");
        float QaSeconds => (float)(Time.realtimeSinceStartupAsDouble-qaStart);
        void QaBegin()
        {
            if(!Debug.isDebugBuild || Application.isEditor) return;
            qa=new QaReport {
                appVersion=Application.version, unity=Application.unityVersion,
                device=SystemInfo.deviceModel, os=SystemInfo.operatingSystem, gpu=SystemInfo.graphicsDeviceName,
                ramMB=SystemInfo.systemMemorySize, gpuMB=SystemInfo.graphicsMemorySize,
                width=Screen.width,height=Screen.height,targetFps=Application.targetFrameRate
            };
            qaFrames=new QaFrameStats();
            qaStart=Time.realtimeSinceStartupAsDouble;
            qaNextSave=qaStart+15;
            qaSkipFrame=true;
            try { if(File.Exists(QaPath)) File.Copy(QaPath,QaPrevious,true); }
            catch(IOException) { qaStatus="Previous checkpoint unavailable"; }
            catch(UnauthorizedAccessException) { qaStatus="Previous checkpoint unavailable"; }
            Application.logMessageReceived+=QaLog;
            QaEvent("session_start");
            QaSave();
        }
        void QaEvent(string type,string detail="")
        {
            if(qa==null) return;
            if(qa.events.Count>=1800) { qa.events.RemoveAt(0); qa.droppedEvents++; }
            qa.events.Add(new QaEventRow { t=QaSeconds,attempt=qa.attempts,type=type,phase=run==null?"Startup":run.State.ToString(),
                detail=detail.Length>240?detail.Substring(0,240):detail });
        }
        void QaLog(string message,string stack,LogType type)
        {
            if(qa==null || (type!=LogType.Error && type!=LogType.Exception && type!=LogType.Assert)) return;
            qa.errors++;
            // Record the error class and first message only; no stack, path, account or device identifier.
            string first=message.Split(new[]{'\r','\n'},2)[0];
            QaEvent("unity_"+type,first);
        }
        void QaFrame()
        {
            if(qa==null || qaPaused) return;
            if(qaSkipFrame) qaSkipFrame=false;
            else if(!qaPanel){
                qaFrames.Add(Time.unscaledDeltaTime);
                if(leg!=null && (run.Active||LabMoving) && !paused)leg.performance.Add(Time.unscaledDeltaTime);
            }
            double now=Time.realtimeSinceStartupAsDouble;
            if(now>=qaNextSave && (run==null || (!run.Active && !LabMoving) || paused)) { qaNextSave=now+30; QaSave(); }
        }
        void QaLaunch()
        {
            if(qa==null) return;
            QaCancelPending();
            qa.attempts++;
            leg=new QaLeg{mission=Mission+1,attempt=qa.attempts,lowestEnergy=run.Energy,creditsBefore=build.credits};
            qa.legs.Add(leg);
            qaNextSample=0;
            QaEvent("launch","mission="+Mission+"; "+build.wheels+","+build.motor+","+build.battery+","+build.carrier+
                "; imported="+(bot.Find("MOTE-01-Visual")!=null));
            QaSave();
        }
        void QaInput(float power,float turn)
        {
            if(qa==null) return;
            if(qaPendingInput>=0) qa.supersededInputs++;
            qaPendingInput=Time.realtimeSinceStartupAsDouble;
            // Do not store raw touch coordinates or identifiers.
            QaEvent("input",power.ToString("0",System.Globalization.CultureInfo.InvariantCulture)+","+
                turn.ToString("0",System.Globalization.CultureInfo.InvariantCulture));
        }
        void QaInputApplied()
        {
            if(qa==null || qaPendingInput<0) return;
            float ms=(float)((Time.realtimeSinceStartupAsDouble-qaPendingInput)*1000);
            qaPendingInput=-1; qa.appliedInputs++; qaInputTotal+=ms;
            qa.inputToPhysicsMaxMs=Mathf.Max(qa.inputToPhysicsMaxMs,ms);
        }
        void QaCancelPending()
        {
            if(qa==null || qaPendingInput<0) return;
            qa.cancelledInputs++; qaPendingInput=-1;
        }
        void QaPhysics(Phase before)
        {
            if(qa==null || !body) return;
            int contacts=0;
            foreach(var w in wheels) if(w && w.isGrounded)contacts++;
            leg.Step(Time.fixedDeltaTime,body.linearVelocity.magnitude,stall,bot.up.y,contacts,before==Phase.Loaded,gas);
            leg.lowestEnergy=Mathf.Min(leg.lowestEnergy,run.Energy);
            leg.creditsAfter=build.credits;
            if(!run.Active && lab==null){
                leg.result=run.State.ToString();leg.medals=run.Stars;leg.reward=run.Reward;
            }
            bool changed=before!=run.State;
            if(changed) {
                if(run.State==Phase.Delivered) qa.deliveries++;
                if(run.State==Phase.Failed) qa.failures++;
                QaEvent("phase",before+"->"+run.State+"; "+(run.Hint??"")+"; reward="+run.Reward);
                if(!run.Active) QaCancelPending();
            }
            double now=Time.realtimeSinceStartupAsDouble;
            if(now<qaNextSample && !changed) return;
            qaNextSample=now+.2;
            int grounded=0;
            foreach(var wheel in wheels) if(wheel && wheel.isGrounded) grounded++;
            var pos=body.position;
            float allocated=Profiler.GetTotalAllocatedMemoryLong()/1048576f;
            float managed=Profiler.GetMonoUsedSizeLong()/1048576f;
            qa.maxUnityAllocatedMB=Mathf.Max(qa.maxUnityAllocatedMB,allocated);
            qa.maxManagedUsedMB=Mathf.Max(qa.maxManagedUsedMB,managed);
            if(qa.samples.Count>=6000) { qa.samples.RemoveAt(0); qa.droppedSamples++; }
            qa.samples.Add(new QaSampleRow {
                t=QaSeconds,attempt=qa.attempts,attemptSeconds=elapsed,phase=lab==null?run.State.ToString():"RescueLab",
                wheels=build.wheels,motor=build.motor,battery=build.battery,carrier=build.carrier,
                x=pos.x,y=pos.y,z=pos.z,speedMps=body.linearVelocity.magnitude,upright=bot.up.y,
                energy=lab==null?run.Energy:0,throttle=gas,steer=steer,mass=body.mass,stallSeconds=stall,grounded=grounded,
                unityAllocatedMB=allocated,managedUsedMB=managed
            });
            if(changed) QaSave();
        }
        string QaJson()
        {
            foreach(var item in qa.legs) {
                item.frames=item.performance.frames;item.hitches=item.performance.over50ms;
                item.p95Ms=item.performance.Percentile(.95f);
            }
            qa.seconds=QaSeconds;
            qa.frames=qaFrames.frames; qa.averageFps=qaFrames.AverageFps;
            qa.p95FrameMs=qaFrames.Percentile(.95f); qa.p99FrameMs=qaFrames.Percentile(.99f);
            qa.maxFrameMs=qaFrames.maxMs; qa.over33ms=qaFrames.over33ms;
            qa.over50ms=qaFrames.over50ms; qa.over100ms=qaFrames.over100ms;
            qa.inputToPhysicsMeanMs=qa.appliedInputs>0?(float)(qaInputTotal/qa.appliedInputs):0;
            return JsonUtility.ToJson(qa);
        }
        bool QaSave()
        {
            if(qa==null) return false;
            try { File.WriteAllText(QaPath,QaJson());return true; }
            catch(IOException) { qaStatus="Local checkpoint write failed"; }
            catch(UnauthorizedAccessException) { qaStatus="Local checkpoint write failed"; }
            return false;
        }
        internal static string ShortReport(QaReport data)
        {
            var s=new System.Text.StringBuilder();
            s.AppendLine("WRENCHKIN "+data.revision+" | "+data.device+" | "+data.width+"x"+data.height);
            s.AppendLine("FPS "+data.averageFps.ToString("0.0")+" p95 "+data.p95FrameMs+"ms errors "+data.errors+" marks "+data.markers);
            for(int i=Math.Max(0,data.legs.Count-12);i<data.legs.Count;i++){
                var a=data.legs[i];
                s.AppendLine("#"+a.attempt+" M"+a.mission+" "+a.result+" "+a.seconds.ToString("0.0")+"s stalls "+a.stalls+" worst "+a.worstStall.ToString("0.0")+"s tow "+a.tows+" cell "+a.lowestEnergy.ToString("0.0")+" p95 "+a.p95Ms+"ms");
            }
            int count=0;
            for(int i=data.events.Count-1;i>=0 && count<18;i--){
                var e=data.events[i];
                if(e.type!="tow" && e.type!="player_marker" && e.type!="phase" && e.type!="launch")continue;
                s.AppendLine("#"+e.attempt+" "+e.t.ToString("0.0")+" "+e.type+" "+e.detail);count++;
            }
            return s.ToString();
        }
        void CopySummary(){
            QaJson();
            GUIUtility.systemCopyBuffer=ShortReport(qa);
            qaStatus="Kopyalandı. Sohbete yapıştır. / Copied";
        }
        void QaCopy(bool previous)
        {
            try {
                if(previous && !File.Exists(QaPrevious)) { qaStatus="No previous checkpoint"; return; }
                if(!previous) QaSave();
                var json=previous?File.ReadAllText(QaPrevious):QaJson();
                if(json.Length>300000){if(previous)GUIUtility.systemCopyBuffer=ShortReport(JsonUtility.FromJson<QaReport>(json));else CopySummary();qaStatus="Özet kopyalandı / Summary copied";return;}
                GUIUtility.systemCopyBuffer=json;
                qaStatus="Copied JSON - paste into chat";
            } catch(IOException) { qaStatus="Report unavailable"; }
            catch(UnauthorizedAccessException) { qaStatus="Report unavailable"; }
        }
        void ExportReport(bool previous)
        {
            if(qa==null)return;
            if(!previous && !QaSave()){qaStatus="Checkpoint failed";return;}
            if(previous && !File.Exists(QaPrevious)){qaStatus="No prior report";return;}
#if UNITY_ANDROID && !UNITY_EDITOR
            try {
                using(var version=new AndroidJavaClass("android.os.Build$VERSION"))
                    if(version.GetStatic<int>("SDK_INT")<29){QaCopy(previous);return;}
                string filename="Wrenchkin-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".json";
                using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var resolver=activity.Call<AndroidJavaObject>("getContentResolver"))
                using(var downloads=new AndroidJavaClass("android.provider.MediaStore$Downloads"))
                using(var external=downloads.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                using(var values=new AndroidJavaObject("android.content.ContentValues")){
                    values.Call("put","_display_name",filename);
                    values.Call("put","mime_type","application/json");
                    using(var uri=resolver.Call<AndroidJavaObject>("insert",external,values)){
                        if(uri==null)throw new IOException();
                        try {
                            using(var output=resolver.Call<AndroidJavaObject>("openOutputStream",uri)){
                                var bytes=File.ReadAllBytes(previous?QaPrevious:QaPath);
                                var signed=new sbyte[bytes.Length];
                                Buffer.BlockCopy(bytes,0,signed,0,bytes.Length);
                                try {output.Call("write",signed);}
                                finally {output.Call("close");}
                            }
                        } catch {
                            resolver.Call<int>("delete",uri,null,null);throw;
                        }
                    }
                }
                qaStatus="Downloads / "+filename;
            }catch(Exception){CopySummary();qaStatus="Dosya kaydedilemedi. Özet kopyalandı."; }
#else
            QaCopy(previous);
#endif
        }
        void QaGui(GUIStyle btn,GUIStyle status)
        {
            if(qa==null || !showQA) return;
            if(!qaPanel){
                if(run.Active && Tap(.82f,.46f,.16f,.08f,"MARK")) {
                    qa.markers++; QaEvent("player_marker","x="+bot.position.x+" z="+bot.position.z);
                    if(run.Active)Announce("MARKED  /  "+qa.markers);
                }
                if(!run.Active && run.State!=Phase.Workshop && Tap(.69f,.12f,.29f,.12f,"REPORT / RAPOR"))qaPanel=true;
                return;
            }
            Panel(Area(.17f,.08f,.66f,.84f),Navy);
            Text(.21f,.11f,.58f,.113f,"FIELD LOG   /   "+qa.attempts+" runs   /   "+qa.markers+" marks\n"+qaFrames.AverageFps.ToString("0")+" FPS   /   p95 "+qaFrames.Percentile(.95f)+" ms   /   "+qa.errors+" errors");
            Text(.21f,.235f,.58f,.11f,leg==null?"Local only. No automatic uploads.":"Stalls "+leg.stalls+"   /   Tows "+leg.tows+"   /   Worst stall "+leg.worstStall.ToString("0.0")+" s");
            if(Tap(.21f,.36f,.58f,.12f,"ÖZETİ KOPYALA  /  COPY SUMMARY",true))CopySummary();
            
            if(Tap(.21f,.5f,.28f,.105f,"SAVE JSON"))ExportReport(false);
            if(Tap(.51f,.5f,.28f,.105f,"PREVIOUS JSON"))ExportReport(true);
            Text(.21f,.62f,.58f,.1f,qaStatus==""?"Cihaz ve oyun verileri / Saved locally only.":qaStatus);
            if(Tap(.21f,.74f,.58f,.125f,"CLOSE")){qaPanel=false;}
        }
        void OnApplicationPause(bool paused)
        {
            if(qa==null) return;
            qaPaused=paused; qaSkipFrame=true;
            QaCancelPending(); QaEvent(paused?"pause":"resume"); QaSave();
        }
        void OnApplicationQuit() { if(qa!=null) { QaEvent("quit"); QaSave(); } }
        void QaDispose() { if(qa!=null) Application.logMessageReceived-=QaLog; }
    }
}
