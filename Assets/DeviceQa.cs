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
        public string schema="wrenchkin-qa-v1", appVersion, unity, device, os, gpu;
        public int ramMB, gpuMB, width, height, targetFps, attempts, deliveries, failures, markers, errors, droppedSamples, droppedEvents;
        public float seconds, averageFps, p95FrameMs, p99FrameMs, maxFrameMs, maxUnityAllocatedMB, maxManagedUsedMB, inputToPhysicsMeanMs, inputToPhysicsMaxMs;
        public int frames, over33ms, over50ms, over100ms, appliedInputs, supersededInputs, cancelledInputs;
        public List<QaEventRow> events=new List<QaEventRow>();
        public List<QaSampleRow> samples=new List<QaSampleRow>();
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
            if(qa.events.Count>=200) { qa.events.RemoveAt(0); qa.droppedEvents++; }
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
            if(qaSkipFrame) qaSkipFrame=false; else qaFrames.Add(Time.unscaledDeltaTime);
            double now=Time.realtimeSinceStartupAsDouble;
            if(now>=qaNextSave) { qaNextSave=now+15; QaSave(); }
        }
        void QaLaunch()
        {
            if(qa==null) return;
            QaCancelPending();
            qa.attempts++;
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
            if(qa.samples.Count>=600) { qa.samples.RemoveAt(0); qa.droppedSamples++; }
            qa.samples.Add(new QaSampleRow {
                t=QaSeconds,attempt=qa.attempts,attemptSeconds=elapsed,phase=run.State.ToString(),
                wheels=build.wheels,motor=build.motor,battery=build.battery,carrier=build.carrier,
                x=pos.x,y=pos.y,z=pos.z,speedMps=body.linearVelocity.magnitude,upright=bot.up.y,
                energy=run.Energy,throttle=gas,steer=steer,mass=body.mass,stallSeconds=stall,grounded=grounded,
                unityAllocatedMB=allocated,managedUsedMB=managed
            });
            if(changed) QaSave();
        }
        string QaJson()
        {
            qa.seconds=QaSeconds;
            qa.frames=qaFrames.frames; qa.averageFps=qaFrames.AverageFps;
            qa.p95FrameMs=qaFrames.Percentile(.95f); qa.p99FrameMs=qaFrames.Percentile(.99f);
            qa.maxFrameMs=qaFrames.maxMs; qa.over33ms=qaFrames.over33ms;
            qa.over50ms=qaFrames.over50ms; qa.over100ms=qaFrames.over100ms;
            qa.inputToPhysicsMeanMs=qa.appliedInputs>0?(float)(qaInputTotal/qa.appliedInputs):0;
            return JsonUtility.ToJson(qa);
        }
        void QaSave()
        {
            if(qa==null) return;
            try { File.WriteAllText(QaPath,QaJson()); }
            catch(IOException) { qaStatus="Local checkpoint write failed"; }
            catch(UnauthorizedAccessException) { qaStatus="Local checkpoint write failed"; }
        }
        void QaCopy(bool previous)
        {
            try {
                if(previous && !File.Exists(QaPrevious)) { qaStatus="No previous checkpoint"; return; }
                if(!previous) QaSave();
                GUIUtility.systemCopyBuffer=previous?File.ReadAllText(QaPrevious):QaJson();
                qaStatus="Copied JSON - paste into chat";
            } catch(IOException) { qaStatus="Report unavailable"; }
            catch(UnauthorizedAccessException) { qaStatus="Report unavailable"; }
        }
        void QaGui(GUIStyle btn,GUIStyle status)
        {
            if(qa==null || !showQA) return;
            if(GUI.Button(Area(.35f,.205f,.13f,.07f),"MARK",btn)) {
                qa.markers++; QaEvent("player_marker"); QaSave(); qaStatus="Issue marked";
            }
            if(GUI.Button(Area(.50f,.205f,.13f,.07f),"QA",btn)) { qaPanel=!qaPanel; if(run.Active) SetDrive(0,0); }
            if(!qaPanel) return;
            GUI.Box(Area(.27f,.25f,.46f,.15f),
                "QA | FPS "+qaFrames.AverageFps.ToString("0")+" | Attempts "+qa.attempts+
                "\nErrors "+qa.errors+" | Marks "+qa.markers,status);
            if(GUI.Button(Area(.29f,.42f,.42f,.09f),"COPY REPORT",btn)) QaCopy(false);
            if(GUI.Button(Area(.29f,.52f,.42f,.09f),"COPY PREVIOUS",btn)) QaCopy(true);
            GUI.Box(Area(.27f,.62f,.46f,.07f),qaStatus,status);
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
