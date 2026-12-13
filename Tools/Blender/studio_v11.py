"""Run in Blender 4.x or bpy 4.3. Source and v1 prep pipeline remain intact."""
from pathlib import Path
import sys
import bpy,bmesh,numpy as np
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).parent))
from mote_refine import ROOT,read,refine,colors
out=ROOT/'outputs'
out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
v,f,m,g,names=refine(*read())
v[:,1]-=v[:,1].min()
# Map the OBJ negative-Z nose to Blender negative Y, keeping a right handed frame.
v=np.column_stack([-v[:,0],v[:,2],v[:,1]])
materials=[]
for i,(name,code) in enumerate(colors.items()):
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    p=mat.node_tree.nodes.get('Principled BSDF')
    rgba=[(x/255)**2.2 for x in bytes.fromhex(code)]+[1]
    mat.diffuse_color=rgba
    p.inputs['Base Color'].default_value=rgba
    p.inputs['Metallic'].default_value=[.45,.05,.79,0,.1,.18,.55,.22][i]
    p.inputs['Roughness'].default_value=[.32,.29,.26,.68,.22,.38,.12,.33][i]
    if name=='Cyan':
        p.inputs['Emission Color'].default_value=rgba
        p.inputs['Emission Strength'].default_value=2.3
    materials.append(mat)
robot=bpy.data.collections.new('MOTE-01 | revision 1.1')
scene.collection.children.link(robot)
for i,name in enumerate(names):
    ids,faces=np.unique(f[g==i],return_inverse=True)
    pts=v[ids]
    center=(pts.min(0)+pts.max(0))/2
    if 'Wheel' in name: center[0]=np.sign(center[0])*.72
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata((pts-center).tolist(),[],faces.reshape(-1,3).tolist())
    for mat in materials:mesh.materials.append(mat)
    mesh.polygons.foreach_set('material_index',m[g==i].astype(np.int32))
    mesh.update()
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    obj=bpy.data.objects.new(name,mesh)
    robot.objects.link(obj)
    obj.location=center
    obj.select_set(True)
bpy.context.view_layer.objects.active=robot.objects[0]
bpy.context.view_layer.update()
base=str(out/'MOTE-01_v11')
bpy.ops.export_scene.fbx(filepath=base+'.fbx',use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False,add_leaf_bones=False)
bpy.ops.export_scene.gltf(filepath=base+'.glb',export_format='GLB',use_selection=True,export_yup=True)
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.002))
floor=bpy.context.object
floor.name='Studio floor'
floor.data.materials.append(materials[0])
def aim(o):
    o.rotation_euler=(Vector((0,0,.73))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(-3.55,-5.8,2.72))
cam=bpy.context.object
cam.data.lens=82
aim(cam)
scene.camera=cam
for name,pos,power,color,size in [('Key',(3,-4,5),725,(1,.9,.78),4),('Fill',(-4,-2,3),455,(.63,.8,1),3),('Edge',(-1,3,4),950,(.82,.94,1),2.5)]:
    bpy.ops.object.light_add(type='AREA',location=pos)
    light=bpy.context.object
    light.name=name; light.data.energy=power; light.data.color=color; light.data.size=size
    aim(light)
scene.world=bpy.data.worlds.new('Studio ambient')
scene.world.color=(.22,.25,.3)
scene.render.engine='CYCLES'
scene.cycles.samples=32
scene.cycles.use_denoising=True
scene.render.resolution_x=2000
scene.render.resolution_y=1600
scene.render.resolution_percentage=100
scene.render.filepath='//MOTE-01_Cycles.png'
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active=robot.objects[0]
robot.objects[0].select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=base+'.blend',compress=True)
bpy.ops.wm.open_mainfile(filepath=base+'.blend')
assert all(bpy.data.objects.get(n) is not None for n in names)
print('Verified Blender reopen:',len(names),'assemblies')
if '--render' in sys.argv:
    bpy.ops.render.render(write_still=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=base+'.fbx',use_anim=False)
assert {o.name for o in bpy.data.objects if o.type=='MESH'}==set(names)
print('Verified FBX round trip:',len(names),'assemblies')
