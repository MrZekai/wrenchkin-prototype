"""Build the editable master, interchangeable assemblies and Cycles product photographs."""
import sys,os,math
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from running_gear import *
import bpy
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

OUT=ROOT/'outputs'/'v12'/'Studio'
OUT.mkdir(exist_ok=True,parents=True)
base=str(OUT/'MOTE-01_v1.2')
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC'
sc.unit_settings.scale_length=1
sc.render.engine='CYCLES'
sc.cycles.samples=18
sc.cycles.max_bounces=4
sc.cycles.use_denoising=True
sc.cycles.use_adaptive_sampling=True
sc.cycles.adaptive_threshold=.055
sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG'
sc.render.image_settings.color_mode='RGB'
sc.render.film_transparent=False
sc.view_settings.view_transform='AgX'
sc.world=bpy.data.worlds.new('Slate studio')
sc.world.color=(.23,.29,.39)

def xyz(p):return Vector((float(p[0]),-float(p[2]),float(p[1])))
def mat(name,rgb,metal,rough):
    material=bpy.data.materials.new(name)
    material.use_nodes=True
    node=material.node_tree.nodes.get('Principled BSDF')
    rgba=[(x/255)**2.2 for x in bytes.fromhex(rgb)]+[1]
    material.diffuse_color=rgba
    node.inputs['Base Color'].default_value=rgba
    node.inputs['Metallic'].default_value=metal
    node.inputs['Roughness'].default_value=rough
    if name=='Cyan':
        node.inputs['Emission Color'].default_value=rgba
        node.inputs['Emission Strength'].default_value=2.7
    if name=='Glass':
        node.inputs['Coat Weight'].default_value=.82
        node.inputs['Coat Roughness'].default_value=.075
    return material

materials=[mat(name,rgb,[.42,.09,.78,.01,.04,.22,.46,.24][i],[.32,.26,.23,.69,.19,.3,.085,.29][i]) for i,(name,rgb) in enumerate(colors.items())]
collections={}
def collection(name):
    if name not in collections:
        c=bpy.data.collections.new(name);sc.collection.children.link(c);collections[name]=c
    return collections[name]
objects={}
def mesh_for(p):
    data=bpy.data.meshes.new(p.name)
    vertices=(p.v-p.pivot)[:,[0,2,1]]*[1,-1,1]
    data.from_pydata(vertices.tolist(),[],p.f.tolist())
    slots,indices=np.unique(p.m,return_inverse=True)
    for i in slots:data.materials.append(materials[i])
    data.polygons.foreach_set('material_index',indices.astype(np.int32).ravel())
    data.update()
    # Local planar UVs per dominant face axis for tileable materials.
    layer=data.uv_layers.new(name='SurfaceUV')
    tri=vertices[p.f]
    axis=np.abs(np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])).argmax(axis=1)
    uv=np.empty((len(tri),3,2),dtype=np.float32)
    for i in range(3):uv[axis==i]=tri[axis==i][:,:,[j for j in range(3) if j!=i]]
    layer.data.foreach_set('uv',uv.ravel())
    data.update()
    return data

build()
for name,p in RIG.items():
    obj=bpy.data.objects.new(name,mesh_for(p) if len(p.v) else None)
    collection(p.variant or '00 | MOTE-01').objects.link(obj)
    objects[name]=obj
    if p.parent:
        obj.parent=objects[p.parent]
        obj.location=xyz(p.pivot-RIG[p.parent].pivot)
    if not obj.data:obj.empty_display_size=.065
    if p.variant:obj['option']=p.variant
    for key,value in p.meta.items():obj[key]=value
    if name.startswith('CORE_SOCKET'):obj.empty_display_type='SPHERE'
objects[ROOTNAME]['front']='Unity +Z / Blender -Y'
objects[ROOTNAME]['swap']='Toggle matching option collections in the Outliner for viewport and render.'
bpy.context.view_layer.update()
def choose(options):
    for name,c in collections.items():
        disabled=name in PRIMARY+SECONDARY and name not in options
        c.hide_viewport=disabled;c.hide_render=disabled
    bpy.context.view_layer.update()

def export(options,path):
    choose(options)
    bpy.ops.object.select_all(action='DESELECT')
    for n,obj in objects.items():
        if active(RIG[n],options):obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[ROOTNAME]
    bpy.ops.export_scene.gltf(filepath=path+'.glb',export_format='GLB',use_selection=True,export_yup=True,export_extras=True,export_texcoords=True)
    bpy.ops.export_scene.fbx(filepath=path+'.fbx',use_selection=True,object_types={'EMPTY','MESH'},axis_up='Y',axis_forward='-Z',apply_unit_scale=True,use_custom_props=True,bake_anim=False,add_leaf_bones=False)
    bpy.ops.object.select_all(action='DESELECT')
export(SECONDARY,base+'_Compact')
export(PRIMARY,base)

