# MOTE-01 v1.0 — Character Design & Production Specification

## Decision
MOTE-01 is Wrenchkin's signature playable machine: a compact four-wheel field-recovery rover, not a humanoid robot and not a generic toy car. Its personality comes from a readable optical face, purposeful movement, exposed suspension and a distinctive amber recovery cradle.

The v1.0 OBJ is a first production geometry pass, deliberately separated into named objects so the visual shell and functional modules can be attached, removed, animated and upgraded independently in Unity.

## Silhouette and proportions
- Overall visual footprint: approximately 1.8 m wide including wheels, 1.75 m long.
- Ground-up height: approximately 1.55 m with the recovery cradle.
- Front is negative Z; up is positive Y; units are metres.
- Low central monocoque, sloped front armour, four large independently visible wheels, high rear recovery cradle.
- Two cyan optical apertures and one amber status ring form the recognisable face.
- Battery cassettes sit visibly on the shoulders; motor is rear-mounted; the cargo cradle is a separate upper assembly.

## Visual identity
- Graphite: deep blue-black structural chassis.
- Ceramic: warm pale armour, avoiding a sterile all-white toy appearance.
- Steel: exposed machined suspension, hubs and fasteners.
- Rubber: dark, ribbed tyres with individual tread blocks.
- Cyan: optical sensors, charge indicators and powered status.
- Amber: safety, latches, recovery equipment and objective cues.
- Black / Glass: sensor recesses and optical lenses.

## Named detachable object groups
- MOTE01_Main_Chassis
- MOTE01_Front_Sensor_Face
- MOTE01_Top_Service_Spine
- MOTE01_Battery_Left / MOTE01_Battery_Right
- MOTE01_Drive_Motor
- MOTE01_Recovery_Cradle
- MOTE01_Suspension_[FL/FR/RL/RR]
- MOTE01_Wheel_[FL/FR/RL/RR]
- MOTE01_Fender_[FL/FR/RL/RR]
- MOTE01_Utility_Details

## Functional design rules
1. The central chassis is the stable root and owns the Rigidbody.
2. Wheels, battery cassettes, motor and recovery cradle are independent child assemblies.
3. The cargo core is carried by the amber cradle, not fused into the body.
4. Higher-capacity batteries must be visibly larger; stronger motors must show additional cooling and drive hardware.
5. Wide tyres increase track width and improve stability but must affect narrow-route clearance.
6. Cargo changes the centre of mass and handling; the visual cradle should show the carried core clearly.
7. Decorative geometry must not create extra colliders. Use simplified compound colliders on functional assemblies.

## Import and integration
- Import `MOTE-01_v1.obj` and `MOTE-01_v1.mtl` together into `Assets/Wrenchkin/Art/MOTE-01/`.
- Keep the OBJ's named object groups intact; do not merge the detachable modules.
- Use URP/Lit materials based on the MTL palette. Cyan and amber should receive controlled emission in Unity.
- Create a prefab with the chassis at the root and modules as children.
- Add colliders only to chassis and functional modules. Wheels should use WheelColliders for physics and the OBJ wheel meshes for visuals.
- Use the existing single-Rigidbody architecture; do not add a Rigidbody to every decorative mesh.
- Preserve the original procedural MOTE-01 implementation as a fallback until the imported prefab passes Unity Play Mode tests.

## Quality gate
This is a genuine editable polygon model asset, not a final shipped character. Before calling it production-ready:
- Inspect front, side, rear and three-quarter views in Unity.
- Check scale, normals, material assignments and object hierarchy.
- Verify wheel axis alignment and pivot placement.
- Add a proper rig/pivots for steering, suspension and module swaps.
- Produce mobile LODs and test draw calls, overdraw and memory.
- Review silhouette and readability on a phone-sized screen.
- Replace any visibly crude geometry identified during the art review.

## Current status
The OBJ/MTL are generated source assets. They have not yet been imported or visually reviewed in Unity because the Unity Editor is not installed in the reported development environment. Do not claim a Unity prefab, rig, animation or APK exists until those steps are completed.
