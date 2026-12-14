# Unity FBX import correction

Unity imported the portable FBX as an empty GameObject (run 49186014469). The first native export attempt stopped at a byte-for-byte regeneration assertion (49186808023); the cause of the regeneration difference is not established.

The runtime converter now reads positions, normals, UVs, triangle indices, materials and parent transforms directly from the committed, approved GLB. It restores unit scale for selectable variants and uses Blender's native FBX exporter. Reimport verifies all 46 hierarchy nodes, parent links, and 36 mesh triangle counts. Both CI jobs regenerate the runtime asset from the exact committed GLB. Unity runtime and APK tests remain mandatory. No source artwork is changed.

Local generation before opening Unity:

```sh
python -m pip install bpy==4.3.0 numpy==1.26.4
python Tools/Blender/v12/export_unity_fbx.py
```
