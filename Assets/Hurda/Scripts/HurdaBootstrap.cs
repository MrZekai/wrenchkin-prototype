using System.Collections.Generic;
using UnityEngine;
using Wrenchkin;

namespace Hurda
{
    internal enum HurdaState { Ready, Running, Ending, Ended }

    /// <summary>Single scene component of Hurda Tepesi: builds the hill, MOTE-01, camera and HUD in Start.</summary>
    public sealed class HurdaBootstrap : MonoBehaviour
    {
        /// <summary>Serialized in the scene so the shader is included in player builds.</summary>
        public Shader unlit;

        /// <summary>Test hook: when set (-1..1) it replaces player input, using the same physics path.</summary>
        internal float? scriptedGas;
        float motorSign = 1f, poweredTime;
        bool motorSignChecked;

        internal HurdaState State { get; private set; }
        internal float Distance { get; private set; }
        internal float Battery { get; private set; }
        internal float Best { get; private set; }
        internal string EndReason { get; private set; }
        internal Profile Profile { get; private set; }
        internal HurdaTuning.Spec Spec { get; private set; }
        internal Transform Rig { get; private set; }
        internal Rigidbody2D Chassis { get; private set; }
        internal Rigidbody2D FrontWheel { get; private set; }
        internal Rigidbody2D RearWheel { get; private set; }
        internal CircleCollider2D FrontCollider { get; private set; }
        internal CircleCollider2D RearCollider { get; private set; }
        internal Camera Cam { get; private set; }
        internal bool Booted { get; private set; }

        sealed class WheelVisual
        {
            public Transform node;
            public bool front;
            public Quaternion rest;
            public float restZ;
        }

        readonly List<WheelVisual> wheelVisuals = new List<WheelVisual>();
        readonly List<Material> vehicleMaterials = new List<Material>();
        GameObject vehicleRoot, terrainRoot;
        HurdaArt art;
        HurdaHud hud;
        EdgeCollider2D ground;
        CircleCollider2D head;
        WheelJoint2D rearJoint;
        Vector2 anchorFront, anchorRear;
        Vector2 spawn;
        float startX;
        float inputGas, gas;
        bool tapDown;
        Vector2 tapPos;
        bool anyInputSeen;
        float endAt, endedAt;
        float flipTimer, stallTimer;
        Vector3 camVelocity;
        int shownDistance = -1, shownBest = -1;
        float previousFixed;
        Vector2 previousGravity;
        Shader shader;

        void Start()
        {
            if (Booted) return;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
            Screen.orientation = ScreenOrientation.AutoRotation;
#endif
            previousFixed = Time.fixedDeltaTime;
            previousGravity = Physics2D.gravity;
            Time.fixedDeltaTime = HurdaTuning.FixedTimestep;
            Physics2D.gravity = new Vector2(0f, HurdaTuning.GravityY);

            Best = PlayerPrefs.GetFloat(HurdaTuning.BestKey, 0f);
            Profile = new Profile { wheels = 1, motor = 1, battery = 1, carrier = 1 };

            shader = unlit;
            if (!shader) shader = Shader.Find("Hurda/UnlitVertexColor");
            if (!shader) shader = Shader.Find("Sprites/Default");

            var camObject = new GameObject("Hurda Camera");
            camObject.tag = "MainCamera";
            camObject.transform.SetParent(transform, false);
            Cam = camObject.AddComponent<Camera>();
            Cam.fieldOfView = HurdaTuning.CamFov;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(.04f, .2f, .27f);
            Cam.nearClipPlane = .3f;
            Cam.farClipPlane = 400f;
            Cam.transform.rotation = Quaternion.identity;

            art = new HurdaArt(transform, shader, Cam);
            terrainRoot = new GameObject("Terrain Collider");
            terrainRoot.transform.SetParent(transform, false);
            var groundMaterial = new PhysicsMaterial2D("HurdaGround") { friction = HurdaTuning.GroundFriction, bounciness = 0f };
            ground = HurdaTerrain.BuildCollider(terrainRoot, groundMaterial);

            hud = new HurdaHud();
            BuildVehicle();
            hud.SetPartLabels(Profile);
            State = HurdaState.Ready;
            hud.ShowOverlay(true, -1f);
            Booted = true;
        }

        // ------------------------------------------------------------ vehicle

        Rigidbody2D NewBody(GameObject go, float mass)
        {
            var rb = go.AddComponent<Rigidbody2D>();
            rb.mass = mass;
            rb.gravityScale = 1f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
            return rb;
        }

