# MOTE-01 — Blender asset preparation

This pipeline turns the source OBJ/MTL into a Blender scene, a studio preview render, and game-importable FBX/GLB exports.

## Run once Blender 4.x is installed

From the repository root:

```powershell
blender --background --python Tools/Blender/build_mote01.py
```

If Blender is not on PATH, use the full path to `blender.exe`.

## Outputs

The script writes beside the source OBJ:

- `MOTE-01_Studio.blend` — editable Blender scene.
- `MOTE-01_Studio_Preview.png` — three-quarter studio render.
- `MOTE-01_v1.glb` — game-asset interchange export.
- `MOTE-01_v1.fbx` — Unity interchange export.

The source OBJ/MTL is never modified. The studio floor, camera and lights are preview-only and are excluded from FBX/GLB export. Module meshes remain separate. Wheel origins are moved to their geometric centres. Named socket empties are created for future assembly integration.

## Important validation boundary

This script is authored for Blender 4.x but has not yet been executed because Blender was not detected in the development environment. The resulting scene, exports, normals, scale, pivots and render must be checked in Blender before the model is accepted. It does not create a final animation rig, collision setup, Unity prefab or LODs.
