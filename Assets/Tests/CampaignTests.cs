using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Wrenchkin.Tests {
    public class CampaignTests {
        GameObject root;
        string original;
        Relay r;
        [SetUp] public void Reset() {
            original=PlayerPrefs.HasKey(Relay.SaveKey)?PlayerPrefs.GetString(Relay.SaveKey):null;
            PlayerPrefs.DeleteKey(Relay.SaveKey);
        }
        [TearDown] public void Clean() {
            Time.timeScale=1;
            if(root) Object.Destroy(root);
            if(original==null) PlayerPrefs.DeleteKey(Relay.SaveKey);
            else PlayerPrefs.SetString(Relay.SaveKey,original);
            PlayerPrefs.Save();
        }
        IEnumerator Boot() {
            root=new GameObject("Campaign");
            r=root.AddComponent<Relay>();
            yield return null;
            r.scriptedInput=true;
        }
        [UnityTest] public IEnumerator RescueLabAllTenWithTimedInput(){
            yield return Boot();
            Assert.IsFalse(r.OpenLab(1));
            int[] kits={3,3,5,3,5,6,3,6,3,5};
            int total=0;
            for(int i=0;i<10;i++){
                Assert.IsTrue(r.OpenLab(i));
                if(i==0){r.SelectKit(6);Assert.IsFalse(r.StartLab());Take("Lab-Fit");}
                r.SelectKit(kits[i]);
                int before=r.build.credits;
                Assert.IsTrue(r.StartLab());
                yield return null;
                Time.timeScale=5;
                var bot=root.transform.Find("MOTE-01");
                Assert.IsNotNull(bot.Find("MOTE-01-Visual"));
                float last=0;
                for(int tick=0;tick<2000 && r.LabMoving;tick++){
                    int tool=r.LabTool;
                    float d=r.DistanceToTool;
                    r.LabTouch(tool==0?d<4.7f && d>4.35f:tool==1?d<5.6f:tool==2 && d<6 && Mathf.Abs(r.PulsePhase)<.23f);
                    if(i<3 && tick==150)Take("Lab-Run-"+i);
                    Assert.Less(Mathf.Abs(bot.position.z-last),.55f);
                    last=bot.position.z;
                    yield return new WaitForFixedUpdate();
                }
                for(int j=0;j<130 && !r.LabWon;j++)yield return new WaitForFixedUpdate();
                Time.timeScale=1;
                Debug.Log("Rescue stage "+(i+1)+" end "+last+" stars "+r.LabStars);
                Assert.IsTrue(r.LabWon,"Stage "+(i+1)+" z="+last);
                Assert.AreEqual(i+1,r.SavedCount);
                total+=60+20*r.LabStars;
                Assert.AreEqual(60+20*r.LabStars,r.build.credits-before);
                if(i==0)Take("Lab-Reunion");
            }
            r.ExitLab();
            Object.Destroy(root);yield return null;yield return Boot();
            Assert.AreEqual(10,r.SavedCount);
            Assert.AreEqual(total,r.build.credits);
        }
        [UnityTest] public IEnumerator LabTimeoutPauseRetry(){
            yield return Boot();r.OpenLab(0);r.StartLab();yield return null;
            r.LabPause(true);float d=r.DistanceToTool;
            yield return null;Assert.AreEqual(d,r.DistanceToTool);
            r.LabPause(false);Time.timeScale=5;
            for(int i=0;i<1100 && r.LabMoving;i++)yield return new WaitForFixedUpdate();
            Assert.IsFalse(r.LabWon);Assert.IsFalse(r.LabMoving);
            Assert.AreEqual(0,r.build.credits);Assert.AreEqual(0,r.SavedCount);
            Assert.IsTrue(r.StartLab());
            Assert.AreEqual(0,r.LabTool);Assert.Greater(r.DistanceToTool,9);
            r.ExitLab();Assert.IsTrue(r.AtHome);
        }
        [TestCase(1280,720,0)]
        [TestCase(2400,1080,80)]
        [TestCase(1920,1080,54)]
        [TestCase(1024,768,12)]
        public void TouchTargetsInsideSafeArea(int width,int height,int inset) {
            var a=new Rect(inset,18,width-2*inset,height-30);
            Rect prior=default;
            for(int i=0;i<4;i++) {
                var pad=Relay.PadRect(i,a,height);
                Assert.IsTrue(pad.xMin>=a.xMin && pad.xMax<=a.xMax);
                Assert.IsTrue(pad.yMin>=height-a.yMax && pad.yMax<=height-a.yMin);
                Assert.GreaterOrEqual(pad.width,96);
                Assert.GreaterOrEqual(pad.height,96);
                if(i>0)Assert.IsFalse(pad.Overlaps(prior));
                prior=pad;
            }
        }
        [Test] public void FieldLogCountsDistinctStallsAndLoadedStoppingDistance(){
            var leg=new QaLeg();
            leg.Step(.1f,2,0,.4f,0,true,0);
            leg.Step(.1f,1,0,1,4,true,0);
            leg.Step(.1f,0,1,1,4,true,1);
            leg.Step(.1f,0,2,1,4,true,1);
            Assert.AreEqual(1,leg.stalls);
            Assert.AreEqual(.3f,leg.peakBrakeDistance,.001f);
            Assert.AreEqual(.1f,leg.nearRollSeconds);
            Assert.AreEqual(.1f,leg.airSeconds);
            leg.Step(.1f,2,0,1,4,false,1);
            leg.Step(.1f,0,1,1,4,false,1);
            Assert.AreEqual(2,leg.stalls);
            Assert.AreEqual(.4f,leg.loadedSeconds,.001f);
            Assert.AreEqual(2f,leg.worstStall);
        }
        [Test] public void PurchasesAndLegacyMigration() {
            var p=Relay.Decode("{\"version\":1,\"credits\":100,\"completedMissions\":3,\"motor\":2}");
            p.OpenCatalog();
            Assert.IsTrue(p.MissionUnlocked(2));
            Assert.IsFalse(p.Purchase(1));
            Assert.IsTrue(p.Purchase(0));
            Assert.IsFalse(p.Purchase(0));
            Assert.IsFalse(p.Purchase(2));
            Assert.AreEqual(20,p.credits);
            Assert.IsTrue(Relay.Decode(JsonUtility.ToJson(p)).Owns(0,2));
        }
        [Test] public void ReactorCannotBeCollectedUntilBothSwitches() {
            var p=new Profile{wheels=1,motor=1,battery=1,carrier=1,completedMissions=3};
            var c=new Contract(p,2);
            Assert.IsTrue(c.Launch());
            c.Switch(1); c.Switch(1); c.Step(1,1,false,false,true,false);
            Assert.AreEqual(Phase.Outbound,c.State);
            c.Switch(0); c.Step(1,1,false,false,true,false);
            Assert.AreEqual(Phase.Loaded,c.State);
            Assert.AreEqual(86,c.LoadKg);
        }
        static readonly string Evidence=Path.GetFullPath("artifacts/Station");
        void Take(string name) {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null) {
                Debug.Log("No graphics device for "+name);return;
            }
            Directory.CreateDirectory(Evidence);
            if(!Application.isBatchMode){
                ScreenCapture.CaptureScreenshot(Path.Combine(Evidence,name+".png"));
                return;
            }
            // In batch mode there is no Game window. Render the live scene, without IMGUI.
            var camera=root.GetComponentInChildren<Camera>();
            var prior=camera.targetTexture;
            var old=RenderTexture.active;
            var target=RenderTexture.GetTemporary(1280,720,24);
            var thumb=RenderTexture.GetTemporary(320,180,0);
            var frame=new Texture2D(1280,720,TextureFormat.RGB24,false);
            var small=new Texture2D(320,180,TextureFormat.RGB24,false);
            try {
                camera.targetTexture=target;
                camera.Render();
                RenderTexture.active=target;
                frame.ReadPixels(new Rect(0,0,1280,720),0,0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(Evidence,"Camera-"+name+".png"),frame.EncodeToPNG());
                Graphics.Blit(target,thumb);
                RenderTexture.active=thumb;
                small.ReadPixels(new Rect(0,0,320,180),0,0);
                small.Apply();
                var bytes=System.Convert.ToBase64String(small.EncodeToJPG(60));
                for(int offset=0;offset<bytes.Length;offset+=1800)
                    Debug.Log("CameraPreview "+name+" "+offset+" "+bytes.Substring(offset,System.Math.Min(1800,bytes.Length-offset)));
            } finally {
                camera.targetTexture=prior;
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(target);RenderTexture.ReleaseTemporary(thumb);
                Object.Destroy(frame);Object.Destroy(small);
            }
        }
        [UnityTest] public IEnumerator GlasshouseScreenTap(){
            root=new GameObject("Sera screen test");
            var room=root.AddComponent<Wrenchkin.Fener.Conservatory>();
            yield return null;
            yield return null;
            var floor=new Vector2(1.12f,.38f);
            Vector2 pixel=room.Pixel(floor);
            var before=room.Position;
            room.Sample(0,pixel,true,false,false);
            room.Sample(0,pixel,false,false,true);
            for(int i=0;i<10;i++)yield return new WaitForFixedUpdate();
            Assert.Less(Vector2.Distance(before,room.Position),.015f,"Canceled gesture moved robot");
            room.Sample(4,pixel,true,false,false);
            room.Sample(5,Vector2.zero,true,false,false);
            room.Sample(5,Vector2.zero,false,true,false);
            room.Sample(4,pixel,false,true,false);
            for(int i=0;i<180 && Vector2.Distance(room.Position,floor)>.03f;i++)yield return new WaitForFixedUpdate();
            Assert.Less(Vector2.Distance(room.Position,floor),.05f,"Screen tap missed floor");
            var radioPoint=new Vector2(.46f,.742f);
            var radio=room.Pixel(radioPoint);
            float farBefore=Vector2.Distance(room.Position,radioPoint);
            room.Sample(8,radio,true,false,false);
            room.Sample(8,radio,false,true,false);
            for(int i=0;i<250;i++)yield return new WaitForFixedUpdate();
            Assert.IsFalse(room.Heard,"Remote radio tap solved the puzzle");
            Assert.Less(Vector2.Distance(room.Position,radioPoint),farBefore,"MOTE did not move toward radio");
            var grip=room.Pixel(room.Position+Vector2.up*.045f);
            room.Sample(9,grip,true,false,false);
            for(int k=1;k<=4;k++)room.Sample(9,Vector2.Lerp(grip,radio,k/5f),false,false,false);
            room.Sample(9,radio,false,true,false);
            for(int i=0;i<250 && !room.Heard;i++)yield return new WaitForFixedUpdate();
            Assert.IsTrue(room.Heard,"Aimed light did not reach radio");
        }
        [UnityTest] public IEnumerator GlasshouseShortTap(){
            root=new GameObject("Sera short tap test");
            var room=root.AddComponent<Wrenchkin.Fener.Conservatory>();
            yield return null;
            yield return null;
            var floor=new Vector2(1.12f,.38f);
            room.Sample(3,room.Pixel(floor),false,true,false);
            for(int i=0;i<180 && Vector2.Distance(room.Position,floor)>.03f;i++)yield return new WaitForFixedUpdate();
            Assert.Less(Vector2.Distance(room.Position,floor),.05f,"Short tap ignored");
        }
        [UnityTest] public IEnumerator GlasshouseSmoke() {
            root=new GameObject("Fener");
            var room=root.AddComponent<Wrenchkin.Fener.Conservatory>();
            yield return null;yield return null;
            Assert.IsTrue(room.Driving);
            var camera=root.GetComponentInChildren<Camera>();
            Assert.IsNotNull(camera);
            Assert.AreEqual(1,root.GetComponentsInChildren<Light>().Length);
            var begin=room.Position;
            Take("Sera-01");
            var radio=new Vector2(.46f,.742f);
            room.Press(begin);room.Drag(radio);room.Release(radio);
            for(int i=0;i<130;i++)yield return new WaitForFixedUpdate();
            Take("Sera-Ada");
            room.Press(room.Position);room.Release(room.Position);
            Assert.AreEqual(0,room.Blinks);
            var hand=new Vector2(.807f,.473f);
            room.Press(hand);room.Release(hand);
            for(int i=0;i<140 && Vector2.Distance(room.Position,hand)>.032f;i++)yield return new WaitForFixedUpdate();
            Assert.Less(Vector2.Distance(room.Position,hand),.05f);
            for(int i=0;i<3;i++){
                room.Press(room.Position);room.Release(room.Position);
                for(int j=0;j<20;j++)yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(room.Remembered);
            Take("Sera-Reply");
            var dest=new Vector2(1.17f,.435f);
            room.Press(dest);room.Release(dest);
            for(int i=0;i<200 && Vector2.Distance(room.Position,dest)>.04f;i++)yield return new WaitForFixedUpdate();
            Assert.Less(Vector2.Distance(room.Position,dest),.05f,"MOTE did not reach tap");
            Assert.IsFalse(room.Opened);
            var hatch=new Vector2(1.417f,.79f);
            room.Press(room.Position);room.Drag(hatch);room.Release(hatch);
            for(int i=0;i<30;i++)yield return new WaitForFixedUpdate();
            Take("Sera-02");
            for(int i=0;i<240 && !room.Opened;i++)yield return new WaitForFixedUpdate();
            Assert.IsTrue(room.Opened);
            for(int i=0;i<45;i++)yield return new WaitForFixedUpdate();
            Take("Sera-03");
        }
        [UnityTest] public IEnumerator CaptureStatesAndRetryAfterFailure() {
            yield return Boot();
            for(int i=0;i<8;i++)yield return null;
            Take("Menu");yield return null;yield return null;
            r.ChooseMission(0);
            for(int i=0;i<8;i++)yield return null;
            Take("Garage");yield return null;yield return null;
            for(int i=0;i<3;i++) {
                r.build.completedMissions=(1<<i)-1;
                r.ChooseMission(i);r.Launch();
                for(int frame=0;frame<6;frame++)yield return null;
                Take("Contract-"+(i+1));
                yield return null;yield return null;
            }
            // Failure screen injection, separate from the driving tests.
            var b=root.transform.Find("MOTE-01").GetComponent<Rigidbody>();
            b.position=Vector3.down*5;
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(Phase.Failed,r.run.State);
            yield return null;Take("Failure");yield return null;yield return null;
            r.Workshop();r.Launch();
            Assert.AreEqual(Phase.Outbound,r.run.State);
            Assert.AreEqual(0,r.run.Fuses);
            Assert.AreEqual(0,r.run.Signals);
            Assert.IsFalse(r.run.UsedTow);
            Assert.AreEqual(r.build.Capacity,r.run.Energy);
            yield return null;
            Debug.Log("Station PNG count before delivery tests: "+(Directory.Exists(Evidence)?Directory.GetFiles(Evidence,"*.png").Length:0));
        }

        [UnityTest] public IEnumerator FreshInstallToRestoredGrid() {
            yield return Boot();
            Assert.IsTrue(r.AtHome);
            r.OpenPage(1);
            Assert.AreEqual(1,r.Page);
            Assert.IsFalse(r.ChooseMission(1));
            for(int i=0;i<3;i++) {
                Assert.IsTrue(r.ChooseMission(i));
                Assert.IsFalse(r.AtHome);
                Assert.AreEqual(Phase.Workshop,r.run.State);
                if(i>0){
                    int id=i+1;
                    int before=r.build.credits;
                    r.RequestPart(id);
                    Assert.AreEqual(before,r.build.credits);
                    Assert.IsTrue(r.ConfirmPart());
                    Assert.IsFalse(r.ConfirmPart());
                    Assert.AreEqual(before-Profile.Price(id),r.build.credits);
                    Assert.AreEqual(2,r.build.Get((Socket)id));
                    yield return null;
                }
                int initial=r.build.credits;
                yield return Traverse(i,false);
                Assert.AreEqual(initial+r.run.Reward,r.build.credits);
                Assert.AreEqual(r.run.Stars,r.build.Best(i));
                Assert.IsTrue(r.build.MissionCompleted(i));
                for(int frame=0;frame<10;frame++)yield return null;
                var camera=root.GetComponentInChildren<Camera>();
                Vector3 docked=camera.WorldToViewportPoint(root.transform.Find("MOTE-01").position);
                Assert.That(docked.x,Is.InRange(.63f,.85f));
                Assert.That(docked.y,Is.InRange(.30f,.65f));
                Take("Delivery-"+(i+1));yield return null;yield return null;
            }
            int balance=r.build.credits;
            Object.Destroy(root);
            yield return null;
            yield return Boot();
            Assert.AreEqual(7,r.build.completedMissions);
            Assert.AreEqual(3,r.build.deliveries);
            Assert.AreEqual(balance,r.build.credits);
            Assert.IsTrue(r.build.Owns(2,2) && r.build.Owns(3,2));
        }
        [UnityTest] public IEnumerator RidgeClimbReturnsByRamp() {
            yield return Boot();
            r.build.completedMissions=1;r.build.credits=300;
            Assert.IsTrue(r.ChooseMission(1));
            for(int i=0;i<3;i++)Assert.IsTrue(r.Equip(i,2));
            yield return Traverse(1,true);
        }
        [Test] public void SummaryIsBoundedAndIncludesIncidents(){
            var report=new QaReport{device="Test",markers=1};
            for(int i=1;i<=200;i++)report.legs.Add(new QaLeg{attempt=i,mission=2,stalls=1});
            report.events.Add(new QaEventRow{type="player_marker",detail="z=23"});
            string result=Relay.ShortReport(report);
            StringAssert.Contains("#200 M2",result);
            StringAssert.Contains("z=23",result);
            Assert.Less(result.Length,4096);
        }
        [UnityTest] public IEnumerator ThumbDriveAllRoutes(){
            yield return Boot();
            for(int i=0;i<3;i++){
                Assert.IsTrue(r.ChooseMission(i));
                if(i==1)Assert.IsTrue(r.Equip(2,2));
                if(i==2)Assert.IsTrue(r.Equip(3,2));
                yield return Traverse(i,false,true);
            }
            Assert.IsTrue(r.ChooseMission(1));
            Assert.IsTrue(r.Equip(0,2));Assert.IsTrue(r.Equip(1,2));
            Assert.IsTrue(r.Equip(3,1));
            yield return Traverse(1,true,true);
        }
        [UnityTest] public IEnumerator ThumbSwitchBrakeAndRecovery() {
            yield return Boot();
            r.ChooseMission(0);r.Launch();yield return null;
            var a=new Rect(60,0,1800,1080);
            r.ReadPad(-1,Vector2.zero,false,false,a,1080);
            r.ReadPad(5,Relay.PadRect(0,a,1080).center,true,true,a,1080);
            Assert.AreEqual(0,r.SelectedPad);
            r.ReadPad(5,Relay.PadRect(2,a,1080).center,false,true,a,1080);
            Assert.AreEqual(2,r.SelectedPad);
            r.ReadPad(5,Relay.PadRect(3,a,1080).center,false,true,a,1080);
            Assert.AreEqual(-1,r.SelectedPad);
            r.ReadPad(5,Relay.PadRect(3,a,1080).center,false,false,a,1080);
            r.ReadPad(5,Relay.PadRect(3,a,1080).center,true,true,a,1080);
            Assert.AreEqual(3,r.SelectedPad);
            for(int i=0;i<35;i++)yield return new WaitForFixedUpdate();
            var rover=root.transform.Find("MOTE-01").GetComponent<Rigidbody>();
            Assert.Less(rover.linearVelocity.z,-.2f);
            r.PauseRun(true);Assert.AreEqual(-1,r.SelectedPad);
            r.PauseRun(false);
            r.ReadPad(5,Relay.PadRect(3,a,1080).center,false,true,a,1080);
            Assert.AreEqual(-1,r.SelectedPad);
        }
        IEnumerator Traverse(int mission,bool wide,bool pads=false) {
            r.Launch();
            yield return null;
            Time.timeScale=4;
            var b=root.transform.Find("MOTE-01").GetComponent<Rigidbody>();
            Assert.NotNull(b.transform.Find("MOTE-01-Visual"));
            var safe=new Rect(70,20,2160,1040);
            if(pads)r.ReadPad(-1,Vector2.zero,false,false,safe,1080);
            float maxZ=0, highest=0;
            bool crossed=false,returned=false,arrived=false;
            int departed=0;
            for(int i=0;i<3500 && r.run.Active;i++) {
                bool back=r.run.State==Phase.Loaded;
                float z=b.position.z;
                float aim=0, power=back?-1:1;
                if(back && !arrived) {
                    arrived=true;
                    Assert.AreEqual(r.build.Mass+r.run.LoadKg,b.mass);
                    Assert.IsTrue(r.run.CanLift);
                    if(mission==0) {
                        if(pads)Assert.AreEqual(-1,r.SelectedPad);
                        float entry=b.linearVelocity.z;
                        Assert.Greater(entry,1f);
                        r.SetDrive(0,0);
                        for(int tick=0;tick<45;tick++)yield return new WaitForFixedUpdate();
                        Debug.Log("Loaded brake from "+entry+" to "+b.linearVelocity.z+" in 0.9s");
                        Assert.Less(Mathf.Abs(b.linearVelocity.z),.35f);
                        Assert.AreEqual(Phase.Loaded,r.run.State);
                    }
                }
                if(mission==1) {
                    if(back?z<33 && z>10.5f:z<23.5f) aim=wide?-2.70f:2.53f;
                    if(z>15 && z<19) {
                        if(back)returned=true;else crossed=true;
                        highest=Mathf.Max(highest,b.position.y);
                        if(wide)Assert.Less(b.position.x,-.7f);else Assert.Greater(b.position.x,1.50f);
                    }
                    int bit=back?2:1;
                    if((departed&bit)==0 && (back?z<=38:z>=30)) {
                        float phase=Mathf.Repeat(r.CourseSeconds*.61f,Mathf.PI);
                        if(phase>.20f && phase<.71f)departed|=bit;
                        else power=0;
                    }
                }
                if(mission==2 && !back) {
                    if(z<8)aim=-2.85f;
                    else if(z<13)aim=0;
                    else if(z<21)aim=2.85f;
                }
                float turn=Mathf.Abs(aim-r.laneAim)<.035f?0:Mathf.Sign(aim-r.laneAim);
                if(pads){
                    if(i==0 || (back && r.SelectedPad<0) || power==0)
                        r.ReadPad(-1,Vector2.zero,false,false,safe,1080);
                    if(power!=0)r.ReadPad(2,Relay.PadRect(aim<0?0:aim>0?2:1,safe,1080).center,r.SelectedPad<0,true,safe,1080);
                }else r.SetDrive(power,turn);
                if(i==150 && !wide && !pads)Take("Driving-"+mission);
                if(i%150==0)Debug.Log("Route "+mission+" "+wide+" "+i+" "+r.run.State+" "+b.position+" aim "+r.laneAim+" cell "+r.run.Energy);
                maxZ=Mathf.Max(maxZ,z);
                yield return new WaitForFixedUpdate();
            }
            Time.timeScale=1;
            string detail="mission "+mission+" wide "+wide+" position "+b.position+" state "+r.run.State+" hint "+r.run.Hint;
            Assert.IsTrue(arrived,detail);
            Assert.AreEqual(Phase.Delivered,r.run.State,detail);
            Assert.IsFalse(r.run.UsedTow,detail);
            Assert.Less(maxZ,new float[]{23,64,47}[mission]);
            if(mission==1) {
                Assert.IsTrue(crossed && returned);
                if(wide)Assert.Greater(highest,.8f);
            }
        }
        [UnityTest] public IEnumerator WideChannelBlocksAndTowRecovers() {
            yield return Boot();r.build.completedMissions=1;r.build.credits=200;
            r.ChooseMission(1);r.Equip(0,2);r.Launch();
            yield return null;
            var b=root.transform.Find("MOTE-01").GetComponent<Rigidbody>();
            for(int i=0;i<240;i++) {
                r.SetDrive(1,r.laneAim<2.5f?1:0);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(b.position.z,Is.InRange(9f,12f));
            r.ReturnToRoad();
            Assert.IsTrue(r.run.UsedTow && r.run.Active);
            Assert.Less(b.position.z,1);
            r.PauseRun(true);
            float energy=r.run.Energy;
            yield return null;
            Assert.AreEqual(energy,r.run.Energy);
            r.PauseRun(false);
            r.SetDrive(1,0);
            for(int i=0;i<60;i++)yield return new WaitForFixedUpdate();
            Assert.Greater(b.position.z,.4f);
        }
    }
}