        void BuildVehicle()
        {
            if (vehicleRoot)
            {
                vehicleRoot.SetActive(false);
                Destroy(vehicleRoot);
            }
            foreach (var m in vehicleMaterials) if (m) Destroy(m);
            vehicleMaterials.Clear();
            wheelVisuals.Clear();
            Rig = null;

            var spec = HurdaTuning.Resolve(Profile);
            Spec = spec;
            float s = spec.wheelRadius / HurdaTuning.ModelWheelRadius(Profile);
            anchorFront = new Vector2(HurdaTuning.ModelWheelZ, -HurdaTuning.ModelAxleY) * s;
            anchorRear = new Vector2(-HurdaTuning.ModelWheelZ, -HurdaTuning.ModelAxleY) * s;

            vehicleRoot = new GameObject("MOTE-01 Vehicle");
            vehicleRoot.transform.SetParent(transform, false);
            var chassisObject = new GameObject("Chassis");
            chassisObject.transform.SetParent(vehicleRoot.transform, false);

            // Visual rig: model +Z (forward) is turned onto world +X, right side faces the camera.
            var group = new GameObject("MOTE-01 Visual").transform;
            group.SetParent(chassisObject.transform, false);
            group.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var model = LoadRig(group, out var rig);
            if (rig)
            {
                MeasureAnchors(group, rig, s);
                Rig = rig;
            }
            group.localScale = Vector3.one * s;

            // Spawn pose: wheels just above the flat start of the hill.
            startX = 0f;
            float lowest = Mathf.Min(anchorFront.y, anchorRear.y);
            spawn = new Vector2(startX, HurdaTerrain.Height(startX) + spec.wheelRadius - lowest + HurdaTuning.SpawnLift);
            chassisObject.transform.SetPositionAndRotation(new Vector3(spawn.x, spawn.y, 0f), Quaternion.identity);

            Chassis = NewBody(chassisObject, spec.chassisMass);
            var bodyMaterial = new PhysicsMaterial2D("HurdaBody") { friction = HurdaTuning.BodyFriction, bounciness = 0f };
            var hull = chassisObject.AddComponent<PolygonCollider2D>();
            var path = new Vector2[HurdaTuning.ModelHull.Length];
            for (int i = 0; i < path.Length; i++) path[i] = HurdaTuning.ModelHull[i] * s;
            hull.pathCount = 1;
            hull.SetPath(0, path);
            hull.sharedMaterial = bodyMaterial;

            var headObject = new GameObject("Head");
            headObject.transform.SetParent(chassisObject.transform, false);
            headObject.transform.localPosition = new Vector3(HurdaTuning.ModelHeadZ * s, HurdaTuning.ModelHeadY * s, 0f);
            head = headObject.AddComponent<CircleCollider2D>();
            head.radius = HurdaTuning.ModelHeadRadius * s;
            head.isTrigger = true;

            // Set after all colliders so the automatic centre of mass does not overwrite it.
            Chassis.centerOfMass = new Vector2(0f, spec.comY);

            var wheelMaterial = new PhysicsMaterial2D("HurdaWheel") { friction = spec.wheelFriction, bounciness = 0f };
            FrontWheel = MakeWheel("Wheel Front", anchorFront, wheelMaterial, spec.wheelRadius, out var frontCollider, out var frontJoint);
            RearWheel = MakeWheel("Wheel Rear", anchorRear, wheelMaterial, spec.wheelRadius, out var rearCollider, out rearJoint);
            FrontCollider = frontCollider;
            RearCollider = rearCollider;
            frontJoint.useMotor = false;
            rearJoint.useMotor = false;

            if (rig) CaptureWheelVisuals(rig);
            ResetPose();
            Battery = spec.batterySeconds;
            SnapCamera();
            hud.SetBattery(1f);
        }

        Rigidbody2D MakeWheel(string name, Vector2 anchor, PhysicsMaterial2D material, float radius,
            out CircleCollider2D collider, out WheelJoint2D joint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(vehicleRoot.transform, false);
            go.transform.position = new Vector3(spawn.x + anchor.x, spawn.y + anchor.y, 0f);
            var rb = NewBody(go, HurdaTuning.WheelMass);
            collider = go.AddComponent<CircleCollider2D>();
            collider.radius = radius;
            collider.sharedMaterial = material;
            joint = go.AddComponent<WheelJoint2D>();
            joint.connectedBody = Chassis;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = Vector2.zero;
            joint.connectedAnchor = anchor;
            joint.suspension = new JointSuspension2D {
                frequency = HurdaTuning.SuspensionHz,
                dampingRatio = HurdaTuning.SuspensionDamping,
                angle = HurdaTuning.SuspensionAngle
            };
            return rb;
        }

