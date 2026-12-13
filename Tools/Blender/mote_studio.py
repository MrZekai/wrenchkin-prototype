"""CPU studio for the original MOTE-01 meshes. Source axes are Y up, nose -Z."""
from pathlib import Path
import numpy as np
from numba import njit,prange
from PIL import Image
from scipy.ndimage import gaussian_filter
import sys
from mote_refine import ROOT, colors, read, refine
OUT=ROOT/'outputs'
OUT.mkdir(exist_ok=True)
def unit(v):
    return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-14)
@njit(cache=True)
def raster(xyz,faces,w,h):
    z=np.full((h,w),-1e8)
    ids=np.full((h,w),-1,np.int32)
    for k in range(len(faces)):
        a,b,c=faces[k]
        x,y,d=xyz[a]; X,Y,D=xyz[b]; u,v,r=xyz[c]
        det=(Y-v)*(x-u)+(u-X)*(y-v)
        if abs(det)<1e-9:continue
        for j in range(max(0,int(min(y,Y,v))),min(h,int(max(y,Y,v))+1)):
            for i in range(max(0,int(min(x,X,u))),min(w,int(max(x,X,u))+1)):
                q=((Y-v)*(i-u)+(u-X)*(j-v))/det
                t=((v-y)*(i-u)+(x-u)*(j-v))/det
                if q>=0 and t>=0 and q+t<=1:
                    a0=d*q+D*t+r*(1-q-t)
                    if a0>z[j,i]: z[j,i]=a0;ids[j,i]=k
    return z,ids

@njit(parallel=True,cache=True)
def shade(points,proj,depth,scale,shadow):
    for i in prange(len(points)):
        px,py,pz=points[i]
        x=int((px*proj[0,0]+py*proj[1,0]+pz*proj[2,0])*scale+len(depth)/2+.5)
        y=int((px*proj[0,1]+py*proj[1,1]+pz*proj[2,1])*scale+len(depth)/2+.5)
        z=px*proj[0,2]+py*proj[1,2]+pz*proj[2,2]
        if x>=0 and y>=0 and x<len(depth) and y<len(depth) and depth[y,x]>z+.006:
            shadow[i]=0
def basis(eye):
    eye=unit(np.array(eye,dtype=float))
    right=unit(np.cross(eye,np.array([0.,1.,0.])))
    return np.array([right,np.cross(right,eye)*-1,eye]).T

