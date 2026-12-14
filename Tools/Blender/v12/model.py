"""MOTE-01 / 1.2. Metres, X right, Y up, nose +Z. Absolute coordinates before parenting."""
import sys
from pathlib import Path
import numpy as np
from math import sin,cos,pi
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from mote_refine import read,refine,colors,ROOT
from preview_glb import oriented

G,C,S,R,L,B,D,A=range(8)
X,Y,Z=np.eye(3)
ZERO=X*0
ROOTNAME='MOTE01_ROOT'
RIG={}
PRIMARY=('RIDGE','CLIMB','LONG','CRADLE')
SECONDARY=('COMPACT','ECO','LIGHT','MAST')
LANES={'COMPACT':(.32,.73,.208),'RIDGE':(.46,.99,.31)}
CORNERS={'FL':(-1,1),'FR':(1,1),'RL':(-1,-1),'RR':(1,-1)}
def unit(a):return a/np.linalg.norm(a)

class Part:
    def __init__(self,name,pivot=ZERO,parent=ROOTNAME,variant=None,**meta):
        assert name not in RIG
        self.name=name; self.parent=parent;self.pivot=np.array(pivot,float);self.variant=variant
        self.meta=meta;self.v=[];self.f=[];self.m=[]
        RIG[name]=self
    def add(self,v,f,m):
        self.f.extend(np.asarray(f)+len(self.v));self.v.extend(v)
        self.m.extend([m]*len(f) if np.isscalar(m) else m)
    def loft(self,rings,m,loop=False):
        n=len(rings[0]);t=[]
        for i in range(len(rings)-1+int(loop)):
            a=i*n;b=((i+1)%len(rings))*n
            for j in range(n):
                k=(j+1)%n;t.extend([(a+j,a+k,b+k),(a+j,b+k,b+j)])
        if not loop:
            b=(len(rings)-1)*n
            for j in range(1,n-1):t.extend([(0,j+1,j),(b,b+j,b+j+1)])
        self.add(np.vstack(rings),t,m)
    def slab(self,center,size,m,cut=.014,basis=None):
        a,b,d=np.array(size)*.5
        c=min(cut,a*.68,b*.68);e=min(c*.45,d*.45)
        shape=np.array([[-a+c,-b],[a-c,-b],[a,-b+c],[a,b-c],[a-c,b],[-a+c,b],[-a,b-c],[-a,-b+c]])
        rings=[]
        for z,r in [(-d,e),(-d+e,0),(d-e,0),(d,e)]:
            v=np.column_stack([shape*[1-r/a,1-r/b],np.full(8,z)])
            rings.append((v if basis is None else v@np.array(basis))+center)
        self.loft(rings,m)
    def tube(self,a,b,r,m,hole=0,n=16):
        a=np.array(a);b=np.array(b);axis=unit(b-a)
        u=unit(np.cross(axis,np.eye(3)[np.argmin(abs(axis))]));t=np.cross(axis,u)
        q=np.arange(n)*2*pi/n
        circle=np.outer(np.cos(q),u)+np.outer(np.sin(q),t)
        d=axis*min(r*.095,np.linalg.norm(b-a)*.22)
        bevel=r-min(r*.08,(r-hole)*.38)
        rings=[a+circle*bevel,a+d+circle*r,b-d+circle*r,b+circle*bevel]
        if hole:rings+=[b+circle*hole,a+circle*hole]
        self.loft(rings,m,hole>0)
    def arc(self,center,axis,u,r,w,d,start,end,m,n=24):
        t=np.cross(axis,u);rings=[]
        for a in np.linspace(start,end,n+1):
            radial=cos(a)*u+sin(a)*t
            rings.append([center+radial*(r+x*w)+axis*y*d for x,y in [(-.5,-.5),(.5,-.5),(.5,.5),(-.5,.5)]])
        self.loft(rings,m)
    def hose(self,path,r,m,n=8):
        rings=[];last=None
        for i,p in enumerate(path):
            w=unit(path[min(i+1,len(path)-1)]-path[max(i-1,0)])
            u=unit(np.cross(w,np.eye(3)[np.argmin(abs(w))])) if last is None else unit(last-w*np.dot(w,last))
            last=u;t=np.cross(w,u)
            rings.append([p+r*(u*cos(a)+t*sin(a)) for a in np.arange(n)*2*pi/n])
        self.loft(rings,m)
    def finish(self):
        if not self.v:return
        v,idx=np.unique(np.round(self.v,8),axis=0,return_inverse=True)
        f=idx.ravel()[np.array(self.f)]
        a,b,c=v[f].transpose(1,0,2)
        ok=np.linalg.norm(np.cross(b-a,c-a),axis=1)>1.e-11
        used,inv=np.unique(f[ok],return_inverse=True)
        self.v=v[used];self.f=oriented(self.v,inv.reshape(-1,3));self.m=np.asarray(self.m)[ok]

