# MOTE-01 / Field recovery rover

[Blender 4.3 project, FBX, GLB and Cycles render](https://github.com/MrZekai/wrenchkin-prototype/actions/runs/49162205178/artifacts/16696472481) · [Verification run](https://github.com/MrZekai/wrenchkin-prototype/actions/runs/49162205178)

The GitHub Actions archive requires a signed-in account and expires on 13 March 2027. The source scripts and standalone preview below are versioned in the branch. Archive SHA-256 `bbbd0e7ba8a6c9d37d9446e4d8760d3a63adac795d42c9a46851aa8fcc4e3eb0`.

![MOTE-01 revision 1.1](hero.png)

[Front](front.png) · [Side](side.png) · [Rear](rear.png) · [Three-quarter](angle.png) · [Assembly](assembly.png)

[Download the standalone GLB preview](MOTE-01-preview.glb). This flat-shaded preview uses the same part coordinates and its own binary writer. To reproduce it with NumPy, run `python Tools/Blender/preview_glb.py` and pass `outputs/MOTE-01-preview.glb` to the GLB verifier.

The six 2000 x 1600 views use CPU triangle rasterization, sampled area shadows and the same model coordinates as the Blender pipeline. The separate Cycles image is rendered with Blender. The assembly image offsets actual modules for inspection. It does not show operating clearances.

## Source and export

The original v1 OBJ and MTL remain unchanged. The v1.1 generator replaces the front optics, adds status windows, helical springs and rear ventilation, and raises the guards and recovery tray. Cleanup merges coincident vertices only inside each assembly and removes zero-area triangles. Dimensions are 1.774 m wide, 1.567 m high and 2.141 m long. The output has 20 independently editable mesh objects.

From the repository root, using Python 3.11 in an isolated environment:

```sh
python -m pip install bpy==4.3.0 numpy==1.26.4
python Tools/Blender/studio_v11.py --render
python Tools/Blender/verify_mote.py outputs/MOTE-01_v11.glb
```

The Blender project includes a studio camera, three lights and a floor. The exports contain only robot geometry. To regenerate the additional raster views, install numba, Pillow and scipy and run `python Tools/Blender/mote_studio.py 2000 14 hero front side rear angle assembly`.

## Unity handoff

Import the FBX into a staging folder. Confirm metre scale, nose orientation, hub axes and URP material assignments before replacing runtime visuals. GLB requires a compatible glTF importer. These are visual meshes with static springs. Neither a suspension rig nor a tested wheel binding is included. The commercial mobile pass still needs LODs, material batching, device profiling and validation against the existing physics envelope.
