using System.Collections;
using Hurda;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Wrenchkin.Tests {
    public class HurdaTests {
        GameObject root;
        HurdaBootstrap h;
        string originalBest;

        [SetUp] public void Reset() {
            originalBest=PlayerPrefs.HasKey(HurdaTuning.BestKey)?PlayerPrefs.GetFloat(HurdaTuning.BestKey).ToString("R",System.Globalization.CultureInfo.InvariantCulture):null;
            PlayerPrefs.DeleteKey(HurdaTuning.BestKey);
        }
        [TearDown] public void Clean() {
            Time.timeScale=1;
            if(root) Object.Destroy(root);
            if(originalBest==null) PlayerPrefs.DeleteKey(HurdaTuning.BestKey);
            else PlayerPrefs.SetFloat(HurdaTuning.BestKey,float.Parse(originalBest,System.Globalization.CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }
        IEnumerator Boot() {
            root=new GameObject("Hurda");
            h=root.AddComponent<HurdaBootstrap>();
            yield return null;
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(h.Booted);
        }
        IEnumerator Run(float seconds) {
            float end=Time.time+seconds;
            while(Time.time<end) yield return null;
        }
        static float UpY(HurdaBootstrap b)=>Mathf.Cos(b.Chassis.rotation*Mathf.Deg2Rad);

        [UnityTest] public IEnumerator BootsWithRigAndNoErrors() {
            yield return Boot();
            Assert.IsNotNull(h.Rig,"MOTE-01 rig should load from Resources");
            Assert.IsNotNull(h.Chassis);
            Assert.IsNotNull(h.Cam);
            Assert.AreEqual(HurdaState.Ready,h.State);
        }
        [UnityTest] public IEnumerator NoPrimitiveCubeOrSphereMeshes() {
            yield return Boot();
            var visual=h.Chassis.transform.Find("MOTE-01 Visual");
            foreach(var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None)) {
                if(!f.sharedMesh || (visual && f.transform.IsChildOf(visual))) continue;
                Assert.AreNotEqual("Cube",f.sharedMesh.name,f.name);
                Assert.AreNotEqual("Sphere",f.sharedMesh.name,f.name);
            }
        }
        [UnityTest] public IEnumerator GasForThreeSecondsTravelsFarEnough() {
            yield return Boot();
            h.Restart();
            h.scriptedGas=1;
            yield return Run(3);
            Assert.Greater(h.Distance,5f);
        }
        [UnityTest] public IEnumerator NoInputStaysUprightAndInPlace() {
            yield return Boot();
            h.Restart();
            yield return Run(3);
            Assert.AreEqual(HurdaState.Running,h.State);
            Assert.Less(Mathf.Abs(h.Chassis.position.x),1f);
            Assert.Greater(UpY(h),.8f);
        }
        [UnityTest] public IEnumerator ForcedUpsideDownCrashesWithinTwoSeconds() {
            yield return Boot();
            h.Restart();
            yield return Run(.5f);
            h.Chassis.rotation=180f;
            h.Chassis.angularVelocity=0;
            float t0=Time.realtimeSinceStartup;
            while(h.State==HurdaState.Running && Time.realtimeSinceStartup-t0<2f) yield return null;
            Assert.AreNotEqual(HurdaState.Running,h.State);
            Assert.IsNotNull(h.EndReason);
        }
        [UnityTest] public IEnumerator RestartIsInstantAndUpright() {
            yield return Boot();
            h.Restart();
            h.scriptedGas=1;
            yield return Run(1.5f);
            h.scriptedGas=null;
            h.EndRun("test");
            Assert.AreNotEqual(HurdaState.Running,h.State);
            h.Restart();
            Assert.AreEqual(HurdaState.Running,h.State);
            Assert.AreEqual(0f,h.Distance);
            Assert.AreEqual(h.Spec.batterySeconds,h.Battery,.001f);
            Assert.Greater(UpY(h),.9f);
            yield return Run(.2f);
            Assert.Greater(UpY(h),.9f);
            Assert.Less(h.Distance,.5f);
        }
        [UnityTest] public IEnumerator PartBChangesTuningAndConfiguredProfile() {
            yield return Boot();
            var a=h.Spec;
            float massA=h.Chassis.mass;
            Assert.IsTrue(MoteModelRig.Find(h.Rig,"COMPACT_FL").gameObject.activeInHierarchy);

            h.CyclePart(0);
            Assert.AreEqual(2,h.Profile.wheels);
            Assert.AreNotEqual(a.wheelRadius,h.Spec.wheelRadius);
            Assert.AreEqual(.50f,h.Spec.wheelRadius,.0001f);
            Assert.AreEqual(2.0f,h.Spec.wheelFriction,.0001f);
            Assert.AreEqual(.50f,h.RearCollider.radius,.0001f);
            Assert.IsTrue(MoteModelRig.Find(h.Rig,"RIDGE_FL").gameObject.activeInHierarchy);
            Assert.IsFalse(MoteModelRig.Find(h.Rig,"COMPACT_FL").gameObject.activeInHierarchy);

            h.CyclePart(1);
            Assert.AreEqual(2,h.Profile.motor);
            Assert.AreEqual(115f,h.Spec.motorTorque,.0001f);
            Assert.AreNotEqual(a.motorTorque,h.Spec.motorTorque);
            Assert.IsTrue(MoteModelRig.Find(h.Rig,"MOTOR_CLIMB").gameObject.activeInHierarchy);

            h.CyclePart(2);
            Assert.AreEqual(2,h.Profile.battery);
            Assert.AreEqual(75f,h.Spec.batterySeconds,.0001f);
            Assert.AreEqual(massA+.5f,h.Chassis.mass,.0001f);
            Assert.AreEqual(75f,h.Battery,.0001f);
            Assert.IsTrue(MoteModelRig.Find(h.Rig,"BATTERY_LEFT_LONG").gameObject.activeInHierarchy);

            h.CyclePart(3);
            Assert.AreEqual(2,h.Profile.carrier);
            Assert.AreEqual(.05f,h.Spec.comY,.0001f);
            Assert.AreNotEqual(a.comY,h.Spec.comY);
            Assert.AreEqual(.05f,h.Chassis.centerOfMass.y,.0001f);
            Assert.IsTrue(MoteModelRig.Find(h.Rig,"CARRIER_CRADLE").gameObject.activeInHierarchy);

            // Part B vehicle still boots a clean run.
            yield return null;
            h.Restart();
            h.scriptedGas=1;
            yield return Run(1);
            Assert.Greater(h.Distance,1f);
        }
        [UnityTest] public IEnumerator BestPersistsAcrossRestart() {
            yield return Boot();
            h.Restart();
            h.scriptedGas=1;
            yield return Run(2);
            float reached=h.Distance;
            h.scriptedGas=null;
            h.EndRun("test");
            Assert.Greater(reached,1f);
            Assert.AreEqual(reached,h.Best,.0001f);
            h.Restart();
            Assert.AreEqual(reached,h.Best,.0001f);
            Assert.AreEqual(reached,PlayerPrefs.GetFloat(HurdaTuning.BestKey),.0001f);
        }
        [UnityTest] public IEnumerator BatteryDrainsOnlyWhileGasHeld() {
            yield return Boot();
            h.Restart();
            float full=h.Battery;
            yield return Run(1);
            Assert.AreEqual(full,h.Battery,.001f);
            h.scriptedGas=1;
            yield return Run(1);
            float drained=full-h.Battery;
            Assert.Greater(drained,.6f);
            Assert.Less(drained,1.4f);
            h.scriptedGas=0;
            // gas is latched in Update, so let one frame and one physics step pass before sampling.
            yield return null;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float held=h.Battery;
            yield return Run(.5f);
            Assert.AreEqual(held,h.Battery,.001f);
            h.scriptedGas=-1;
            yield return Run(.5f);
            Assert.AreEqual(held,h.Battery,.001f);
        }
    }
}
