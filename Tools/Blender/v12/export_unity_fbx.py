"""Export the approved modular source using Blender's native FBX exporter.

The portable FBX opens as an empty prefab in Unity. Do not edit the art
or loosen the Unity rig assertions. Rebuild only its interchange container.
"""
import tempfile
from pathlib import Path
import bpy
import numpy as np
from mathutils import Vector
from modular import assemble, save_glb, RIG, ROOT, ROOTNAME, colors, PAL, METAL, ROUGH

parts = assemble()
reference = ROOT / "Art/MOTE-01/v12/Modular/MOTE-01_v1.2_Modular.glb"
with tempfile.TemporaryDirectory() as tmp:
    rebuilt = Path(tmp) / "check.glb"
    save_glb(parts, rebuilt)
    assert rebuilt.read_bytes() == reference.read_bytes(), "Approved GLB geometry differs from source regeneration"

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0

materials = []
for i, name in enumerate(colors):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*PAL[i], 1)
    mat.use_nodes = True
    node = mat.node_tree.nodes.get('Principled BSDF')
    node.inputs['Base Color'].default_value = mat.diffuse_color
    node.inputs['Metallic'].default_value = METAL[i]
    node.inputs['Roughness'].default_value = ROUGH[i]
    materials.append(mat)

def xyz(p):
    return Vector((float(p[0]), -float(p[2]), float(p[1])))

objects = {}
for p in parts:
    mesh = None
    if len(p.v):
        vertices = (p.v - p.pivot)[:, [0, 2, 1]] * [1, -1, 1]
        mesh = bpy.data.meshes.new(p.name)
        mesh.from_pydata(vertices.tolist(), [], p.f.tolist())
        slots, indices = np.unique(p.m, return_inverse=True)
        for i in slots:
            mesh.materials.append(materials[int(i)])
        mesh.polygons.foreach_set('material_index', indices.astype(np.int32).ravel())
        layer = mesh.uv_layers.new(name='SurfaceUV')
        tri = vertices[p.f]
        axis = np.abs(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])).argmax(axis=1)
        uv = np.empty((len(tri), 3, 2), dtype=np.float32)
        for i in range(3):
            uv[axis == i] = tri[axis == i][:, :, [j for j in range(3) if j != i]]
        layer.data.foreach_set('uv', uv.ravel())
        mesh.update()
    obj = bpy.data.objects.new(p.name, mesh)
    scene.collection.objects.link(obj)
    objects[p.name] = obj
    if p.parent:
        obj.parent = objects[p.parent]
        obj.location = xyz(p.pivot - RIG[p.parent].pivot)
    obj.select_set(True)
bpy.context.view_layer.objects.active = objects[ROOTNAME]
bpy.context.view_layer.update()
assert len(objects) == 46
assert sum(o.type == 'MESH' for o in objects.values()) == 36

destination = ROOT / "Assets/Resources/MOTE-01/MOTE-01_v1.2_Modular.fbx"
destination.parent.mkdir(parents=True, exist_ok=True)
result = bpy.ops.export_scene.fbx(filepath=str(destination), use_selection=True,
    object_types={'EMPTY', 'MESH'}, axis_up='Y', axis_forward='-Z',
    apply_unit_scale=True, use_custom_props=False, bake_anim=False, add_leaf_bones=False)
assert result == {'FINISHED'} and destination.stat().st_size > 100000
bpy.ops.wm.read_factory_settings(use_empty=True)
assert bpy.ops.import_scene.fbx(filepath=str(destination), use_anim=False) == {'FINISHED'}
assert len(bpy.context.scene.objects) == 46
for p in parts:
    o = bpy.data.objects.get(p.name)
    assert o is not None, p.name
    assert (o.parent.name if o.parent else None) == p.parent, p.name
    if len(p.v):
        assert o.type == 'MESH' and len(o.data.polygons) == len(p.f), p.name
print("PASS: approved GLB matches source; Blender FBX round trip: 46 nodes, 36 meshes, exact parents and face counts.")
