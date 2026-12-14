"""Portable GLB preview from the same revision, independent of Blender."""
import json,struct
from collections import defaultdict
import numpy as np
from mote_refine import ROOT,refine,read,colors

def oriented(v,f):
    edges=defaultdict(list)
    for i,(a,b,c) in enumerate(f):
        for x,y in ((a,b),(b,c),(c,a)):edges[min(x,y),max(x,y)].append((i,x<y))
    links=defaultdict(list)
    for pair in edges.values():
        if len(pair)!=2:continue
        (a,d),(b,e)=pair
        links[a].append((b,d==e));links[b].append((a,d==e))
    flip={}
    for i in range(len(f)):
        if i in flip:continue
        flip[i]=False; group=[i]
        for j in group:
            for k,rev in links[j]:
                if k not in flip:
                    flip[k]=flip[j]^rev
                    group.append(k)
        ids=np.asarray(group)
        batch=f[ids].copy()
        swap=[flip[k] for k in group]
        batch[swap]=batch[swap,::-1]
        a,b,c=v[batch].transpose(1,0,2)
        volume=(a*np.cross(b,c)).sum()
        f[ids]=batch[:,::-1] if volume<0 else batch
    return f

def export():
    v,f,m,g,names=refine(*read())
    v[:,1]-=v[:,1].min()
    v[:,[0,2]]*=-1
    f=oriented(v,f)
    buf=bytearray()
    doc=dict(asset=dict(version='2.0',generator='Wrenchkin MOTE-01 1.1 preview'),scene=0,
        scenes=[dict(nodes=list(range(len(names))))],nodes=[],meshes=[],accessors=[],bufferViews=[],materials=[])
    def add(data,indices=False):
        while len(buf)%4:buf.append(0)
        i=len(doc['accessors'])
        data=np.asarray(data,dtype='<u2' if indices else '<f4')
        doc['bufferViews'].append(dict(buffer=0,byteOffset=len(buf),byteLength=data.nbytes,target=34963 if indices else 34962))
        doc['accessors'].append(dict(bufferView=i,componentType=5123 if indices else 5126,count=len(data),
            type='SCALAR' if indices else 'VEC3',min=np.atleast_1d(data.min(0)).tolist(),max=np.atleast_1d(data.max(0)).tolist()))
        buf.extend(data.tobytes())
        return i
    for i,(name,code) in enumerate(colors.items()):
        rgb=[(x/255)**2.2 for x in bytes.fromhex(code)]
        doc['materials'].append(dict(name=name,pbrMetallicRoughness=dict(baseColorFactor=rgb+[1],
            metallicFactor=[.45,.05,.79,0,.1,.18,.55,.22][i],roughnessFactor=[.32,.29,.26,.68,.22,.38,.12,.33][i]),
            emissiveFactor=rgb if name=='Cyan' else [0,0,0]))
    for i,name in enumerate(names):
        p=v[f[g==i].ravel()]
        pivot=(p.max(0)+p.min(0))/2
        if 'Wheel' in name:pivot[0]=np.sign(pivot[0])*.72
        doc['nodes'].append(dict(name=name,mesh=i,translation=pivot.tolist()))
        prim=[]
        for mat in np.unique(m[g==i]):
            pts=v[f[(g==i)&(m==mat)]]-pivot
            a,b,c=pts.transpose(1,0,2)
            norm=np.cross(b-a,c-a)
            norm/=np.linalg.norm(norm,axis=1)[:,None]
            packed,inv=np.unique(np.column_stack([pts.reshape(-1,3),np.repeat(norm.round(6),3,axis=0)]),axis=0,return_inverse=True)
            assert len(packed)<65536
            prim.append(dict(attributes=dict(POSITION=add(packed[:,:3]),NORMAL=add(packed[:,3:])),indices=add(inv.reshape(-1),True),material=int(mat),mode=4))
        doc['meshes'].append(dict(name=name,primitives=prim))
    while len(buf)%4:buf.append(0)
    doc['buffers']=[dict(byteLength=len(buf))]
    j=json.dumps(doc,separators=(',',':'),allow_nan=False).encode()
    j+=b' '*(-len(j)%4)
    path=ROOT/'outputs/MOTE-01-preview.glb'
    path.parent.mkdir(exist_ok=True)
    path.write_bytes(struct.pack('<4sIII4s',b'glTF',2,28+len(j)+len(buf),len(j),b'JSON')+j+struct.pack('<I4s',len(buf),b'BIN\0')+buf)
if __name__=='__main__':export()