def body():
    v,f,m,g,names=refine(*read())
    v[:,2]*=-1;v[:,1]-=.66
    def inherit(obj,i,move=ZERO,scale=1,center=ZERO):
        mask=g==i;sel,inv=np.unique(f[mask],return_inverse=True)
        obj.add((v[sel]-center)*scale+center+move,inv.reshape(-1,3),m[mask])
    chassis=Part('CHASSIS')
    inherit(chassis,0)
    inherit(Part('RECOVERY_HITCH',[0,-.31,-.76],'CHASSIS'),19)
    inherit(Part('SERVICE_SPINE',[0,.29,.16],'CHASSIS'),2,Z*.235,[1,.65,.49],[0,.3,0])
    face=Part('FRONT_SENSOR',[0,.046,.928])
    inherit(face,1)
    for j in range(5):
        chassis.slab([0,.239,.55+.048*j],[.24,.017,.024],G,.007)
    for s in (-1,1):
        # A stepped optical barrel and twin interrupted tracking arcs around black glass.
        k=X*s*.213+Y*.046
        for z,l,r,mat,hole in [(1.02,.049,.112,G,.082),(1.06,.02,.1,S,.09),(1.067,.02,.088,B,0),(1.082,.011,.078,G,.066),(1.082,.013,.064,D,0),(1.094,.008,.047,B,0),(1.101,.006,.029,D,0)]:
            face.tube(k+Z*z,k+Z*(z+l),r,mat,hole,40)
        for start,end in [(.09,.88),(1.04,1.94)]:
            face.arc(k+Z*1.094,Z,X,.074,.012,.008,start*pi,end*pi,L)
        face.arc(k+Z*1.107,Z,X,.037,.005,.003,.55*pi,.96*pi,S,12)
        face.tube(k-X*.014+Y*.017+Z*1.105,k-X*.014+Y*.017+Z*1.109,.008,L,n=12)
        face.slab(k+Y*.115+Z*1.048,[.211,.026,.097],G,.01)
        face.slab(k+Y*.114+Z*1.097,[.107,.011,.009],L)
        for j in (-1,1):
            p=X*.316*s+Y*(.046+j*.072)+Z*1.014
            face.tube(p,p+.014*Z,.012,S,n=8)
        chassis.slab([.46*s,-.136,0],[.103,.155,1.39],G,.027)
        chassis.slab([.51*s,-.142,.02],[.028,.051,1.28],S)
        chassis.slab([.484*s,.134,.21],[.071,.047,.92],B)
        for j in range(4):
            p=X*s*.535+Y*.088+Z*(-.31+j*.21)
            chassis.tube(p,p+X*s*.049,.018,S,n=8)
        label='BATTERY_'+('LEFT' if s<0 else 'RIGHT')
        base=X*s*.405+Y*.19+Z*.276
        Part(label,base)
        for variant in ('LIGHT','LONG'):
            big=variant=='LONG'
            pack=Part(label+'_'+variant,base,label,variant,capacity=110 if big else 58)
            inherit(pack,3 if s<0 else 4,Z*.168,[1,1 if big else .73,1 if big else .62],[s*.405,.19,.1])
            top=.489 if big else .411
            pack.slab([s*.405,top,.263],[.241,.035,.405 if big else .242],G)
            for j in range(5 if big else 3):
                pack.slab([s*.405,top+.018,.196+j*.046],[.148,.015,.022],L if j<4 else S)
            if big:
                for z in (.09,.462):
                    pack.slab([s*.405,.49,z],[.293,.043,.036],A)
                    for x in (-.106,.106):pack.tube([s*.405+x,.51,z],[s*.405+x,.52,z],.011,B,n=8)
            else:pack.slab([s*.405,.437,.355],[.176,.04,.034],A)
    for big in (False,True):
        kind='CLIMB' if big else 'ECO'
        p=Part('MOTOR_'+kind,[0,.04,-.76],variant=kind,torqueNm=68 if big else 30)
        inherit(p,5,[0,-.294,-.32],[1.13 if big else .84,.79,.84],[0,.34,-.6])
        p.slab([0,.045,-.838],[.61 if big else .47,.27,.15],G,.05)
        for s in (-1,1):
            for i in range(6 if big else 3):
                p.slab([s*(.302 if big else .22),.04,-.858-i*.043],[.114 if big else .077,.235 if big else .149,.022],S)
            if big:
                p.tube([s*.241,-.044,-1.03],[s*.241,-.044,-1.156],.065,G,n=20)
                p.tube([s*.241,-.044,-1.14],[s*.241,-.044,-1.167],.055,A,.041,20)
                p.tube([s*.241,-.044,-1.15],[s*.241,-.044,-1.159],.041,B)
    for high in (True,False):
        variant='MAST' if high else 'CRADLE'
        height=.94 if high else .53
        part=Part('CARRIER_'+variant,[0,.178,-.45],variant=variant,payloadHeight=height)
        Part('CORE_SOCKET_'+variant,[0,height,-.45],part.name,variant)
        deck=height-.255
        part.slab([0,.231,-.45],[.64,.073,.53],G,.07)
        for s in (-1,1):
            x=s*.252
            if high:
                part.tube([x,.212,-.45],[x,.482,-.45],.069,G,n=20)
                part.tube([x,.45,-.45],[x,deck,-.45],.046,S,n=20)
                part.tube([x,.43,-.45],[x,.477,-.45],.077,A,n=20)
                part.tube([x,.212,-.662],[x,deck,-.45],.024,S)
                part.tube([x,.212,-.238],[x,deck,-.45],.024,S)
            part.slab([s*.318,deck+.099,-.45],[.062,.22,.59],A,.02)
            for j in (-1,1):
                part.tube([s*.315,deck+.178,-.45+j*.216],[s*.315,deck+.261,-.45+j*.216],.037,S)
                part.tube([s*.315,deck+.264,-.45],[s*.315,deck+.264,-.45+j*.22],.032,G)
                part.slab([s*.319,deck+.135,-.45+j*.18],[.082,.051,.086],B)
        part.slab([0,deck-.017,-.45],[.738,.08,.644],A,.065)
        part.slab([0,deck+.024,-.45],[.564,.031,.545],R,.05)
        part.tube([0,deck+.039,-.45],[0,deck+.047,-.45],.205,S,.177,32)
        part.tube([0,deck+.044,-.45],[0,deck+.05,-.45],.171,L,.164,32)
        part.slab([0,deck+.037,-.76],[.465,.083,.05],G)
        for j in range(6):part.slab([-.165+j*.066,deck+.037,-.79],[.048,.026,.012],A)
