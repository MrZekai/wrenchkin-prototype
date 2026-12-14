using System.Collections;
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
        [UnityTest] public IEnumerator FreshInstallToRestoredGrid() {
            yield return Boot();
            for(int i=0;i<3;i++) {
                Assert.IsTrue(r.ChooseMission(i));
                if(i==1) Assert.IsTrue(r.Equip(2,2));
                if(i==2) Assert.IsTrue(r.Equip(3,2));
                yield return Traverse(i,false);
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
        IEnumerator Traverse(int mission,bool wide) {
            r.Launch();
            yield return null;
            Time.timeScale=4;
            var b=root.transform.Find("MOTE-01").GetComponent<Rigidbody>();
            Assert.NotNull(b.transform.Find("MOTE-01-Visual"));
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
                r.SetDrive(power,turn);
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
