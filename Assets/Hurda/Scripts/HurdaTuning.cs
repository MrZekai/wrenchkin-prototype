using UnityEngine;
using Wrenchkin;

namespace Hurda
{
    /// <summary>Every tunable number of Hurda Tepesi lives here.</summary>
    public static class HurdaTuning
    {
        // Physics
        public const float GravityY = -18f;
        public const float FixedTimestep = .01f;
        public const float ChassisMass = 1.5f;
        public const float WheelMass = .25f;
        public const float WheelRadius = .38f;
        public const float SuspensionHz = 4.0f;
        public const float SuspensionDamping = .7f;
        public const float SuspensionAngle = 90f;
        public const float MotorMaxSpeed = 1800f;   // deg/s, forward-positive
        public const float MotorMaxTorque = 70f;
        public const float ReverseSpeed = -600f;    // deg/s, forward-positive (negative = reverse)
        public const float WheelFriction = 1.4f;
        public const float GroundFriction = 1f;
        public const float BodyFriction = .4f;
        public const float AirTiltTorque = 14f;
        public const float MaxAngularVelocity = 300f; // deg/s
        public const float ComY = -.15f;
        public const float BatterySeconds = 50f;
        public const float SpawnLift = .03f;

        // Part B alternatives
        public const float WheelsBRadius = .50f;
        public const float WheelsBFriction = 2.0f;
        public const float MotorBTorque = 115f;
        public const float BatteryBSeconds = 75f;
        public const float BatteryBExtraMass = .5f;
        public const float CarrierBComY = .05f;

        // Model contract (MOTE-01 v1.2 units, before scaling to physics wheel size)
        public const float ModelCompactWheelRadius = .32f;
        public const float ModelRidgeWheelRadius = .46f;
        public const float ModelWheelZ = .64f;
        public const float ModelAxleY = .09f;
        public const float ModelHeadZ = .30f;
        public const float ModelHeadY = .52f;
        public const float ModelHeadRadius = .12f;
        // Chassis side profile in model metres (x = model Z forward, y = model Y up).
        public static readonly Vector2[] ModelHull = {
            new Vector2(-1.17f, -.10f), new Vector2(-1.17f, .19f), new Vector2(-.2f, .30f),
            new Vector2(.03f, .52f), new Vector2(.59f, .52f), new Vector2(.86f, .21f),
            new Vector2(.86f, -.25f), new Vector2(-.74f, -.25f)
        };

        // Terrain
        public const int TerrainSeed = 1977;
        public const float TerrainLength = 800f;
        public const float TerrainBack = 20f;
        public const float TerrainStep = .5f;
        public const float TerrainFlat = 15f;
        public const float TerrainRamp = 30f;
        public const float BumpCenter = 20f;
        public const float BumpHalfWidth = 4f;
        public const float BumpHeight = 1.1f;
        public const float AmpStart = .5f;
        public const float AmpEnd = 1.8f;
        public const float TerrainDepth = 12f;
        public const float TerrainTopBand = .15f;
        public const float TerrainWallHeight = 10f;
        public const float TerrainEndFlat = 30f;

        // Camera
        public const float CamFov = 30f;
        public const float CamZNear = -14f;
        public const float CamZFar = -19f;
        public const float CamSpeedRef = 12f;
        public const float CamLookAhead = 3f;
        public const float CamSmooth = .25f;
        public const float CamYOffset = 1.4f;

        // Rules
        public const float FlipUpY = -.2f;
        public const float FlipSeconds = 1.5f;
        public const float StallSpeed = .3f;
        public const float StallSeconds = 2f;
        public const float SlowMoScale = .25f;
        public const float SlowMoSeconds = .3f;
        public const float RestartDelay = .4f;
        public const float GasThreshold = .1f;
        public const string BestKey = "hurda_best";

        public struct Spec
        {
            public float wheelRadius, wheelFriction, motorTorque, batterySeconds, chassisMass, comY;
        }

        /// <summary>Profile slot value 2 = part B, anything else = part A.</summary>
        public static Spec Resolve(Profile p)
        {
            var s = new Spec {
                wheelRadius = WheelRadius, wheelFriction = WheelFriction, motorTorque = MotorMaxTorque,
                batterySeconds = BatterySeconds, chassisMass = ChassisMass, comY = ComY
            };
            if (p == null) return s;
            if (p.wheels == 2) { s.wheelRadius = WheelsBRadius; s.wheelFriction = WheelsBFriction; }
            if (p.motor == 2) s.motorTorque = MotorBTorque;
            if (p.battery == 2) { s.batterySeconds = BatteryBSeconds; s.chassisMass += BatteryBExtraMass; }
            if (p.carrier == 2) s.comY = CarrierBComY;
            return s;
        }

        public static float ModelWheelRadius(Profile p)
        {
            return MoteModelRig.WheelChoice(p) == 1 ? ModelCompactWheelRadius : ModelRidgeWheelRadius;
        }
    }
}
