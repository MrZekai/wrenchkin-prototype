using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Wrenchkin.Tests
{
    public class RelayTests
    {
        string prior;
        GameObject root;
        [SetUp] public void Setup()
        {
            prior=PlayerPrefs.HasKey(Relay.SaveKey)?PlayerPrefs.GetString(Relay.SaveKey):null;
            PlayerPrefs.DeleteKey(Relay.SaveKey);
        }
        [TearDown] public void Cleanup()
        {
            if(root) Object.Destroy(root);
            if(prior!=null) PlayerPrefs.SetString(Relay.SaveKey,prior);
            else PlayerPrefs.DeleteKey(Relay.SaveKey);
            PlayerPrefs.Save();
        }
        [Test] public void QaFrameStatsReportsStallsAndPercentiles()
        {
            var stats=new QaFrameStats();
            for(int i=0;i<95;i++) stats.Add(.016f);
            for(int i=0;i<4;i++) stats.Add(.055f);
            stats.Add(.120f);
            Assert.AreEqual(100,stats.frames);
            Assert.AreEqual(5,stats.over33ms);
            Assert.AreEqual(5,stats.over50ms);
            Assert.AreEqual(1,stats.over100ms);
            Assert.That(stats.Percentile(.95f),Is.InRange(16f,17f));
            Assert.That(stats.Percentile(.99f),Is.InRange(55f,56f));
            Assert.That(stats.maxMs,Is.EqualTo(120f).Within(.01f));
            Assert.Greater(stats.AverageFps,0);
        }
        [Test] public void GeometryHasVolume()
        {
            foreach(var mesh in new[]{Geometry.Chamfer(),Geometry.Lathe(true),Geometry.Lathe(false)}) {
                Assert.Greater(mesh.bounds.size.x*mesh.bounds.size.y*mesh.bounds.size.z,.8f);
                Assert.Greater(mesh.triangles.Length,100);
                Object.Destroy(mesh);
            }
        }
        [UnityTest] public IEnumerator DriveAndBrakeOnDeck()
        {
            root=new GameObject("Drive rig");
            var r=root.AddComponent<Relay>();
            yield return null;
            for(int i=0;i<4;i++) r.SelectPart(i,1);
            r.Launch();
            r.scriptedInput=true;
            yield return null;
            var bot=root.transform.Find("MOTE-01");
            var b=bot.GetComponent<Rigidbody>();
            for(int i=0;i<30;i++) yield return new WaitForFixedUpdate();
            Assert.NotNull(bot.Find("MOTE-01-Visual"),"Imported model required; procedural fallback is not a pass.");
            var compactWheels=bot.GetComponentsInChildren<WheelCollider>();
            Assert.AreEqual(4,compactWheels.Length);
            foreach(var wheel in compactWheels) Assert.IsTrue(wheel.isGrounded,"Compact wheel not grounded: "+wheel.name);
            r.SetDrive(1,0);
            for(int i=0;i<50;i++) yield return new WaitForFixedUpdate();
            Assert.Greater(b.position.z,.4f);
            float speed=b.linearVelocity.z;
            r.SetDrive(0,0);
            for(int i=0;i<40;i++) yield return new WaitForFixedUpdate();
            Assert.Less(Mathf.Abs(b.linearVelocity.z),speed);
        }
        [UnityTest] public IEnumerator LoadCarryDeliverRetry()
        {
            root=new GameObject("Test rig");
            var r=root.AddComponent<Relay>();
            yield return null;
            for(int i=0;i<4;i++) r.SelectPart(i,2);
            r.SelectPart(0,0);
            r.Launch();
            Assert.AreEqual(Phase.Workshop,r.run.State);
            r.SelectPart(0,2);
            r.Launch();
            yield return null;
            var bot=root.transform.Find("MOTE-01");
            var body=bot.GetComponent<Rigidbody>();
            Assert.NotNull(bot.Find("MOTE-01-Visual"),"Imported model required; procedural fallback is not a pass.");
            Assert.AreEqual(2,r.build.wheels);
            var ridgeWheels=bot.GetComponentsInChildren<WheelCollider>();
            Assert.AreEqual(4,ridgeWheels.Length);
            for(int i=0;i<40;i++) yield return new WaitForFixedUpdate();
            foreach(var wheel in ridgeWheels) Assert.IsTrue(wheel.isGrounded,"Ridge wheel not grounded: "+wheel.name);
            float initial=body.mass;
            // Teleport only for these integration assertions. No route skill is inferred.
            body.position=new Vector3(0,.6f,14);
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(Phase.Loaded,r.run.State);
            Assert.AreEqual(initial+54,body.mass);
            var cargo=bot.Find("Flux core");
            Assert.NotNull(cargo);
            Assert.That(cargo.localPosition.z,Is.EqualTo(-.45f).Within(.025f));
            Assert.That(cargo.localPosition.y,Is.EqualTo(.53f).Within(.025f));
            body.position=new Vector3(0,.6f,0);
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(Phase.Delivered,r.run.State);
            var p=Relay.Decode(PlayerPrefs.GetString(Relay.SaveKey));
            Assert.AreEqual(1,p.deliveries);
            Assert.AreEqual(130,p.credits);
            Assert.IsTrue(p.MissionCompleted(0));
            Assert.IsTrue(p.MissionUnlocked(1));
            r.Workshop(); r.Launch();
            yield return null;
            root.transform.Find("MOTE-01").GetComponent<Rigidbody>().position=Vector3.down*4;
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(Phase.Failed,r.run.State);
        }

        [UnityTest] public IEnumerator FirstRecoveryCanBeDrivenWithoutTeleporting()
        {
            root=new GameObject("Full recovery test");
            var r=root.AddComponent<Relay>();
            yield return null;
            Assert.IsFalse(r.ChooseMission(1),"Second mission must be locked before first recovery.");
            Assert.IsTrue(r.ChooseMission(0));
            r.scriptedInput=true;
            r.Launch();
            yield return null;
            var bot=root.transform.Find("MOTE-01");
            Assert.NotNull(bot.Find("MOTE-01-Visual"));
            r.SetDrive(1,0);
            for(int i=0;i<1000 && r.run.State==Phase.Outbound;i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(Phase.Loaded,r.run.State,"Actual outbound driving failed: "+r.run.Hint+" at "+bot.position);
            r.SetDrive(-1,0);
            var body=bot.GetComponent<Rigidbody>();
            float farthest=bot.position.z;
            for(int i=0;i<1000 && r.run.State==Phase.Loaded;i++) {
                yield return new WaitForFixedUpdate();
                farthest=Mathf.Max(farthest,body.position.z);
                if(i%50==0) {
                    int grounded=0;
                    foreach(var w in bot.GetComponentsInChildren<WheelCollider>()) if(w.isGrounded) grounded++;
                    Debug.Log("Recovery return step "+i+" position="+body.position+" velocity="+body.linearVelocity+" grounded="+grounded+" energy="+r.run.Energy);
                }
            }
            Assert.Less(farthest,23f,"Loaded direction change must stay within the recovery bay.");
            Assert.AreEqual(Phase.Delivered,r.run.State,"Actual loaded return failed: "+r.run.Hint+" at "+bot.position);
            Assert.IsTrue(r.build.MissionCompleted(0));
            Assert.IsTrue(r.ChooseMission(1));
            Assert.AreEqual(1,r.Mission);
            Assert.AreEqual(Phase.Workshop,r.run.State);
        }

        [UnityTest] public IEnumerator ModularMoteSupportsAllSixteenBuilds()
        {
            var prefab=Resources.Load<GameObject>(MoteModelRig.ResourcePath);
            Assert.NotNull(prefab,"MOTE-01 modular FBX must be imported under Assets/Resources/MOTE-01.");
            root=Object.Instantiate(prefab);
            var model=MoteModelRig.ResolveRoot(root.transform);
            Assert.NotNull(model,"Modular assembly root missing.\n"+MoteModelRig.DescribeHierarchy(root.transform));

            for(int w=1;w<=2;w++)
            for(int m=1;m<=2;m++)
            for(int b=1;b<=2;b++)
            for(int c=1;c<=2;c++) {
                var profile=new Profile {wheels=w,motor=m,battery=b,carrier=c};
                Assert.IsTrue(MoteModelRig.Configure(model,profile,out var configureError),configureError);
                Assert.IsTrue(MoteModelRig.Validate(model,root.transform,profile,out var validationError),validationError);
                yield return null;
            }
        }

        [UnityTest] public IEnumerator CompactHitchCorrectionDoesNotLiftWheelPivots()
        {
            var prefab=Resources.Load<GameObject>(MoteModelRig.ResourcePath);
            Assert.NotNull(prefab);
            root=Object.Instantiate(prefab);
            var model=MoteModelRig.ResolveRoot(root.transform);
            Assert.NotNull(model,"Modular assembly root missing.\n"+MoteModelRig.DescribeHierarchy(root.transform));
            var profile=new Profile {wheels=1,motor=1,battery=1,carrier=1};
            Assert.IsTrue(MoteModelRig.Configure(model,profile,out var error),error);

            var wheel=MoteModelRig.Find(model,"COMPACT_FL");
            var hitch=MoteModelRig.Find(model,"RECOVERY_HITCH");
            Assert.NotNull(wheel);
            Assert.NotNull(hitch);
            Vector3 wheelBefore=wheel.position;
            Vector3 hitchBefore=hitch.position;
            var hitchRenderer=hitch.GetComponentInChildren<Renderer>(true);
            Assert.NotNull(hitchRenderer);

            Assert.IsTrue(MoteModelRig.ApplyCompactGroundClearance(model,root.transform));
            yield return null;
            Assert.That(Vector3.Distance(wheelBefore,wheel.position),Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(hitch.position-hitchBefore,root.transform.TransformVector(Vector3.up*.039f)),Is.LessThan(.0001f));
            float hitchMinY=root.transform.InverseTransformPoint(
                new Vector3(0,hitchRenderer.bounds.min.y,0)).y;
            Assert.That(hitchMinY,Is.GreaterThanOrEqualTo(-.412f));
            Assert.That(hitchMinY,Is.LessThanOrEqualTo(-.408f));
            yield return null;
        }
    }
}
