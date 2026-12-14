"""
WRENCHKIN — MOTE-01 v1.0 asset-prep pipeline
Run from repository root:
  blender --background --python Tools/Blender/build_mote01.py

Outputs beside the OBJ:
  MOTE-01_Studio.blend
  MOTE-01_Studio_Preview.png
  MOTE-01_v1.glb
  MOTE-01_v1.fbx

Requires Blender 4.x. This script does not alter the source OBJ/MTL.
"""
import bpy
import math
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
ASSET_DIR = ROOT / "Assets" / "Wrenchkin" / "Art" / "MOTE-01"
OBJ_PATH = ASSET_DIR / "MOTE-01_v1.obj"
BLEND_PATH = ASSET_DIR / "MOTE-01_Studio.blend"
PREVIEW_PATH = ASSET_DIR / "MOTE-01_Studio_Preview.png"
GLB_PATH = ASSET_DIR / "MOTE-01_v1.glb"
FBX_PATH = ASSET_DIR / "MOTE-01_v1.fbx"

if not OBJ_PATH.exists():
    raise FileNotFoundError(f"OBJ not found: {OBJ_PATH}")

# Start from a clean scene.
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.materials, bpy.data.cameras, bpy.data.lights):
    for block in list(datablocks):
        if block.users == 0:
            datablocks.remove(block)

scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.unit_settings.scale_length = 1.0

# Import OBJ while retaining its named object groups.
before = set(bpy.data.objects)
if hasattr(bpy.ops.wm, "obj_import"):
    bpy.ops.wm.obj_import(filepath=str(OBJ_PATH), forward_axis="NEGATIVE_Z", up_axis="Y")
else:
    bpy.ops.import_scene.obj(filepath=str(OBJ_PATH), axis_forward="-Z", axis_up="Y", use_split_objects=True)
imported = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
if not imported:
    raise RuntimeError("OBJ import produced no mesh objects.")

# Collections keep the asset separate from the presentation scene.
def get_collection(name):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        scene.collection.children.link(col)
    return col

robot_col = get_collection("MOTE-01 | ROBOT ASSEMBLY")
stage_col = get_collection("STUDIO | PREVIEW ONLY")
socket_col = get_collection("MOTE-01 | MODULE SOCKETS")

for obj in imported:
    for old_col in list(obj.users_collection):
        old_col.objects.unlink(obj)
    robot_col.objects.link(obj)

# Rebuild imported MTL materials as mobile-friendly Principled materials.
palette = {
    "Graphite": ((0.035, 0.060, 0.085, 1), 0.78, 0.28, None),
    "Ceramic":  ((0.72, 0.77, 0.70, 1), 0.12, 0.32, None),
    "Steel":    ((0.25, 0.36, 0.45, 1), 0.88, 0.24, None),
    "Rubber":   ((0.018, 0.025, 0.032, 1), 0.02, 0.72, None),
    "Cyan":     ((0.025, 0.62, 0.53, 1), 0.35, 0.22, (0.015, 0.45, 0.34, 1)),
    "Amber":    ((0.95, 0.31, 0.035, 1), 0.42, 0.27, (0.45, 0.09, 0.008, 1)),
    "Black":    ((0.008, 0.012, 0.018, 1), 0.35, 0.32, None),
    "Glass":    ((0.025, 0.15, 0.19, 1), 0.58, 0.12, (0.005, 0.045, 0.06, 1)),
}
def principled_material(name, color, metallic, roughness, emission):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.diffuse_color = color
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = color
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission:
            if "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = emission
            elif "Emission" in bsdf.inputs:
                bsdf.inputs["Emission"].default_value = emission
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = 0.65
    return mat

materials = {}
for name, values in palette.items():
    materials[name] = principled_material(name, *values)

for obj in imported:
    for i, slot in enumerate(obj.material_slots):
        name = slot.material.name.split(".")[0] if slot.material else ""
        if name in materials:
            slot.material = materials[name]
    # Validate mesh data and recalculate consistent outward normals.
    obj.data.validate(verbose=True, clean_customdata=False)
    obj.data.update()
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    try:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.object.mode_set(mode="OBJECT")
    except Exception:
        if obj.mode != "OBJECT":
            bpy.ops.object.mode_set(mode="OBJECT")
    obj.select_set(False)

# Give wheel meshes a useful rotation pivot at their geometric centre.
for obj in imported:
    if "Wheel_" in obj.name:
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        bpy.ops.object.origin_set(type="ORIGIN_GEOMETRY", center="BOUNDS")
        obj.select_set(False)

# A single root controls the complete robot; module meshes remain separate children.
root = bpy.data.objects.new("MOTE-01_ROOT", None)
robot_col.objects.link(root)
root.empty_display_type = "CIRCLE"
root.empty_display_size = 0.22
for obj in imported:
    world = obj.matrix_world.copy()
    obj.parent = root
    obj.matrix_world = world