def render(mode,w,samples):
    v,f,m,g,names=read()
    if mode!='base':
        v,f,m,g,names=refine(v,f,m,g,names)
    split=mode=='assembly'
    if split:
        for i,name in enumerate(names):
            p=np.unique(f[g==i])
            sign=np.sign(v[p,0].mean())
            move=np.zeros(3)
            for tag,offset in [('Wheel',[1.24*sign,0,0]),('Suspension',[.45*sign,0,0]),('Fender',[.98*sign,.49,0]),('Battery',[sign*.41,1.10,-.32]),('Motor',[0,.68,.99]),('Cradle',[0,1.56,.64]),('Spine',[0,1.1,0]),('Face',[0,.1,-.9])]:
                if tag in name: move=np.array(offset)
            v[p]+=move
    v[:,1]-=v[:,1].min()
    eye={'front':[0,0,-1],'side':[1,0,0],'rear':[0,0,1],'assembly':[3.6,2.7,-6.8],'angle':[-4,2.75,-4.6]}.get(mode,[3.55,1.98,-5.8])
    proj=basis(eye)
    h=int(w*.8)
    q=v@proj
    perspective=mode in ('hero','base','angle')
    distance=7.1 if perspective else 1e5
    center=(q.max(0)+q.min(0))/2
    q-=center
    q[:,:2]*=distance/(distance-q[:,2:])
    scale=min(w/np.ptp(q[:,0]),h/np.ptp(q[:,1]))*.83
    offset=(q[:,:2].max(0)+q[:,:2].min(0))/2
    q[:,:2]=(q[:,:2]-offset)*scale+[w/2,h/2]
    depth,ids=raster(q,f,w,h)
    yy,xx=np.mgrid[:h,:w]
    img=np.zeros((h,w,3),np.float32)
    bg=.36+.55*np.exp(-((xx/w-.48)**2*2+(yy/h-.51)**2*3))
    img[:]=bg[:,:,None]*[.63,.74,.84]
    a,b,c=v[f].transpose(1,0,2)
    normals=unit(np.cross(b-a,c-a))
    normal=normals[ids]
    view=proj[:,2]
    normal[(normal@view)<0]*=-1
    mask=ids>=0
    xy=np.stack([(xx-w/2)/scale+offset[0],(yy-h/2)/scale+offset[1]],axis=-1)
    z=depth.copy()
    if eye[1]>0 and not split:
        ground=(-center[1]*proj[1,1]-center[2]*proj[1,2]-xy[:,:,1]*proj[1,1])/(proj[1,2]-xy[:,:,1]*proj[1,1]/distance)
        z[~mask]=ground[~mask]
        normal[~mask]=[0,1,0]
        area=mask|(ground>-4)
    else: area=mask
    pos=(np.column_stack([xy[area]*(1-z[area,None]/distance),z[area]])+center)@proj.T
    normal=normal[area]
    blank=~mask[area]
    key=m[ids[area]]
    base=np.array([list(bytes.fromhex(c)) for c in colors.values()])/255
    albedo=base[key]**2.2
    albedo[blank]=img[area][blank]**2.2
    metallic=np.array([.38,.05,.79,0,.1,.18,.55,.22])[key,None]
    gloss=np.array([48,38,86,15,32,55,115,40])[key,None]
    metallic[blank]=0
    spec=.048*(1-metallic)+albedo*metallic
    spec[blank]=0
    lit=np.zeros_like(pos)
    rng=np.random.default_rng(42)
    for vector,strength,tint,radius in [([-.55,1,-.75],1.22,[1,.94,.84],.52),([1,.45,-.58],.68,[.68,.85,1],.45),([.36,.74,1],1.63,[.92,.97,1],.32)]:
        for j in range(samples):
            light=unit(np.array(vector)+rng.uniform(-radius,radius,3))
            p=basis(light)
            res=1450
            s=res/(5.8 if split else 4.1)
            lightv=v@p
            lightv[:,:2]=lightv[:,:2]*s+res/2
            shadowmap,_=raster(lightv,f,res,res)
            shadow=np.ones(len(pos))
            shade(pos,p,shadowmap,s,shadow)
            nl=np.maximum(0,(normal@light))[:,None]
            nh=np.maximum(0,normal@unit(light+view))[:,None]
            lit+=strength/samples*shadow[:,None]*nl*np.array(tint)*(albedo*(1-metallic*.6)+spec*nh**gloss*(gloss+4)*.125)
    lit+=albedo*(.14+.14*np.maximum(0,normal[:,1:2]))
    lit+=spec*(.08+.5*(1-np.clip(normal@view,0,1))[:,None]**4)
    lit[blank]=lit[blank]*.24+albedo[blank]*.35
    lit[(key==4)&~blank]+=[.02,1.3,1.0]
    lit[~blank]*=.83
    lit=lit/(1+.24*lit)
    img[area]=np.maximum(lit,0)**(1/2.2)
    if eye[1]==0:
        contact=np.exp(-((yy/h-.92)*60)**2-((xx/w-.5)*3.9)**4)
        img[~mask]*=1-.46*contact[~mask,None]
    glow=gaussian_filter((mask&(m[ids]==4)).astype(float),w*.006)
    img+=glow[:,:,None]*[0,.23,.22]
    out=Image.fromarray(np.uint8(np.clip(img*255,0,255)))
    out.save(OUT/(mode+'.png'))
    out.thumbnail((720,600));out.save(OUT/(mode+'_small.png'))
if __name__=='__main__':
    for mode in sys.argv[3:]:render(mode,int(sys.argv[1]),int(sys.argv[2]))
