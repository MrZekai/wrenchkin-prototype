"""Non-destructive MOTE-01 revision 1.1. All distances in metres."""
import numpy as np
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
SRC=ROOT/'Assets/Wrenchkin/Art/MOTE-01/MOTE-01_v1.obj'
colors={'Graphite':'253749','Ceramic':'dadccf','Steel':'8798a5','Rubber':'20252a','Cyan':'23fff2','Black':'0d1620','Glass':'0d5262','Amber':'ff941c'}
def read():
    v=[]; f=[]; parts=[]; ids=[]; names=[]
    for l in SRC.read_text().splitlines():
        p=l.split()
        if not p: continue
        if p[0]=='v': v.append(list(map(float,p[1:])))
        elif p[0]=='o': names.append(p[1])
        elif p[0]=='usemtl': mat=list(colors).index(p[1])
        elif p[0]=='f':
            f.append([int(a)-1 for a in p[1:]]); ids.append(mat); parts.append(len(names)-1)
    return np.array(v),np.array(f),np.array(ids),np.array(parts),names

def norm(v):return v/np.linalg.norm(v)

def refine(v,f,m,g,names):
    # Preserve the suspension pivots. Raise the guards clear of rotating tread.
    for i,name in enumerate(names):
        p=np.unique(f[g==i])
        if 'Fender' in name:v[p,1]+=.125
        if 'Cradle' in name:v[p,1]+=.075
    keep=g!=1
    used,inv=np.unique(f[keep],return_inverse=True)
    V=v[used].tolist(); F=inv.reshape(-1,3).tolist(); M=m[keep].tolist(); G=g[keep].tolist()
    def loft(rings,mat,loop=False):
        first=len(V); n=len(rings[0])
        for ring in rings:V.extend(ring)
        tri=[]
        for i in range(len(rings)-1+int(loop)):
            a=first+i*n; b=first+(i+1)%len(rings)*n
            for j in range(n):
                k=(j+1)%n
                tri.extend([(a+j,a+k,b+k),(a+j,b+k,b+j)])
        if not loop:
            b=first+(len(rings)-1)*n
            for j in range(1,n-1):tri.extend([(first,first+j+1,first+j),(b,b+j,b+j+1)])
        F.extend(tri);M.extend([mat]*len(tri));G.extend([part]*len(tri))
    def tube(a,b,r,mat,n=16,inner=0):
        a,b=np.array(a),np.array(b)
        w=norm(b-a);u=norm(np.cross(w,np.eye(3)[np.argmin(abs(w))]));t=np.cross(w,u)
        q=np.arange(n)*np.pi*2/n
        circle=np.outer(np.cos(q),u)+np.outer(np.sin(q),t)
        d=(b-a)*.12
        rings=[a+.92*r*circle,a+d+r*circle,b-d+r*circle,b+.92*r*circle]
        if inner:rings.extend([b+inner*circle,a+inner*circle])
        loft(rings,mat,inner>0)
    def plate(x,y,z,w,h,d,mat,cut=.018):
        a=w/2;b=h/2;c=min(cut,a*.68,b*.68)
        xy=np.array([[-a+c,-b],[a-c,-b],[a,-b+c],[a,b-c],[a-c,b],[-a+c,b],[-a,b-c],[-a,-b+c]])
        loft([np.column_stack([xy*s+[x,y],np.full(8,z+t*d)]) for s,t in [( .94,-.5),(1,-.28),(1,.28),(.94,.5)]],mat)
    part=1
    plate(0,.708,-.934,.87,.301,.104,0,.072)
    plate(0,.708,-.99,.817,.246,.045,5,.071)
    plate(0,.864,-.896,.775,.046,.169,1)
    for s in (-1,1):
        x=s*.213
        for r,z,d,mat,hole in [(.109,-1.009,.028,2,.087),(.091,-1.013,.029,0,0),(.077,-1.038,.014,4,.059),(.059,-1.041,.02,6,0),(.043,-1.051,.012,5,0),(.022,-1.061,.006,6,0)]:
            tube((x,.706,z),(x,.706,z-d),r,mat,32,hole)
        tube((x-.013,.723,-1.068),(x-.013,.723,-1.071),.009,4,12)
        plate(x,.803,-1.046,.137,.015,.013,4,.005)
        for j in range(3):plate(s*(.339+j*.016),.706,-1.017,.009,.058-.012*j,.012,7,.003)
        part=0
        plate(.392*s,.482,-1.004,.145,.084,.031,0)
        plate(.392*s,.482,-1.025,.089,.03,.014,4)
        plate(.303*s,.91,-.662,.074,.022,.315,0)
        for j in range(3):plate(.303*s,.924,-.716+j*.046,.055,.011,.021,2)
        part=1
    tube((0,.701,-1.008),(0,.701,-1.036),.058,7,24,.045)
    tube((0,.701,-1.015),(0,.701,-1.033),.041,2,8)
    plate(0,.701,-1.034,.049,.015,.009,5)
    part=0
    plate(0,.483,-.995,.472,.099,.042,0)
    for j in range(-4,5):plate(j*.046,.483,-1.018,.021,.065,.016,5)
    part=0
    plate(0,.865,-.641,.76,.048,.397,1,.022)
    plate(0,.85,-.411,.82,.16,.12,0)
    plate(0,.647,.79,.89,.247,.067,0,.045)
    plate(0,.647,.829,.486,.186,.035,5)
    for j in range(4):plate(0,.591+.038*j,.85,.429,.016,.018,2,.005)
    for s in (-1,1):
        plate(.343*s,.647,.834,.135,.16,.034,2)
        plate(.343*s,.647,.856,.114,.132,.022,5)
        for j in range(2):plate(.343*s,.619+.056*j,.874,.086,.029,.019,7)
        tube((.35*s,.43,.69),(.35*s,.43,.85),.054,2,12)
        tube((.35*s,.43,.84),(.35*s,.43,.879),.045,0,12)
    for s in (-1,1):
        part=3 if s<0 else 4
        plate(.405*s,1.005,-.405,.207,.158,.037,0)
        for j in range(4):plate(.405*s+(j-1.5)*.042,1.005,-.428,.025,.076,.013,4 if j<3 else 2)
        for j in range(6):
            plate(s*.561,.992,-.266+j*.075,.018,.104,.032,2,.006)
        for z,code in [(-.56,'F'),(.56,'R')]:
            suffix=code+('L' if s<0 else 'R')
            part=names.index('MOTE01_Fender_'+suffix)
            for e in (-1,1):
                tube((s*.49,.626,z+e*.116),(s*.668,.741,z+e*.116),.029,2,10)
                tube((s*.743,.787,z+e*.193),(s*.743,.805,z+e*.193),.026,2,8)
            part=names.index('MOTE01_Suspension_'+suffix)
            a=np.array([s*.613,.349,z]); b=np.array([s*.51,.75,z+(.193 if z<0 else -.193)])
            axis=norm(b-a);u=norm(np.cross(axis,[1,0,0]));t=np.cross(axis,u)
            tube(a,b,.021,2,12)
            tube(a,a+.42*(b-a),.039,0,12)
            rings=[]
            for theta in np.linspace(0,10*np.pi,61):
                radial=u*np.cos(theta)+t*np.sin(theta)
                center=a+(.22+.64*theta/(10*np.pi))*(b-a)+.053*radial
                rings.append([center+.011*(radial*np.cos(phi)+axis*np.sin(phi)) for phi in np.arange(6)*np.pi/3])
            loft(rings,7)
            part=names.index('MOTE01_Wheel_'+suffix)
            tube((s*.779,.35,z),(s*.819,.35,z),.153,0,32,.077)
            tube((s*.779,.35,z),(s*.819,.35,z),.08,2,24,.04)
            for j in range(6):
                theta=j*np.pi/3
                y=.35+.119*np.cos(theta);zz=z+.119*np.sin(theta)
                tube((s*.812,y,zz),(s*.825,y,zz),.016,2,8)
    part=6
    for s in (-1,1):
        tube((.24*s,1.02,.58),(.24*s,1.209,.72),.048,0)
        tube((.31*s,1.543,.97),(.31*s,1.349,.97),.032,7)
    plate(0,1.335,1.027,.69,.083,.05,0)
    for x in [-.25,.25]:plate(x,1.335,1.058,.114,.032,.02,7)
    # Collapse duplicated sphere poles within each mechanical assembly only.
    # Never weld a moving component to the body, even at coincident pivots.
    V,F,M,G=map(np.asarray,(V,F,M,G))
    keys=np.column_stack((np.repeat(G,3),V[F.ravel()]))
    unique,idx=np.unique(keys,axis=0,return_inverse=True)
    V=unique[:,1:]
    F=idx.reshape(-1,3)
    a,b,c=V[F].transpose(1,0,2)
    valid=np.linalg.norm(np.cross(b-a,c-a),axis=1)>1e-10
    return V,F[valid],M[valid],G[valid],names