# Socket markers define intended replaceable module locations.
def make_socket(name, location, display="ARROWS", size=0.16):
    empty = bpy.data.objects.new(name, None)
    socket_col.objects.link(empty)
    empty.location = location
    empty.empty_display_type = display
    empty.empty_display_size = size
    empty.parent = root
    empty.hide_render = True
    return empty

for side, x in (("L", -0.405), ("R", 0.405)):
    make_socket(f"SOCKET_BATTERY_{side}", (x, 0.99, -0.10))
make_socket("SOCKET_DRIVE_MOTOR", (0, 1.00, 0.57))
make_socket("SOCKET_RECOVERY_CRADLE", (0, 1.16, 0.78))
for side, x in (("L", -0.72), ("R", 0.72)):
    for end, z in (("FRONT", -0.56), ("REAR", 0.56)):
        make_socket(f"SOCKET_WHEEL_{end}_{side}", (x, 0.35, z), "CIRCLE", 0.11)

# Preview-only stage materials and objects.
stage_mat = principled_material("Studio_Floor", (0.018, 0.028, 0.043, 1), 0.22, 0.42, None)
bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, 0))
floor = bpy.context.object
floor.name = "PREVIEW_ONLY_GROUND"
floor.rotation_euler[0] = math.radians(90)
floor.data.materials.append(stage_mat)
for old_col in list(floor.users_collection):
    old_col.objects.unlink(floor)
stage_col.objects.link(floor)

# Camera and studio lighting, with Y as world up.
def aim(obj, point):
    obj.rotation_euler = (Vector(point) - obj.location).to_track_quat("-Z", "Y").to_euler()

bpy.ops.object.camera_add(location=(3.35, 2.45, -4.25))
camera = bpy.context.object
camera.name = "PREVIEW_ONLY_CAMERA"
camera.data.lens = 55
aim(camera, (0, 0.83, 0.02))
scene.camera = camera
for old_col in list(camera.users_collection):
    old_col.objects.unlink(camera)
stage_col.objects.link(camera)

def area_light(name, location, energy, color, size, target=(0, 0.8, 0)):
    data = bpy.data.lights.new(name, "AREA")
    data.energy = energy
    data.color = color
    data.shape = "DISK"
    data.size = size
    obj = bpy.data.objects.new(name, data)
    stage_col.objects.link(obj)
    obj.location = location
    aim(obj, target)
    return obj

area_light("PREVIEW_KEY", (2.8, 4.1, -3.2), 850, (0.78, 0.88, 1.0), 4.0)
area_light("PREVIEW_FILL", (-3.5, 2.3, -1.2), 500, (0.32, 0.75, 1.0), 3.2)
area_light("PREVIEW_RIM", (0.8, 3.4, 3.0), 1050, (1.0, 0.43, 0.16), 2.8)

world = bpy.data.worlds.new("WRENCHKIN_STUDIO_WORLD") if not bpy.data.worlds else bpy.data.worlds[0]
scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.018, 0.027, 0.045, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.35

# Render configuration.
engines = {item.identifier for item in scene.render.bl_rna.properties["engine"].enum_items}
scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
scene.render.resolution_x = 1440
scene.render.resolution_y = 1080
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.render.film_transparent = False
scene.view_settings.view_transform = "AgX"
scene.render.filepath = str(PREVIEW_PATH)

# Hide studio objects from the asset export, but keep them visible for rendering.
# Export only the robot root and its descendants.
bpy.ops.object.select_all(action="DESELECT")
root.select_set(True)
for child in root.children_recursive:
    child.select_set(True)

# Export editable game asset formats before rendering the studio preview.
bpy.ops.export_scene.gltf(filepath=str(GLB_PATH), export_format="GLB", use_selection=True, export_apply=True)
bpy.ops.export_scene.fbx(filepath=str(FBX_PATH), use_selection=True, object_types={"MESH", "EMPTY"},
                         axis_forward="-Z", axis_up="Y", apply_unit_scale=True, add_leaf_bones=False)

# Save the scene with robot selected and studio camera ready.
bpy.ops.object.select_all(action="DESELECT")
root.select_set(True)
bpy.context.view_layer.objects.active = root
bpy.ops.wm.save_as_mainfile(filepath=str(BLEND_PATH))
bpy.ops.render.render(write_still=True)

print("MOTE-01 asset preparation finished.")
print(f"Robot meshes: {len(imported)}")
print(f"Blend: {BLEND_PATH}")
print(f"Preview: {PREVIEW_PATH}")
print(f"GLB: {GLB_PATH}")
print(f"FBX: {FBX_PATH}")
