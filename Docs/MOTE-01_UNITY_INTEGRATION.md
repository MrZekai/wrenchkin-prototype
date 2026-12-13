# MOTE-01 V1.2 — Unity integration and Red Team notes

## Runtime source
- Unity FBX: `Assets/Resources/MOTE-01/MOTE-01_v1.2_Modular.fbx`
- Authoring units: metres; +Y up; +Z front; -Z rear.
- Root: `MOTE01_ROOT`.
- Wheel pivots: X ±0.73 / ±0.99, Y -0.09, Z ±0.64.
- Wheel radii: Compact 0.32 m; Ridge 0.46 m.
- Payload sockets: Mast (0, 0.94, -0.45); Cradle (0, 0.53, -0.45).

## Runtime implementation
The FBX is loaded from Resources. Runtime code explicitly enables one option in each of the four families, validates the imported hierarchy, adds four WheelColliders at the named wheel pivots, and drives the four visual wheel meshes from WheelCollider.GetWorldPose. The visual mesh is not used as a collider source.

Compound collision is simplified to chassis, battery, motor and carrier boxes. Decorative mesh details have no colliders. The energy core is attached through the selected rear CORE_SOCKET node; the mission pickup remains ahead on +Z.

## Red Team findings and mitigations
1. The previous procedural visual put the optical face and cargo on the opposite sides. The imported rig contract is now +Z front / -Z cargo; the fallback geometry and cargo centre were aligned to that convention.
2. Compact nominal root height is 0.41 m, but RECOVERY_HITCH reaches 0.449 m below root. Runtime raises only RECOVERY_HITCH by 0.039 m; chassis and wheel pivots remain unchanged.
3. Measured outer model widths are approximately 1.778 m Compact and 2.399 m Ridge. Profile.Width and workshop labels now use those values. The 2.06 m gate still distinguishes the two packages.
4. The loaded core's centre-of-mass depth is now negative, matching the rear carrier.
5. Imported material names are mapped to shared URP materials; per-renderer material instances are not created.

## Verification boundary
The source GLB/CSV validator passes for the 46-node hierarchy, 36 unique meshes, eight materials, all eight alternatives, all 16 combinations, wheel pivots and the 39 mm Compact hitch discrepancy. This does **not** prove Unity FBX import, prefab hierarchy, WheelCollider grounding, Play Mode stability or Android performance. Those tests still require the Unity Editor.
