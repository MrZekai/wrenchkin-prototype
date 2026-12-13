"""One source rig, no mesh edits. Only the parent table changes."""
from portable import *
from itertools import product
from collections import Counter
import csv
OUT=ROOT/'outputs'/'v12'/'Modular'
OUT.mkdir(exist_ok=True,parents=True)
BASE=OUT/'MOTE-01_v1.2_Modular'
GROUPS={'MOTOR_VARIANTS':['MOTOR_ECO','MOTOR_CLIMB'],
        'CARRIER_VARIANTS':['CARRIER_MAST','CARRIER_CRADLE'],
        'WHEEL_VARIANTS':['WHEELS_COMPACT','WHEELS_RIDGE']}
GATES={n for items in GROUPS.values() for n in items}
GATES.update('BATTERY_'+s+'_'+b for s in ('LEFT','RIGHT') for b in ('LIGHT','LONG'))

def assemble():
    build()
    for group,names in GROUPS.items():
        Part(group)
        for name in names:RIG[name].parent=group
    for key in CORNERS:
        mount=RIG.pop('SUSPENSION_'+key)
        assert not len(mount.v)
        for mode in LANES:
            for tag in ('LINK','GUARD'):
                part=RIG[tag+'_'+key+'_'+mode]
                assert np.allclose(mount.pivot,part.pivot)
                part.parent='WHEELS_'+mode
    order=[]
    def visit(name):
        order.append(RIG[name])
        for child in RIG.values():
            if child.parent==name:visit(child.name)
    visit(ROOTNAME)
    assert len(order)==len(RIG)==46
    assert {p.name for p in order if p.parent==ROOTNAME}=={'CHASSIS','FRONT_SENSOR','BATTERY_LEFT','BATTERY_RIGHT',*GROUPS}
    RIG.clear()
    RIG.update((p.name,p) for p in order)
    return order

def selection(parts,opts):
    enabled=set()
    for p in parts:
        if p.parent and p.parent not in enabled:continue
        if p.name not in GATES or p.variant in opts:enabled.add(p.name)
    assert enabled=={p.name for p in parts if active(p,opts)}
    return enabled

def verify_sets(parts):
    rows=[]
    for opts in product(*zip(PRIMARY,SECONDARY)):
        names=selection(parts,opts)
        mode,motor,cell,carrier=opts
        geo={n for n in names if len(RIG[n].v)}
        assert len(geo)==20 and 'CHASSIS' in geo and 'FRONT_SENSOR' in geo
        assert {n for n in geo if n.startswith('MOTOR_')}=={'MOTOR_'+motor}
        assert {n for n in geo if n.startswith('BATTERY_')}=={'BATTERY_LEFT_'+cell,'BATTERY_RIGHT_'+cell}
        assert {n for n in geo if n.startswith('CARRIER_')}=={'CARRIER_'+carrier}
        assert {n for n in names if n.startswith('CORE_SOCKET_')}=={'CORE_SOCKET_'+carrier}
        assert {n for n in geo if n.startswith(('COMPACT_','RIDGE_'))}=={mode+'_'+k for k in CORNERS}
        assert np.allclose(RIG['CORE_SOCKET_'+carrier].pivot,[0,.94 if carrier=='MAST' else .53,-.45])
        assert np.allclose(RIG['CARRIER_'+carrier].pivot,[0,.178,-.45])
        assert np.allclose(RIG['MOTOR_'+motor].pivot,[0,.04,-.76])
        for s,side in [(-1,'LEFT'),(1,'RIGHT')]:
            assert np.allclose(RIG['BATTERY_'+side+'_'+cell].pivot,[s*.405,.19,.276])
        radius,track,_=LANES[mode]
        for corner,(s,e) in CORNERS.items():
            wheel=RIG[mode+'_'+corner]
            assert np.allclose(wheel.pivot,[s*track,-.09,e*.64])
            assert abs(np.linalg.norm((wheel.v-wheel.pivot)[:,1:],axis=1).max()-radius)<1e-6
            for tag in ('LINK','GUARD'):
                k=tag+'_'+corner+'_'+mode
                assert k in geo and RIG[k].parent=='WHEELS_'+mode
                assert np.allclose(RIG[k].pivot,[s*.482,.018,e*.64])
        rows.append([*opts,1,4,1,2,1,4,4,round(radius+.09,2),round(-min(RIG[n].v[:,1].min() for n in geo),7),sum(len(RIG[n].f) for n in geo)])
    with (OUT/'Combinations.csv').open('w',newline='') as fp:
        w=csv.writer(fp)
        w.writerow('wheel motor battery carrier chassisCount wheels motors batteries carriers links guards nominalRootHeight meshRootHeight triangles'.split())
        w.writerows(rows)
    assert len(rows)==16

