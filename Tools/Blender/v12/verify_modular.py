"""Compare face data of both supplied GLBs to the shared modular GLB."""
from modular import *
import hashlib

def signature(path):
    raw=Path(path).read_bytes()
    size=struct.unpack_from('<I',raw,12)[0]
    doc=json.loads(raw[20:20+size])
    binary=memoryview(raw)[28+size:]
    def digest(i):
        a=doc['accessors'][i]
        buf=doc['bufferViews'][a['bufferView']]
        k=buf.get('byteOffset',0)
        return a['count'],a['componentType'],a['type'],hashlib.sha256(binary[k:k+buf['byteLength']]).hexdigest()
    result={}
    for mesh in doc['meshes']:
        result[mesh['name']]=[(p['material'],digest(p['indices']),{k:digest(x) for k,x in p['attributes'].items()}) for p in mesh['primitives']]
    return result,doc

if __name__=='__main__':
    combined,doc=signature(str(BASE)+'.glb')
    refs={}
    for suffix in ('','_Compact'):
        filename='MOTE-01_v1.2'+suffix+'.glb'
        path=ROOT/'Art'/'MOTE-01'/'v12'/filename
        if not path.exists():path=OUT.parent/filename
        prev,source=signature(path)
        assert source['materials']==doc['materials']
        for k,v in prev.items():assert v==combined[k],k
        refs.update(prev)
    assert refs==combined
    parts=assemble()
    data={n['name']:n for n in doc['nodes']}
    assert len(data)==len(parts)
    for chosen in product(*zip(PRIMARY,SECONDARY)):
        expected=selection(parts,chosen)
        def walk(idx,parent,origin):
            node=doc['nodes'][idx];name=node['name']
            if name in GATES and node['extras']['option'] not in chosen:return []
            if chosen==PRIMARY:assert node.get('scale',[1,1,1])==[1,1,1]
            pos=origin+node.get('translation',[0,0,0])
            assert RIG[name].parent==parent and np.allclose(RIG[name].pivot,pos)
            if 'mesh' in node:assert doc['meshes'][node['mesh']]['name']==name
            return [name]+[k for child in node.get('children',[]) for k in walk(child,name,pos)]
        assert set(walk(0,None,ZERO))==expected
    print(len(refs),'unique meshes match all original geometry, index, UV, normal and material data. 16 configurations verified.')
