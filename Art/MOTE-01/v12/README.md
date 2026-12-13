# MOTE-01 / 1.2

The standard files contain Ridge, Climb, Long and Cradle. The Compact files contain Compact, Eco, Light and Mast. Each export contains only the visible assembly. The four combinations of paired part families give sixteen possible builds. Replace wheel groups together with matching LINK and GUARD children. Swap both battery cassettes together.

The authoring coordinates are metres, +Y up, +Z forward. Hub positions are X ±0.73 or ±0.99, Y −0.09, Z ±0.64. Payload sockets are at (0, 0.53, −0.45) and (0, 0.94, −0.45). FBX stores centimetres. The material UVs are projected per face for tiling, not a unique bake atlas.

With Blender 4.3, run Tools/Blender/v12/Build-Studio.ps1 from PowerShell or run the following command at the project root.

```sh
blender --background --factory-startup --python-exit-code 1 --python Tools/Blender/v12/studio.py -- --render
```

The studio script targets outputs/v12/Studio. It creates a separate master scene with switchable collections, two export sets, six product views, eight option views and four comparison pairs. All option collections have matching viewport and render toggles. The supplied portable exports were created directly from mesh data. A Blender installation is required to generate the master scene and Cycles images.