        GameObject LoadRig(Transform group, out Transform rig)
        {
            rig = null;
            var prefab = Resources.Load<GameObject>(MoteModelRig.ResourcePath);
            if (!prefab)
            {
                Debug.LogWarning("MOTE-01 model is missing at Resources/" + MoteModelRig.ResourcePath +
                    "; the vehicle will be invisible.");
                return null;
            }
            var model = Instantiate(prefab, group, false);
            var resolved = MoteModelRig.ResolveRoot(model.transform);
            if (!resolved)
            {
                Debug.LogError("MOTE-01 modular root not found.\n" + MoteModelRig.DescribeHierarchy(model.transform));
                return model;
            }
            if (!MoteModelRig.Configure(resolved, Profile, out var issue))
            {
                Debug.LogError("MOTE-01 configure failed: " + issue);
                return model;
            }
            FixMaterials(model);
            rig = resolved;
            return model;
        }

        void FixMaterials(GameObject model)
        {
            var moon = Resources.Load<Shader>("MoonRim");
            var lit = moon ? moon : shader;
            if (!lit) return;
            var palette = new Dictionary<string, Material>();
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var list = renderer.sharedMaterials;
                for (int j = 0; j < list.Length; j++)
                {
                    string n = list[j] ? list[j].name.ToLowerInvariant() : "";
                    if (!palette.TryGetValue(n, out var mat))
                    {
                        mat = new Material(lit);
                        palette[n] = mat;
                        vehicleMaterials.Add(mat);
                        string hex = n.Contains("ceramic") ? "#BBD9D6" : n.Contains("rubber") ? "#16232F" :
                            n.Contains("cyan") ? "#61FFF6" : n.Contains("steel") ? "#668DA7" :
                            n.Contains("amber") ? "#E79B4B" : "#294055";
                        ColorUtility.TryParseHtmlString(hex, out var color);
                        mat.color = color;
                        if (moon)
                        {
                            mat.SetFloat("_Metallic", .17f);
                            mat.SetFloat("_Smoothness", .35f);
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", color * (n.Contains("cyan") ? 1.8f : .13f));
                        }
                    }
                    list[j] = mat;
                }
                renderer.sharedMaterials = list;
            }
        }

        Transform WheelNode(Transform rig, string corner)
        {
            return MoteModelRig.Find(rig, MoteModelRig.WheelNodeName(MoteModelRig.WheelChoice(Profile), corner));
        }

        // Wheel pivots in the (unscaled) visual frame -> 2D chassis anchors.
        void MeasureAnchors(Transform group, Transform rig, float scale)
        {
            Vector2 f = Vector2.zero, r = Vector2.zero;
            int nf = 0, nr = 0;
            foreach (string corner in new[] { "FL", "FR", "RL", "RR" })
            {
                var node = WheelNode(rig, corner);
                if (!node) continue;
                var local = group.InverseTransformPoint(node.position);
                var p = new Vector2(local.z, local.y) * scale;
                if (corner[0] == 'F') { f += p; nf++; } else { r += p; nr++; }
            }
            if (nf > 0) anchorFront = f / nf;
            if (nr > 0) anchorRear = r / nr;
        }

        void CaptureWheelVisuals(Transform rig)
        {
            foreach (string corner in new[] { "FL", "FR", "RL", "RR" })
            {
                var node = WheelNode(rig, corner);
                if (!node) continue;
                wheelVisuals.Add(new WheelVisual {
                    node = node, front = corner[0] == 'F', rest = node.rotation, restZ = node.position.z
                });
            }
        }

        static void Place(Rigidbody2D rb, Vector2 position, float rotation)
        {
            rb.position = position;
            rb.rotation = rotation;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.transform.SetPositionAndRotation(new Vector3(position.x, position.y, 0f), Quaternion.Euler(0f, 0f, rotation));
        }

        void ResetPose()
        {
            Place(Chassis, spawn, 0f);
            Place(FrontWheel, spawn + anchorFront, 0f);
            Place(RearWheel, spawn + anchorRear, 0f);
            rearJoint.useMotor = false;
        }

        // ------------------------------------------------------------ run control

