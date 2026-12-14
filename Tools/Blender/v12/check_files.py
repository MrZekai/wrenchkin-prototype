"""Structural validation of portable exports; does not launch Unity or Blender."""
import json,struct,zlib
import numpy as np
from portable import OUT,build,PRIMARY,SECONDARY,RIG,active,ZERO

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

build()
for opts,suffix in [(PRIMARY,''),(SECONDARY,'_Compact')]:
    parts=[p for p in RIG.values() if active(p,opts)]
    for ext,fn in [('fbx',validate_fbx),('glb',validate_glb)]:
        fn(OUT/('MOTE-01_v1.2'+suffix+'.'+ext),parts)
