from model import *

def gear():
    for key,(s,e) in CORNERS.items():
        anchor=X*s*.482+Y*.018+Z*e*.64
        suspension=Part('SUSPENSION_'+key,anchor)
        for mode,(radius,track,width) in LANES.items():
            ridge=mode=='RIDGE'
            hub=X*s*track-Y*.09+Z*e*.64
            wheel=Part(mode+'_'+key,hub,'WHEELS_'+mode,mode,radius=radius)
            direction=s*X
            def band(offset,depth,outer,material,inner=0,count=40):
                a=hub+direction*offset
                wheel.tube(a,a+direction*depth,outer,material,inner,count)
            tire=radius*(.875 if ridge else .91)
            band(-width*.46,width*.92,tire,R,radius*.48)
            # Sidewall relief, central bead and sunken hub.
            for side in (-1,1):
                band(side*width*.432,side*width*.057,tire*.94,R,tire*.7)
                band(side*width*.485,side*.008,tire*.864,G,tire*.842)
                band(side*width*.482,side*.014,tire*.702,A if ridge else S,tire*.649)
            band(-width*.47,width*.97,radius*.59,G)
            band(width*.49,.026,radius*.47,S if ridge else C,radius*.415)
            band(width*.494,.035,radius*.236,S)
            band(width*.495+.03,.021,radius*.176,G if ridge else A,count=10)
            band(width*.495+.047,.009,radius*.087,A if ridge else S,count=8)
            spokes=8 if ridge else 5
            for j in range(spokes):
                ang=j*2*pi/spokes
                radial=Y*cos(ang)+Z*sin(ang);tangent=np.cross(direction,radial)
                wheel.slab(hub+radial*.315*radius+direction*(width*.5+.011),
                    [.19*radius,.105*radius,.027],G if ridge else S,.008,[radial,tangent,direction])
                a=hub+radial*.345*radius+direction*(width*.5+.024)
                wheel.tube(a,a+direction*.012,.015 if ridge else .011,A if ridge else B,n=6)
            # Treads are inscribed in the specified rolling circle, including the corners.
            count=22 if ridge else 26
            for j in range(count):
                for lane in (-1,1) if ridge else (0,):
                    ang=(j+.26*lane)*2*pi/count
                    radial=Y*cos(ang)+Z*sin(ang);tangent=np.cross(direction,radial)
                    pitch=.28*lane if ridge else .095*(-1)**j
                    span=width*(.48 if ridge else .985)
                    wide=radius*(.178 if ridge else .14)
                    depth=radius*(.154 if ridge else .107)
                    start=len(wheel.v)
                    wheel.slab(hub+direction*(lane*width*.247)+radial*(radius-depth*.5),
                        [wide,span,depth],R,.011,[tangent*cos(pitch)+direction*sin(pitch),direction*cos(pitch)-tangent*sin(pitch),radial])
                    for k in range(start,len(wheel.v)):
                        diff=wheel.v[k]-hub;diff[0]=0
                        wheel.v[k]-=unit(diff)*max(0,np.linalg.norm(diff)-radius)
                if ridge and j%2==0:
                    wheel.slab(hub+radial*.698*radius+direction*width*.49,[.06,.016,.026],R,.005,[radial,tangent,direction])
            spring=Part('LINK_'+key+'_'+mode,anchor,suspension.name,mode)
            joint=hub-direction*(width*.5+.026)
            spring.tube(joint,hub,.076,S)
            for side in (-1,1):
                mount=anchor+Z*side*.17-Y*.115
                spring.tube(mount,joint-Y*.048,.028,G)
                spring.tube(mount-Z*.03,mount+Z*.03,.042,S,n=12)
            spring.tube(joint-Y*.063,joint+Y*.066,.048,0)
            a=joint+Z*e*.088
            b=anchor+Z*e*.104+Y*(.204 if ridge else .157)
            spring.tube(b-X*s*.024,b+X*s*.022,.051,G)
            spring.tube(b-X*s*.025,anchor-Z*.002,.041,S)
            spring.tube(joint,a,.036,S)
            d=b-a;axis=unit(d);u=unit(np.cross(axis,Z));t=np.cross(axis,u)
            spring.tube(a,b,.018,S)
            spring.tube(a,a+d*.46,.033,G)
            for h in (.155,.845):
                spring.tube(a+d*(h-.038),a+d*(h+.038),.06,S,n=20)
            for pos in (a,b):
                spring.tube(pos-.036*Z,pos+.036*Z,.044,G)
                spring.tube(pos-.043*Z,pos+.043*Z,.023,S,n=8)
            turns=6 if ridge else 5
            spring.hose([a+d*(.19+.62*x)+.046*(u*cos(x*2*pi*turns)+t*sin(x*2*pi*turns)) for x in np.linspace(0,1,16*turns+1)],.0095,A)
            guard=Part('GUARD_'+key+'_'+mode,anchor,suspension.name,mode)
            y=radius-.09+.064
            guard.slab([hub[0],y,hub[2]],[width+.051,.054,radius*1.52],G,.024)
            guard.slab([hub[0]+s*(width*.5+.025),y,hub[2]],[.015,.022,radius*.99],A)
            for j in (-1,1):
                stop=hub+Y*(radius+.05)+Z*j*.118-X*s*width*.31
                bend=stop-X*s*.13+Y*.004
                guard.tube(anchor+Z*j*.118+Y*.118,bend,.024,S,n=10)
                guard.tube(bend,stop,.024,G,n=10)
                guard.slab([hub[0],y-.026,hub[2]+j*radius*.735],[width+.038,.085,.043],G,.013)
                guard.slab([hub[0],y-.023,hub[2]+j*(radius*.735+.023)],[width*.62,.018,.009],A)
                guard.tube(stop+Y*.03,stop+Y*.05,.019,S,n=8)