def save_glb(parts,path):
    glb(parts,path)
    data=path.read_bytes()
    size=struct.unpack_from('<I',data,12)[0]
    doc=json.loads(data[20:20+size])
    for n in doc['nodes']:
        p=RIG[n['name']]
        if p.name in GATES:
            n.setdefault('extras',{}).update(option=p.variant,enabledByDefault=active(p))
            if not active(p):n['scale']=[0,0,0]
    j=json.dumps(doc,separators=(',',':'),allow_nan=False).encode()
    j+=b' '*(-len(j)%4)
    body=data[20+size:]
    path.write_bytes(struct.pack('<4sIII4s',b'glTF',2,20+len(j)+len(body),len(j),b'JSON')+j+body)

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
        props.append(P('Visibility','Visibility',float(active(p))))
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

def validate_fbx(path,parts):
    data=path.read_bytes()
    assert data.startswith(b'Kaydara FBX Binary  \0\x1a\0') and struct.unpack_from('<I',data,23)[0]==7400
    def read(offset):
        end,count,length,size=struct.unpack_from('<IIIB',data,offset)
        assert offset<end<=len(data)
        pos=offset+13
        key=data[pos:pos+size].decode();pos+=size
        stop=pos+length;props=[]
        for i in range(count):
            tag=chr(data[pos]);pos+=1
            if tag in 'di':
                num,compressed,n=struct.unpack_from('<III',data,pos);pos+=12
                raw=data[pos:pos+n];pos+=n
                vals=np.frombuffer(zlib.decompress(raw) if compressed else raw,dtype='<f8' if tag=='d' else '<i4')
                assert len(vals)==num and np.isfinite(vals).all()
                props.append(vals)
            elif tag=='S':
                n=struct.unpack_from('<I',data,pos)[0];pos+=4
                props.append(data[pos:pos+n].decode());pos+=n
            else:
                fmt={'L':'<q','I':'<i','D':'<d'}[tag]
                props.append(struct.unpack_from(fmt,data,pos)[0]);pos+=struct.calcsize(fmt)
        assert pos==stop
        kids=[]
        if pos<end:
            while pos<end-13:
                child,pos=read(pos);kids.append(child)
            assert pos==end-13 and data[pos:end]==bytes(13)
        return (key,props,kids),end
    top={};pos=27
    while data[pos:pos+13]!=bytes(13):
        (k,v,c),pos=read(pos);top[k]=c
    ids={};coords={}
    for tag,values,children in top['Objects']:
        name=values[1].split(chr(0))[0]
        if tag=='Model':
            ids[values[0]]=name
            for key,_,rows in children:
                if key=='Properties70':coords[name]=np.array(rows[0][1][-3:])/100
        if tag=='Geometry':
            info={k:v[0] for k,v,_ in children}
            p=RIG[name]
            assert np.allclose(info['Vertices'].reshape(-1,3)/100,p.v-p.pivot)
            indices=info['PolygonVertexIndex'].reshape(-1,3).copy()
            indices[:,2]=-indices[:,2]-1
            assert np.array_equal(indices,p.f)
    parents={ids[v[1]]:ids.get(v[2]) for k,v,c in top['Connections'] if v[1] in ids}
    assert parents=={p.name:p.parent for p in parts}
    for p in parts:
        assert np.allclose(coords[p.name],p.pivot-(RIG[p.parent].pivot if p.parent else ZERO))
    print(path.name,'FBX hierarchy, transforms, vertices and indices OK')

def validate_glb(path,parts):
    data=path.read_bytes();n=struct.unpack_from('<I',data,12)[0]
    doc=json.loads(data[20:20+n])
    assert len(doc['scenes'][0]['nodes'])==1 and doc['nodes'][0]['name']=='MOTE01_ROOT'
    assert len(doc['nodes'])==len(parts)
    def visit(i,parent,origin):
        obj=doc['nodes'][i];p=RIG[obj['name']]
        assert p.parent==parent
        at=origin+obj.get('translation',[0,0,0])
        assert np.allclose(at,p.pivot)
        if 'mesh' in obj:
            for pr in doc['meshes'][obj['mesh']]['primitives']:
                assert {'NORMAL','TEXCOORD_0','POSITION'}<=set(pr['attributes'])
        return [p.name]+[s for k in obj.get('children',[]) for s in visit(k,p.name,at)]
    assert sorted(visit(0,None,ZERO))==sorted(p.name for p in parts)
    print(path.name,'GLB hierarchy, pivots, UV and normal attributes OK')

def produce():
    parts=assemble()
    verify_sets(parts)
    a=Path(str(BASE)+'.fbx');b=Path(str(BASE)+'.glb')
    fbx(parts,a);save_glb(parts,b)
    validate_fbx(a,parts);validate_glb(b,parts)
    return parts

if __name__=='__main__':produce()