        /// <summary>Starts a run, or instantly resets bodies, battery and camera in place after an end.</summary>
        internal void Restart()
        {
            Time.timeScale = 1f;
            Distance = 0f;
            Battery = Spec.batterySeconds;
            flipTimer = 0f;
            stallTimer = 0f;
            EndReason = null;
            ResetPose();
            SnapCamera();
            hud.ShowOverlay(false, -1f);
            hud.SetBattery(1f);
            State = HurdaState.Running;
        }

        internal void EndRun(string reason)
        {
            if (State != HurdaState.Running) return;
            EndReason = reason;
            State = HurdaState.Ending;
            endAt = Time.unscaledTime;
            Time.timeScale = HurdaTuning.SlowMoScale;
            if (Distance > Best)
            {
                Best = Distance;
                PlayerPrefs.SetFloat(HurdaTuning.BestKey, Best);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Cycles one profile slot (0 wheels, 1 motor, 2 battery, 3 carrier) between part A and B.</summary>
        internal void CyclePart(int slot)
        {
            if (State == HurdaState.Running || State == HurdaState.Ending) return;
            switch (slot)
            {
                case 0: Profile.wheels = Profile.wheels == 2 ? 1 : 2; break;
                case 1: Profile.motor = Profile.motor == 2 ? 1 : 2; break;
                case 2: Profile.battery = Profile.battery == 2 ? 1 : 2; break;
                case 3: Profile.carrier = Profile.carrier == 2 ? 1 : 2; break;
                default: return;
            }
            BuildVehicle();
            hud.SetPartLabels(Profile);
        }

        // ------------------------------------------------------------ input

        void ReadInput()
        {
            inputGas = 0f;
            tapDown = false;
            try
            {
                bool gasHeld = false, brakeHeld = false;
                float half = Screen.width * .5f;
                int touches = Input.touchCount;
                for (int i = 0; i < touches; i++)
                {
                    var t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                    if (t.position.x >= half) gasHeld = true; else brakeHeld = true;
                    if (t.phase == TouchPhase.Began && !tapDown) { tapDown = true; tapPos = t.position; }
                }
                if (touches == 0)
                {
                    if (Input.GetMouseButton(0))
                    {
                        if (Input.mousePosition.x >= half) gasHeld = true; else brakeHeld = true;
                    }
                    if (Input.GetMouseButtonDown(0)) { tapDown = true; tapPos = Input.mousePosition; }
                }
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) gasHeld = true;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) brakeHeld = true;
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) { tapDown = true; tapPos = new Vector2(-1f, -1f); }
                inputGas = gasHeld ? 1f : brakeHeld ? -1f : 0f;
            }
            catch (System.InvalidOperationException)
            {
                // Legacy input disabled in this editor configuration: ignore, scriptedGas still works.
            }
        }

        void Update()
        {
            if (!Booted || !Chassis) return;
            ReadInput();
            gas = Mathf.Clamp(scriptedGas ?? inputGas, -1f, 1f);
            if (!anyInputSeen && Mathf.Abs(gas) > HurdaTuning.GasThreshold && State == HurdaState.Running)
            {
                anyInputSeen = true;
                hud.FirstInput();
            }

            if (State == HurdaState.Ending && Time.unscaledTime - endAt >= HurdaTuning.SlowMoSeconds)
            {
                Time.timeScale = 1f;
                State = HurdaState.Ended;
                endedAt = Time.unscaledTime;
                hud.ShowOverlay(true, Distance);
            }
            else if ((State == HurdaState.Ready || State == HurdaState.Ended) && tapDown)
            {
                int part = hud.HitPart(tapPos);
                if (part >= 0) CyclePart(part);
                else if (State == HurdaState.Ready || Time.unscaledTime - endedAt >= HurdaTuning.RestartDelay) Restart();
            }

            int d = Mathf.FloorToInt(Distance), b = Mathf.FloorToInt(Best);
            if (d != shownDistance || b != shownBest)
            {
                shownDistance = d; shownBest = b;
                hud.SetDistance(Distance, Best);
            }
            hud.SetBattery(Spec.batterySeconds > 0f ? Battery / Spec.batterySeconds : 0f);
            hud.Tick(Time.unscaledDeltaTime);
        }

        void FixedUpdate()
        {
            if (!Booted || !Chassis) return;
            float dt = Time.fixedDeltaTime;
            bool running = State == HurdaState.Running;
            float g = running ? gas : 0f;
            bool gasHeld = g > HurdaTuning.GasThreshold;
            bool brakeHeld = g < -HurdaTuning.GasThreshold;
            bool power = gasHeld && Battery > 0f;
            if (power) Battery = Mathf.Max(0f, Battery - dt);

            bool airborne = !FrontCollider.IsTouching(ground) && !RearCollider.IsTouching(ground);
            if (airborne)
            {
                rearJoint.useMotor = false;
                if (power) Chassis.AddTorque(HurdaTuning.AirTiltTorque);
                else if (brakeHeld) Chassis.AddTorque(-HurdaTuning.AirTiltTorque);
            }
            else if (power || brakeHeld)
            {
                // The joint lives on the wheel (bodyA) with the chassis connected (bodyB), so in Box2D terms
                // motorSpeed = wChassis - wWheel. Driving right needs a clockwise (negative) wheel spin,
                // hence a positive motorSpeed. The sign is verified at runtime below in case Unity differs.
                float forward = power ? HurdaTuning.MotorMaxSpeed * g : HurdaTuning.ReverseSpeed;
                rearJoint.motor = new JointMotor2D { motorSpeed = motorSign * forward, maxMotorTorque = Spec.motorTorque };
                rearJoint.useMotor = true;
                if (!motorSignChecked)
                {
                    poweredTime += dt;
                    if (poweredTime > .15f)
                    {
                        float wheelSpin = RearWheel.angularVelocity - Chassis.angularVelocity;
                        // Forward drive must spin the wheel clockwise (negative); reverse counter-clockwise.
                        bool wrong = power ? wheelSpin > 30f : wheelSpin < -30f;
                        if (wrong) { motorSign = -motorSign; Debug.Log("HURDA motor sign flipped"); }
                        if (Mathf.Abs(wheelSpin) > 30f) motorSignChecked = true;
                    }
                }
            }
            else rearJoint.useMotor = false;

            float limit = HurdaTuning.MaxAngularVelocity;
            Chassis.angularVelocity = Mathf.Clamp(Chassis.angularVelocity, -limit, limit);

            if (State == HurdaState.Running || State == HurdaState.Ending)
                Distance = Mathf.Max(Distance, Chassis.position.x - startX);
            if (!running) return;

            if (head.IsTouching(ground)) { EndRun("crash"); return; }
            float upY = Mathf.Cos(Chassis.rotation * Mathf.Deg2Rad);
            flipTimer = upY < HurdaTuning.FlipUpY ? flipTimer + dt : 0f;
            if (flipTimer >= HurdaTuning.FlipSeconds) { EndRun("flip"); return; }
            stallTimer = Battery <= 0f && Chassis.linearVelocity.magnitude < HurdaTuning.StallSpeed ? stallTimer + dt : 0f;
            if (stallTimer >= HurdaTuning.StallSeconds) EndRun("battery");
        }

        // ------------------------------------------------------------ camera / visuals

        void SnapCamera()
        {
            camVelocity = Vector3.zero;
            if (Cam && Chassis) Cam.transform.position = CameraTarget();
            if (art != null && Cam) art.Tick();
        }

        Vector3 CameraTarget()
        {
            Vector3 p = Chassis.transform.position;
            Vector2 v = Chassis.linearVelocity;
            float look = Mathf.Clamp(v.x / HurdaTuning.CamSpeedRef, -1f, 1f) * HurdaTuning.CamLookAhead;
            float z = Mathf.Lerp(HurdaTuning.CamZNear, HurdaTuning.CamZFar, Mathf.Clamp01(v.magnitude / HurdaTuning.CamSpeedRef));
            return new Vector3(p.x + look, p.y + HurdaTuning.CamYOffset, z);
        }

        void LateUpdate()
        {
            if (!Booted || !Chassis) return;
            // Left/right wheel pairs share one 2D wheel.
            foreach (var w in wheelVisuals)
            {
                if (!w.node) continue;
                var source = (w.front ? FrontWheel : RearWheel).transform;
                w.node.position = new Vector3(source.position.x, source.position.y, w.restZ);
                w.node.rotation = source.rotation * w.rest;
            }
            var t = Cam.transform;
            t.position = Vector3.SmoothDamp(t.position, CameraTarget(), ref camVelocity, HurdaTuning.CamSmooth);
            t.rotation = Quaternion.identity;
            art.Tick();
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (Booted)
            {
                Time.fixedDeltaTime = previousFixed;
                Physics2D.gravity = previousGravity;
            }
            foreach (var m in vehicleMaterials) if (m) Destroy(m);
            if (hud != null) hud.Dispose();
            if (art != null) art.Dispose();
        }
    }
}