def build():
    RIG.clear()
    Part(ROOTNAME,parent=None)
    body()
    for mode in LANES:Part('WHEELS_'+mode,variant=mode)
    gear()
    for p in RIG.values():p.finish()
    return RIG

def active(p,options=PRIMARY):return not p.variant or p.variant in options

def explode(p):
    name=p.name
    x,y,z=p.pivot
    side=np.sign(x)
    if name.startswith(('RIDGE_','COMPACT_')):return X*side*1.19
    if name.startswith('GUARD'):return X*side*.93+Y*.59
    if name.startswith('LINK'):return X*side*.47
    if name.startswith('BATTERY'):return X*side*.49+Y*.95+Z*.29
    if name.startswith('CARRIER'):return Y*1.34-Z*.65
    if name.startswith('MOTOR'):return -Z*1.22+Y*.43
    if name=='FRONT_SENSOR':return Z*.77
    return ZERO

if __name__=='__main__':
    build()
    from itertools import product
    for selection in product(*zip(PRIMARY,SECONDARY)):
        parts=[p for p in RIG.values() if active(p,selection)]
        assert all(not p.parent or active(RIG[p.parent],selection) for p in parts)
        assert sum(p.name.startswith('CORE_SOCKET') for p in parts)==1
        for key,(sx,sz) in CORNERS.items():
            wheel=RIG[selection[0]+'_'+key]
            rad,x,width=LANES[selection[0]]
            assert np.allclose(wheel.pivot,[sx*x,-.09,sz*.64])
            assert abs(np.linalg.norm((wheel.v-wheel.pivot)[:,1:],axis=1).max()-rad)<1e-6
        for p in parts:
            if len(p.v):
                a,b,c=p.v[p.f].transpose(1,0,2)
                assert np.all(np.linalg.norm(np.cross(b-a,c-a),axis=1)>1.e-11)
        assert np.allclose(RIG['CORE_SOCKET_'+selection[-1]].pivot,[0,.94 if selection[-1]=='MAST' else .53,-.45])
    print('16 sets OK',len(RIG),'nodes')
    for options in [PRIMARY,SECONDARY]:
        print(options,sum(len(p.f) for p in RIG.values() if active(p,options)))