def stage(obj):
    for c in list(obj.users_collection):c.objects.unlink(obj)
    collection('Studio').objects.link(obj)
    return obj
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.55))
floor=stage(bpy.context.object)
floor.name='Slate floor'
floor.data.materials.append(mat('Slate','425464',.08,.46))
bpy.ops.object.camera_add()
cam=stage(bpy.context.object);sc.camera=cam
cam.data.lens=74
cam.data.clip_start=.01
cam.data.clip_end=160
def aim(o,target):o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
for label,pos,energy,rgb,size,ratio in [
    ('Softbox',(-3.2,-4.1,5),820,(1,.91,.77),4.4,.75),
    ('Cool fill',(4.2,-2.8,2.1),410,(.59,.78,1),3.7,.32),
    ('Crown',(1.2,3.8,4.4),1100,(.72,.87,1),3,.62),
    ('Warm edge',(-3,2.3,1.7),370,(1,.54,.24),2,.35),
    ('Optic strip',(.1,-3,1.2),85,(.84,.93,1),1.6,.18)]:
    bpy.ops.object.light_add(type='AREA',location=pos)
    o=stage(bpy.context.object);o.name=label
    o.data.shape='RECTANGLE';o.data.energy=energy;o.data.color=rgb;o.data.size=size;o.data.size_y=size*ratio
    aim(o,(0,0,.03))

def position(tag,eye,size,orthographic=False,only=None,split=False):
    sc.render.resolution_x,sc.render.resolution_y=size
    points=[]
    for n,o in objects.items():
        p=RIG[n]
        if o.type!='MESH':continue
        show=active(p,PRIMARY) if only is None else p.variant==only
        if only in LANES:show=n==only+'_FR'
        if only in ('LIGHT','LONG'):show=show and 'RIGHT' in n
        o.hide_render=not show
        o.location=xyz(p.pivot-RIG[p.parent].pivot+(explode(p) if split else ZERO))
        if show:points.append(p.v+(explode(p) if split else ZERO))
    pts=np.vstack(points)
    floor.hide_render=split
    floor.location.z=pts[:,1].min()-.002
    center=xyz((pts.min(0)+pts.max(0))/2)
    if orthographic and abs(eye[2])<.001:floor.hide_render=True
    cam.data.type='ORTHO' if orthographic else 'PERSP'
    cam.location=center+Vector(eye).normalized()*7
    aim(cam,center)
    bpy.context.view_layer.update()
    # Frame the actual projected vertices, including separated hardware.
    rot=np.asarray(cam.rotation_euler.to_matrix())
    local=(pts[:,[0,2,1]]*[1,-1,1]-np.asarray(center))@rot
    extent=np.maximum(abs(local[:,0]),abs(local[:,1])*size[0]/size[1])
    if orthographic:
        pair_frame={'RIDGE':1.49,'COMPACT':1.49,'CLIMB':1.23,'ECO':1.23,
                    'LIGHT':1.21,'LONG':1.21,'MAST':1.77,'CRADLE':1.77}
        cam.data.ortho_scale=max(2*extent.max()/.826,pair_frame.get(only,0))
    else:
        dist=np.max(local[:,2]+extent/(math.tan(cam.data.angle_x/2)*.838))
        cam.location=center+Vector(eye).normalized()*float(dist)
    bpy.context.view_layer.update()
    sc.render.filepath=str(OUT/(tag+'.png'))

position('Hero',(3.7,-6.5,2.85),(2400,1800))
bpy.ops.object.select_all(action='DESELECT')
objects[ROOTNAME].select_set(True)
bpy.context.view_layer.objects.active=objects[ROOTNAME]
sc.render.filepath='//Hero.png'
bpy.ops.wm.save_as_mainfile(filepath=base+'.blend',compress=True)
if '--render' in sys.argv:
    bpy.ops.render.render(write_still=True)
    sc.cycles.samples=10
    for tag,direction in [('Front',(0,-1,0)),('Side',(1,0,0)),('Rear',(0,1,0)),('ThreeQuarter',(-4.6,-5,3.6)),('Assembly',(3.45,-7,3.75))]:
        split=tag=='Assembly'
        position(tag,direction,(1800,1350),tag!='ThreeQuarter',split=split)
        bpy.ops.render.render(write_still=True)
    for option in PRIMARY+SECONDARY:
        choose([option])
        direction=(5,-3,2.1) if option in LANES else (4,5,3.2) if option in ('CLIMB','ECO') else (3.4,-5,3.6)
        position(option,direction,(1080,900),True,only=option)
        bpy.ops.render.render(write_still=True)
    # Pairs are composed exclusively of the saved Cycles views.
    for left,right in zip(SECONDARY,PRIMARY):
        pair=bpy.data.images.new(left+' vs '+right,width=2160,height=900,alpha=False)
        views=[]
        for label in (left,right):
            image=bpy.data.images.load(str(OUT/(label+'.png')),check_existing=False)
            arr=np.empty(1080*900*4,dtype=np.float32)
            image.pixels.foreach_get(arr)
            views.append(arr.reshape(900,1080,4))
            bpy.data.images.remove(image)
        pair.pixels.foreach_set(np.concatenate(views,axis=1).ravel())
        pair.filepath_raw=str(OUT/(left+'_vs_'+right+'.png'))
        pair.file_format='PNG'
        pair.save()
        bpy.data.images.remove(pair)
bpy.ops.wm.open_mainfile(filepath=base+'.blend')
assert all(n in bpy.data.objects for n in RIG)
print('Reopened',len(RIG),'nodes')
for options,path in [(PRIMARY,base),(SECONDARY,base+'_Compact')]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path+'.fbx',use_anim=False)
    assert all(n in bpy.data.objects for n,p in RIG.items() if active(p,options))
    print('FBX verified',path)
