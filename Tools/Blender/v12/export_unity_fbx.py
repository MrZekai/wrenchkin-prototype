"""Convert the approved GLB directly into a native Blender FBX for Unity.
No procedural regeneration: the committed GLB is the geometry authority.
"""
import json
import struct
import hashlib
from pathlib import Path
import bpy
import numpy as np
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[3]
source = ROOT / "Art/MOTE-01/v12/Modular/MOTE-01_v1.2_Modular.glb"
raw = source.read_bytes()
magic, version, total = struct.unpack_from("<4sII", raw)
assert (magic, version, total) == (b"glTF", 2, len(raw))
n, kind = struct.unpack_from("<I4s", raw, 12)
assert kind == b"JSON"
doc = json.loads(raw[20:20+n])
length, kind = struct.unpack_from("<I4s", raw, 20+n)
assert kind == b"BIN\0" and 28+n+length == len(raw)
binary = memoryview(raw)[28+n:]
assert len(doc["nodes"]) == 46 and len(doc["meshes"]) == 36 and len(doc["materials"]) == 8

def accessor(i):
    a = doc["accessors"][i]
    v = doc["bufferViews"][a["bufferView"]]
    dtype = np.dtype({5123:"<u2",5125:"<u4",5126:"<f4"}[a["componentType"]])
    width = {"SCALAR":1,"VEC2":2,"VEC3":3}[a["type"]]
    assert v["buffer"] == 0 and not a.get("sparse") and not a.get("normalized")
    assert v.get("byteStride",width*dtype.itemsize) == width*dtype.itemsize
    offset = v.get("byteOffset",0)+a.get("byteOffset",0)
    count = a["count"]*width
    assert offset+count*dtype.itemsize <= v.get("byteOffset",0)+v["byteLength"]
    result = np.frombuffer(binary,dtype=dtype,count=count,offset=offset).reshape(-1,width)
    assert np.isfinite(result).all()
    return result

def xyz(values):
    # Approved source uses Unity X-right/Y-up/+Z forward coordinates.
    # Unity FBX import mirrors X when converting from the right-handed FBX.
    # Pre-reflect X here; reverse triangle winding below to preserve normals.
    return np.asarray(values)[..., [0,2,1]] * [-1,-1,1]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
materials = []
for m in doc["materials"]:
    mat = bpy.data.materials.new(m["name"])
    pbr = m["pbrMetallicRoughness"]
    mat.diffuse_color = pbr["baseColorFactor"]
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = mat.diffuse_color
    shader.inputs['Metallic'].default_value = pbr["metallicFactor"]
    shader.inputs['Roughness'].default_value = pbr["roughnessFactor"]
    shader.inputs['Emission Color'].default_value = (*m.get("emissiveFactor",[0,0,0]),1)
    shader.inputs['Emission Strength'].default_value = 1
    materials.append(mat)

objects, expected = {}, {}
def visit(i, parent=None):
    node = doc["nodes"][i]
    name = node["name"]
    assert name not in objects and "matrix" not in node
    assert node.get("rotation",[0,0,0,1]) == [0,0,0,1]
    # Scale zero is solely the approved GLB's default option visibility.
    # All alternatives must be exported at full scale for Unity selection.
    assert node.get("scale",[1,1,1]) in ([1,1,1],[0,0,0])
    mesh = None
    faces_count = 0
    if "mesh" in node:
        m = doc["meshes"][node["mesh"]]
        assert m["name"] == name
        verts, faces, uvs, normals, face_materials = [], [], [], [], []
        slots = sorted({p["material"] for p in m["primitives"]})
        offset = 0
        for p in m["primitives"]:
            assert p.get("mode",4) == 4
            a = p["attributes"]
            pos = xyz(accessor(a["POSITION"]))
            normal = xyz(accessor(a["NORMAL"]))
            uv = accessor(a["TEXCOORD_0"]).copy()
            # GLTF UV origin is top-left, Blender's is bottom-left.
            uv[:,1] = 1-uv[:,1]
            ind = accessor(p["indices"]).astype(np.int32).reshape(-1,3)
            assert len(pos)==len(normal)==len(uv) and ind.min()>=0 and ind.max()<len(pos)
            verts.append(pos); faces.append(ind[:, [0,2,1]]+offset)
            uvs.append(uv); normals.append(normal)
            face_materials.extend([slots.index(p["material"])]*len(ind))
            offset += len(pos)
        vertices, triangles = np.concatenate(verts), np.concatenate(faces)
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(vertices.tolist(), [], triangles.tolist())
        mesh.update()
        for slot in slots: mesh.materials.append(materials[slot])
        mesh.polygons.foreach_set('material_index',np.asarray(face_materials,dtype=np.int32))
        loop_ids = np.empty(len(mesh.loops),dtype=np.int32)
        mesh.loops.foreach_get('vertex_index',loop_ids)
        layer = mesh.uv_layers.new(name='SurfaceUV')
        layer.data.foreach_set('uv',np.concatenate(uvs)[loop_ids].astype(np.float32).ravel())
        mesh.normals_split_custom_set(np.concatenate(normals)[loop_ids].tolist())
        mesh.update()
        faces_count = len(triangles)
        assert len(mesh.polygons) == faces_count
    obj = bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(obj)
    objects[name] = obj
    if parent: obj.parent = parent
    obj.location = Vector(xyz(node.get("translation",[0,0,0])).tolist())
    obj.select_set(True)
    expected[name] = (parent.name if parent else None,faces_count)
    for child in node.get("children",[]): visit(child,obj)

roots = doc["scenes"][doc.get("scene",0)]["nodes"]
assert len(roots)==1
visit(roots[0])
assert len(objects)==46 and sum(o.type=='MESH' for o in objects.values())==36
bpy.context.view_layer.objects.active = objects["MOTE01_ROOT"]
bpy.context.view_layer.update()
destination = ROOT / "Assets/Resources/MOTE-01/MOTE-01_v1.2_Modular.fbx"
destination.parent.mkdir(parents=True,exist_ok=True)
assert bpy.ops.export_scene.fbx(filepath=str(destination),use_selection=True,
    object_types={'EMPTY','MESH'},axis_up='Y',axis_forward='-Z',apply_unit_scale=True,
    use_custom_props=False,bake_anim=False,add_leaf_bones=False) == {'FINISHED'}
assert destination.stat().st_size>100000
bpy.ops.wm.read_factory_settings(use_empty=True)
assert bpy.ops.import_scene.fbx(filepath=str(destination),use_anim=False)=={'FINISHED'}
assert len(bpy.context.scene.objects)==46
for name,(parent,count) in expected.items():
    obj=bpy.data.objects.get(name)
    assert obj is not None,name
    assert (obj.parent.name if obj.parent else None)==parent,name
    if count: assert obj.type=='MESH' and len(obj.data.polygons)==count,name
print("PASS: direct approved GLB -> native FBX -> Blender reimport; 46 nodes, 36 meshes, exact parents and triangle counts.")
print("Approved GLB SHA256:",hashlib.sha256(raw).hexdigest())
