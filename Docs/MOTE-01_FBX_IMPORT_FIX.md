# Unity FBX import correction

Unity 6000.0.38f1 imported the committed portable FBX as a single empty GameObject (run 49186014469). The source geometry remains unchanged under Art/MOTE-01/v12/Modular. Generate the runtime FBX with Blender's native exporter before opening the Unity project locally or running CI:

```sh
python -m pip install bpy==4.3.0 numpy==1.26.4
python Tools/Blender/v12/export_unity_fbx.py
```

The exporter regenerates the source GLB and compares every byte with the approved GLB, exports all variants with nonzero scale, and checks a fresh Blender import against all 46 hierarchy nodes and 36 mesh face counts. The generated FBX is ignored by Git. Both CI jobs regenerate it from the same commit. Unity PlayMode validation remains mandatory; Blender verification alone is not evidence of a working Unity model or APK.
