using UnityEngine;

namespace Wrenchkin
{
    /// <summary>Stable name-based contract for the imported MOTE-01 FBX hierarchy.</summary>
    public static class MoteModelRig
    {
        public const string ResourcePath = "MOTE-01/MOTE-01_v1.2_Modular";
        static readonly string[] Corners = { "FL", "FR", "RL", "RR" };

        public static Transform Find(Transform root, string exactName)
        {
            if (!root) return null;
            if (root.name == exactName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), exactName);
                if (found) return found;
            }
            return null;
        }

        // Unity may replace the FBX's single top-level node name with the
        // asset filename. Accept only the actual modular assembly root.
        public static Transform ResolveRoot(Transform imported)
        {
            if (!imported) return null;
            var named = Find(imported, "MOTE01_ROOT");
            if (named) return named;
            foreach (var candidate in imported.GetComponentsInChildren<Transform>(true))
            {
                if (candidate.Find("CHASSIS") && candidate.Find("FRONT_SENSOR") &&
                    candidate.Find("WHEEL_VARIANTS") && candidate.Find("MOTOR_VARIANTS") &&
                    candidate.Find("CARRIER_VARIANTS") && candidate.Find("BATTERY_LEFT") &&
                    candidate.Find("BATTERY_RIGHT"))
                    return candidate;
            }
            return null;
        }

        public static string DescribeHierarchy(Transform imported)
        {
            if (!imported) return "<null>";
            var output = new System.Text.StringBuilder();
            foreach (var node in imported.GetComponentsInChildren<Transform>(true))
                output.Append(node.parent ? node.parent.name : "<root>").Append("/")
                    .Append(node.name).Append(" pos=").Append(node.localPosition)
                    .Append(" scale=").Append(node.localScale).AppendLine();
            return output.ToString();
        }

        static bool Select(Transform root, string parentName, string selectedName,
            string first, string second, out string error)
        {
            var parent = Find(root, parentName);
            if (!parent)
            {
                error = "Missing model group: " + parentName;
                return false;
            }
            parent.gameObject.SetActive(true);
            var a = Find(parent, first);
            var b = Find(parent, second);
            if (!a || !b)
            {
                error = "Missing alternatives under " + parentName + ": " + first + " / " + second;
                return false;
            }
            a.gameObject.SetActive(selectedName == first);
            b.gameObject.SetActive(selectedName == second);
            error = null;
            return true;
        }

        public static int WheelChoice(Profile p) => p.wheels == 0 ? 2 : p.wheels;
        public static int MotorChoice(Profile p) => p.motor == 0 ? 2 : p.motor;
        public static int BatteryChoice(Profile p) => p.battery == 0 ? 2 : p.battery;
        public static int CarrierChoice(Profile p) => p.carrier == 0 ? 2 : p.carrier;

        public static bool Configure(Transform modelRoot, Profile profile, out string error)
        {
            if (!modelRoot || profile == null)
            {
                error = "Model root or profile is null.";
                return false;
            }

            modelRoot.gameObject.SetActive(true);
            var chassis = Find(modelRoot, "CHASSIS");
            var sensor = Find(modelRoot, "FRONT_SENSOR");
            var spine = Find(modelRoot, "SERVICE_SPINE");
            if (!chassis || !sensor || !spine)
            {
                error = "A required base assembly node is missing.";
                return false;
            }
            chassis.gameObject.SetActive(true);
            sensor.gameObject.SetActive(true);
            spine.gameObject.SetActive(true);

            string wheel = WheelChoice(profile) == 1 ? "WHEELS_COMPACT" : "WHEELS_RIDGE";
            string motor = MotorChoice(profile) == 1 ? "MOTOR_ECO" : "MOTOR_CLIMB";
            string carrier = CarrierChoice(profile) == 1 ? "CARRIER_MAST" : "CARRIER_CRADLE";
            string battery = BatteryChoice(profile) == 1 ? "LIGHT" : "LONG";

            if (!Select(modelRoot, "WHEEL_VARIANTS", wheel,
                "WHEELS_COMPACT", "WHEELS_RIDGE", out error)) return false;
            if (!Select(modelRoot, "MOTOR_VARIANTS", motor,
                "MOTOR_ECO", "MOTOR_CLIMB", out error)) return false;
            if (!Select(modelRoot, "CARRIER_VARIANTS", carrier,
                "CARRIER_MAST", "CARRIER_CRADLE", out error)) return false;

            var left = Find(modelRoot, "BATTERY_LEFT");
            var right = Find(modelRoot, "BATTERY_RIGHT");
            if (!left || !right)
            {
                error = "Battery cassette parents are missing.";
                return false;
            }
            left.gameObject.SetActive(true);
            right.gameObject.SetActive(true);

            var leftLight = Find(left, "BATTERY_LEFT_LIGHT");
            var leftLong = Find(left, "BATTERY_LEFT_LONG");
            var rightLight = Find(right, "BATTERY_RIGHT_LIGHT");
            var rightLong = Find(right, "BATTERY_RIGHT_LONG");
            if (!leftLight || !leftLong || !rightLight || !rightLong)
            {
                error = "One or more battery alternatives are missing.";
                return false;
            }

            bool useLight = battery == "LIGHT";
            leftLight.gameObject.SetActive(useLight);
            leftLong.gameObject.SetActive(!useLight);
            rightLight.gameObject.SetActive(useLight);
            rightLong.gameObject.SetActive(!useLight);
            error = null;
            return true;
        }

        public static Transform CoreSocket(Transform modelRoot, Profile profile)
        {
            return Find(modelRoot, CarrierChoice(profile) == 1
                ? "CORE_SOCKET_MAST" : "CORE_SOCKET_CRADLE");
        }

        // Compact's nominal root height is 0.41 m, but its rear hitch reaches
        // 0.449 m below root. Raise only that hitch by 39 mm, not the chassis.
        // Call once on a freshly instantiated model.
        public static bool ApplyCompactGroundClearance(Transform modelRoot, Transform robotFrame)
        {
            var hitch = Find(modelRoot, "RECOVERY_HITCH");
            if (!hitch || !robotFrame) return false;
            // The imported FBX root can carry an axis conversion rotation.
            // Use the robot frame, not the FBX node local up vector.
            hitch.position += robotFrame.TransformVector(Vector3.up * .039f);
            return true;
        }

        public static string WheelNodeName(int wheelChoice, string corner)
        {
            return (wheelChoice == 1 ? "COMPACT_" : "RIDGE_") + corner;
        }

        public static bool Validate(Transform modelRoot, Transform botRoot,
            Profile profile, out string error)
        {
            if (!modelRoot || !botRoot || profile == null)
            {
                error = "Cannot validate a null MOTE-01 instance.";
                return false;
            }

            int wheelChoice = WheelChoice(profile);
            float track = wheelChoice == 1 ? .73f : .99f;
            string prefix = wheelChoice == 1 ? "COMPACT_" : "RIDGE_";

            var sensor = Find(modelRoot, "FRONT_SENSOR");
            if (!sensor || botRoot.InverseTransformPoint(sensor.position).z < .5f)
            {
                error = "Front sensor is missing or does not face Unity +Z.";
                return false;
            }

            var socket = CoreSocket(modelRoot, profile);
            if (!socket || botRoot.InverseTransformPoint(socket.position).z > -.3f)
            {
                error = "Selected cargo socket is missing or is not behind the robot (-Z).";
                return false;
            }

            foreach (string corner in Corners)
            {
                var wheel = Find(modelRoot, prefix + corner);
                if (!wheel || !wheel.gameObject.activeInHierarchy)
                {
                    error = "Selected wheel is missing or inactive: " + prefix + corner;
                    return false;
                }

                Vector3 p = botRoot.InverseTransformPoint(wheel.position);
                float sx = corner[1] == 'L' ? -1f : 1f;
                float sz = corner[0] == 'F' ? 1f : -1f;
                if (Mathf.Abs(p.x - sx * track) > .025f ||
                    Mathf.Abs(p.y + .09f) > .025f ||
                    Mathf.Abs(p.z - sz * .64f) > .025f)
                {
                    error = "Wheel pivot mismatch at " + prefix + corner + ": " + p;
                    return false;
                }
            }

            int activeMeshes = modelRoot.GetComponentsInChildren<MeshFilter>(false).Length;
            if (activeMeshes != 20)
            {
                error = "Expected 20 active mesh objects for one build; found " + activeMeshes + ".";
                return false;
            }

            error = null;
            return true;
        }
    }

    public sealed partial class Relay
    {
        static bool missingMoteAssetWarning;

        bool TryAssembleImportedModel(bool driving, int changed)
        {
            var prefab = Resources.Load<GameObject>(MoteModelRig.ResourcePath);
            if (!prefab)
            {
                if (!missingMoteAssetWarning)
                {
                    Debug.LogWarning("MOTE-01 FBX is not imported under Assets/Resources. " +
                        "Using the legacy procedural fallback.");
                    missingMoteAssetWarning = true;
                }
                return false;
            }

            int wheelChoice = MoteModelRig.WheelChoice(build);
            float radius = wheelChoice == 1 ? .32f : .46f;
            bot = Group(transform, "MOTE-01", V(0, radius + .09f, 0));

            var visualRoot = Group(bot, "MOTE-01-Visual", Vector3.zero);
            var model = Instantiate(prefab, visualRoot, false);
            // Preserve imported axis/unit conversion and the original root name.
            model.name = prefab.name;

            var modelRoot = MoteModelRig.ResolveRoot(model.transform);
            if (!modelRoot)
                return RejectImportedModel(model, "Modular assembly root is missing.\n" + MoteModelRig.DescribeHierarchy(model.transform));

            if (!MoteModelRig.Configure(modelRoot, build, out var configurationError))
                return RejectImportedModel(model, configurationError);

            if (wheelChoice == 1 && !MoteModelRig.ApplyCompactGroundClearance(modelRoot, bot))
                return RejectImportedModel(model, "RECOVERY_HITCH node is missing.");

            ApplyImportedMaterials(model.transform);
            if (!MoteModelRig.Validate(modelRoot, bot, build, out var validationError))
                return RejectImportedModel(model, validationError);

            if (driving) ConfigureImportedPhysics(modelRoot, wheelChoice);
            else
            {
                // A missing workshop part must actually disappear.
                if (build.wheels == 0) MoteModelRig.Find(modelRoot, "WHEEL_VARIANTS").gameObject.SetActive(false);
                if (build.motor == 0) MoteModelRig.Find(modelRoot, "MOTOR_VARIANTS").gameObject.SetActive(false);
                if (build.battery == 0)
                {
                    MoteModelRig.Find(modelRoot, "BATTERY_LEFT").gameObject.SetActive(false);
                    MoteModelRig.Find(modelRoot, "BATTERY_RIGHT").gameObject.SetActive(false);
                }
                if (build.carrier == 0) MoteModelRig.Find(modelRoot, "CARRIER_VARIANTS").gameObject.SetActive(false);
            }
            ConfigureAssemblyAnimation(modelRoot, changed, wheelChoice);
            return true;
        }

        bool RejectImportedModel(GameObject model, string reason)
        {
            Debug.LogError("MOTE-01 FBX integration rejected: " + reason +
                " The legacy procedural model will be used instead.");
            if (model) model.SetActive(false);
            if (bot) { bot.gameObject.SetActive(false); Destroy(bot.gameObject); }
            bot = null;
            body = null;
            wheels.Clear();
            rims.Clear();
            rimRotationOffsets.Clear();
            movingParts.Clear();
            movingPartHome.Clear();
            return false;
        }

        static void NormalizeModelUnits(Transform model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            // Unity normally converts FBX centimetres to metres. This guard
            // catches import configurations that leave the model in cm/mm.
            if (size > 20f) model.localScale = Vector3.one * .01f;
            else if (size < .1f && size > 0f) model.localScale = Vector3.one * 100f;
        }

        void ApplyImportedMaterials(Transform model)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changedMaterial = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i]) continue;
                    int color = ImportedMaterialColor(materials[i].name);
                    if (color == 0) continue;
                    materials[i] = Paint(color);
                    changedMaterial = true;
                }
                if (changedMaterial) renderer.sharedMaterials = materials;
            }
        }

        static int ImportedMaterialColor(string materialName)
        {
            string name = materialName.ToLowerInvariant();
            if (name.Contains("graphite")) return Ink;
            if (name.Contains("ceramic")) return Ice;
            if (name.Contains("steel")) return Steel;
            if (name.Contains("rubber")) return Tire;
            if (name.Contains("cyan")) return Mint;
            if (name.Contains("amber")) return Gold;
            if (name.Contains("black")) return 0x0B1118;
            if (name.Contains("glass")) return 0x12313E;
            return 0;
        }

        void ConfigureImportedPhysics(Transform modelRoot, int wheelChoice)
        {
            body = bot.gameObject.AddComponent<Rigidbody>();
            body.mass = build.Mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.centerOfMass = V(0, -.09f, 0);

            AddImportedBox("COLLIDER_CHASSIS", V(0, -.02f, .06f), V(1.04f, .46f, 1.60f));
            AddImportedBox("COLLIDER_BATTERY_LEFT", V(-.405f, .36f, .31f), V(.31f, .32f, .56f));
            AddImportedBox("COLLIDER_BATTERY_RIGHT", V(.405f, .36f, .31f), V(.31f, .32f, .56f));
            AddImportedBox("COLLIDER_MOTOR", V(0, .04f, -.96f), V(.65f, .30f, .42f));
            AddImportedBox("COLLIDER_CARRIER", V(0, .30f, -.45f), V(.70f, .15f, .64f));

            string prefix = wheelChoice == 1 ? "COMPACT_" : "RIDGE_";
            foreach (string corner in new[] { "FL", "FR", "RL", "RR" })
            {
                var visual = MoteModelRig.Find(modelRoot, prefix + corner);
                if (!visual) continue;

                var physicsNode = new GameObject("PHYS_WHEEL_" + corner);
                physicsNode.transform.SetParent(bot, false);
                physicsNode.transform.localPosition =
                    bot.InverseTransformPoint(visual.position) + Vector3.up * .12f;
                // WheelCollider always uses the robot +Y suspension / +Z drive axes.
                // The imported visual may have an FBX conversion rotation.
                physicsNode.transform.localRotation = Quaternion.identity;
                Quaternion visualOffset = Quaternion.Inverse(physicsNode.transform.rotation) * visual.rotation;

                var wheel = physicsNode.AddComponent<WheelCollider>();
                wheel.radius = build.Radius;
                wheel.mass = 6f;
                wheel.suspensionDistance = .20f;
                wheel.suspensionSpring = new JointSpring {
                    spring = 9500f, damper = 920f, targetPosition = .55f
                };

                var forward = wheel.forwardFriction;
                forward.stiffness = wheelChoice == 2 ? 1.55f : .95f;
                wheel.forwardFriction = forward;
                var sideways = wheel.sidewaysFriction;
                sideways.stiffness = wheelChoice == 2 ? 1.45f : 1.05f;
                wheel.sidewaysFriction = sideways;
                wheel.ConfigureVehicleSubsteps(5, 5, 3);

                wheels.Add(wheel);
                rims.Add(visual);
                rimRotationOffsets.Add(visualOffset);
            }
            // WheelColliders do not provide lateral solid geometry. Add tire-side
            // guards so a wide configuration cannot ghost through narrow gates.
            float track=wheelChoice==1?.73f:.99f;
            float tireHalf=wheelChoice==1?.125f:.18f;
            foreach(int side in new[]{-1,1}) foreach(int end in new[]{-1,1})
                AddImportedBox("COLLIDER_WHEEL_SIDE",V(side*track,.02f,end*.64f),V(tireHalf*2,.18f,build.Radius*1.1f));
            body.ResetInertiaTensor();
        }

        void AddImportedBox(string name, Vector3 center, Vector3 size)
        {
            var colliderObject = new GameObject(name);
            colliderObject.transform.SetParent(bot, false);
            colliderObject.transform.localPosition = center;
            colliderObject.AddComponent<BoxCollider>().size = size;
        }

        void ConfigureAssemblyAnimation(Transform modelRoot, int changed, int wheelChoice)
        {
            movingParts.Clear();
            movingPartHome.Clear();
            if (changed < 0 || build.Get((Socket)changed) == 0) return;

            int motor = MoteModelRig.MotorChoice(build);
            int battery = MoteModelRig.BatteryChoice(build);
            int carrier = MoteModelRig.CarrierChoice(build);

            if (changed == 0)
                AddMovingPart(MoteModelRig.Find(modelRoot,
                    wheelChoice == 1 ? "WHEELS_COMPACT" : "WHEELS_RIDGE"));
            else if (changed == 1)
                AddMovingPart(MoteModelRig.Find(modelRoot,
                    motor == 1 ? "MOTOR_ECO" : "MOTOR_CLIMB"));
            else if (changed == 2)
            {
                string suffix = battery == 1 ? "LIGHT" : "LONG";
                AddMovingPart(MoteModelRig.Find(modelRoot, "BATTERY_LEFT_" + suffix));
                AddMovingPart(MoteModelRig.Find(modelRoot, "BATTERY_RIGHT_" + suffix));
            }
            else if (changed == 3)
                AddMovingPart(MoteModelRig.Find(modelRoot,
                    carrier == 1 ? "CARRIER_MAST" : "CARRIER_CRADLE"));

            snap = movingParts.Count > 0 ? 1f : 0f;
        }

        void AddMovingPart(Transform part)
        {
            if (!part) return;
            movingParts.Add(part);
            movingPartHome.Add(part.localPosition);
        }
    }
}

