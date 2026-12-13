"""Standalone interchange fallback. Blender remains the authoritative studio exporter."""
from running_gear import *
import struct,json,zlib
from itertools import count
OUT=ROOT/'outputs'/'v12'
OUT.mkdir(exist_ok=True,parents=True)
PAL=[((np.array(list(bytes.fromhex(c)))/255.)**2.2).tolist() for c in colors.values()]
METAL=[.42,.09,.78,.01,.04,.22,.46,.24]
ROUGH=[.32,.26,.23,.69,.19,.3,.085,.29]
def corners(p,idx):
    tri=p.v[p.f[idx]]-p.pivot
    a,b,c=tri.transpose(1,0,2)
    norm=np.cross(b-a,c-a)
    norm/=np.linalg.norm(norm,axis=1)[:,None]
    uv=np.empty((len(tri),3,2))
    axis=np.abs(norm).argmax(1)
    for i in range(3):uv[axis==i]=tri[axis==i][:,:,[j for j in range(3) if j!=i]]
    return tri.reshape(-1,3),np.repeat(norm.round(6),3,axis=0),uv.reshape(-1,2)
def glb(parts,path):
    buf=bytearray()
    doc=dict(asset=dict(version='2.0',generator='Wrenchkin 1.2 portable'),scene=0,
        scenes=[dict(nodes=[0])],nodes=[],meshes=[],accessors=[],bufferViews=[],materials=[])
    def add(data,indices=False):
        while len(buf)%4:buf.append(0)
        i=len(doc['accessors'])
        data=np.asarray(data,dtype='<u2' if indices else '<f4')
        doc['bufferViews'].append(dict(buffer=0,byteOffset=len(buf),byteLength=data.nbytes,target=34963 if indices else 34962))
        doc['accessors'].append(dict(bufferView=i,componentType=5123 if indices else 5126,count=len(data),
            type='SCALAR' if indices else 'VEC'+str(data.shape[1]),min=np.atleast_1d(data.min(0)).tolist(),max=np.atleast_1d(data.max(0)).tolist()))
        buf.extend(data.tobytes())
        return i
    for i,name in enumerate(colors):
        doc['materials'].append(dict(name=name,pbrMetallicRoughness=dict(baseColorFactor=PAL[i]+[1],
            metallicFactor=METAL[i],roughnessFactor=ROUGH[i]),emissiveFactor=PAL[i] if i==L else [0,0,0]))
    for i,p in enumerate(parts):
        node=dict(name=p.name,translation=(p.pivot-(RIG[p.parent].pivot if p.parent else ZERO)).tolist())
        kids=[j for j,q in enumerate(parts) if q.parent==p.name]
        if kids:node['children']=kids
        if p.meta:node['extras']=p.meta
        doc['nodes'].append(node)
        if not len(p.v):continue
        node['mesh']=len(doc['meshes'])
        prim=[]
        for mat in np.unique(p.m):
            packed,inv=np.unique(np.column_stack(corners(p,p.m==mat)),axis=0,return_inverse=True)
            assert len(packed)<65536
            prim.append(dict(attributes=dict(POSITION=add(packed[:,:3]),NORMAL=add(packed[:,3:6]),TEXCOORD_0=add(packed[:,6:])),indices=add(inv.reshape(-1),True),material=int(mat),mode=4))
        doc['meshes'].append(dict(name=p.name,primitives=prim))
    while len(buf)%4:buf.append(0)
    doc['buffers']=[dict(byteLength=len(buf))]
    j=json.dumps(doc,separators=(',',':'),allow_nan=False).encode()
    j+=b' '*(-len(j)%4)
    path.write_bytes(struct.pack('<4sIII4s',b'glTF',2,28+len(j)+len(buf),len(j),b'JSON')+j+struct.pack('<I4s',len(buf),b'BIN\0')+buf)

def fbx(parts,path):
    # FBX 7.4 binary, Y-up centimetres. Child offsets and mesh vertices are local.
    def prop(x):
        if isinstance(x,str):
            s=x.encode();return b'S'+struct.pack('<I',len(s))+s
        if isinstance(x,np.ndarray):
            isint=x.dtype.kind in 'iu';raw=x.astype('<i4' if isint else '<f8').tobytes()
            data=zlib.compress(raw)
            return (b'i' if isint else b'd')+struct.pack('<III',x.size,1,len(data))+data
        if isinstance(x,np.int64):return b'L'+struct.pack('<q',x)
        if isinstance(x,int):return b'I'+struct.pack('<i',x)
        return b'D'+struct.pack('<d',x)
    def N(name,*items,kids=None):return name.encode(),items,kids
    out=bytearray(b'Kaydara FBX Binary  \x00\x1a\x00'+struct.pack('<I',7400))
    def emit(node):
        name,items,kids=node
        props=b''.join(map(prop,items));start=len(out)
        out.extend(struct.pack('<IIIB',0,len(items),len(props),len(name))+name+props)
        if kids is not None:
            for child in kids:emit(child)
            out.extend(bytes(13))
        struct.pack_into('<I',out,start,len(out))
    def P(name,kind,*vals):return N('P',name,kind,'','A' if kind.startswith('Lcl') else '',*vals)
    emit(N('FBXHeaderExtension',kids=[N('FBXHeaderVersion',1003),N('FBXVersion',7400),N('Creator','Wrenchkin')]))
    axes={'UpAxis':1,'UpAxisSign':1,'FrontAxis':2,'FrontAxisSign':-1,'CoordAxis':0,'CoordAxisSign':1}
    emit(N('GlobalSettings',kids=[N('Version',1000),N('Properties70',kids=[P(k,'int',v) for k,v in axes.items()]+[P('UnitScaleFactor','double',1.)])]))
    objs=[];links=[]
    def link(a,b):links.append(N('C','OO',np.int64(a),np.int64(b)))
    def label(name,kind):return name+'\x00\x01'+kind
    models={p.name:np.int64(1000+i) for i,p in enumerate(parts)}
    for i,name in enumerate(colors):
        objs.append(N('Material',np.int64(3000+i),label(name,'Material'),'',
            kids=[N('Version',102),N('ShadingModel','phong'),N('MultiLayer',0),
            N('Properties70',kids=[P('DiffuseColor','Color',*PAL[i]),P('EmissiveColor','Color',*(PAL[i] if i==L else [0.,0.,0.])),P('Shininess','double',100*(1-ROUGH[i]))])]))
    for i,p in enumerate(parts):
        mid=models[p.name];gid=np.int64(2000+i)
        loc=(p.pivot-(RIG[p.parent].pivot if p.parent else ZERO))*100
        props=[P('Lcl Translation','Lcl Translation',*loc),P('Lcl Rotation','Lcl Rotation',0.,0.,0.),P('Lcl Scaling','Lcl Scaling',1.,1.,1.)]
        objs.append(N('Model',mid,label(p.name,'Model'),'Mesh' if len(p.v) else 'Null',kids=[N('Version',232),N('Properties70',kids=props),N('Culling','CullingOff')]))
        link(mid,models.get(p.parent,0))
        if not len(p.v):continue
        indices=p.f.copy();indices[:,2]=-indices[:,2]-1
        _,normal,uv=corners(p,slice(None))
        slots,ids=np.unique(p.m,return_inverse=True)
        for mat in slots:link(3000+int(mat),mid)
        layers=[];decl=[]
        for typ,attr,data,mode,ref in [('Normal','Normals',normal,'ByPolygonVertex','Direct'),('UV','UV',uv,'ByPolygonVertex','Direct'),('Material','Materials',ids,'ByPolygon','IndexToDirect')]:
            key='LayerElement'+typ
            layers.append(N(key,0,kids=[N('Version',101),N('Name','SurfaceUV' if typ=='UV' else ''),N('MappingInformationType',mode),N('ReferenceInformationType',ref),N(attr,data)]))
            decl.append(N('LayerElement',kids=[N('Type',key),N('TypedIndex',0)]))
        objs.append(N('Geometry',gid,label(p.name,'Geometry'),'Mesh',kids=[N('GeometryVersion',124),N('Vertices',(p.v-p.pivot)*100),N('PolygonVertexIndex',indices)]+layers+[N('Layer',0,kids=[N('Version',100)]+decl)]))
        link(gid,mid)
    emit(N('Definitions',kids=[N('Version',100),N('Count',len(objs))]+[N('ObjectType',k,kids=[N('Count',sum(o[0]==k.encode() for o in objs))]) for k in ('Geometry','Model','Material')]))
    emit(N('Objects',kids=objs));emit(N('Connections',kids=links));out.extend(bytes(13))
    out.extend(bytes.fromhex('fabcab09d0c8d466b176fb831cf7267e'))
    out.extend(bytes(16-len(out)%16));out.extend(struct.pack('<II',0,7400));out.extend(bytes(120))
    out.extend(bytes.fromhex('f85a8c6adef5d97eece90ce3758f290b'))
    path.write_bytes(out)
if __name__=='__main__':
    build()
    for options,suffix in [(PRIMARY,''),(SECONDARY,'_Compact')]:
        parts=[p for p in RIG.values() if active(p,options)]
        for extension,writer in [('glb',glb),('fbx',fbx)]:
            dest=OUT/('MOTE-01_v1.2'+suffix+'.'+extension)
            writer(parts,dest)
            print(dest.name,dest.stat().st_size)
