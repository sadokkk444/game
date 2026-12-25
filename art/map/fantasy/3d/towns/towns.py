# Towns for the fantasy map, built stone by stone and drawn like its trees: the same camera, the same sun, real shadows.
# blender -b --factory-startup --python-exit-code 1 -P towns.py -- <out folder> <kind> [samples] [draft]
# Then pack.py puts them into the game's picture. Metres: a man is 1.9.
# Kinds: capital (any land), and a town for each kind of ground: forest, plains, coast, sand, red, rock, snow, swamp.
import bpy,sys,runpy,random,json,math,time
import numpy as np
from pathlib import Path
from math import radians,sin,cos,pi,tau,atan2,hypot
W=str(Path(__file__).resolve().parents[5]).replace('\\','/')          # the repository
out,kind=sys.argv[sys.argv.index('--')+1:][:2]
more=sys.argv[sys.argv.index('--')+3:]; samples=int(more[0]) if more else 96; draft='draft' in more
sys.dont_write_bytecode=True
t0=time.time()
props=runpy.run_path(W+'/art/map/fantasy/3d/props/build-props.py'); props['setup'](samples)
G=props['make'].__globals__; sc=bpy.context.scene; cam=sc.camera; pigment=props['pigment']
seed=dict(capital=11,forest=23,plains=31,sand=47,red=53,rock=61,snow=67,swamp=73,coast=83)[kind]
random.seed(seed); rng=np.random.default_rng(seed); U=random.uniform; pick=random.choice
cy=sc.cycles
try:
    p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices()
    for d in p.devices: d.use=d.type=='OPTIX'
    if any(d.use for d in p.devices): cy.device='GPU'
except Exception as e: print('CITY no graphics card:',e)
cy.use_denoising=True; cy.denoiser='OPENIMAGEDENOISE'; cy.max_bounces=2; cy.diffuse_bounces=2; sc.render.threads=6

LIGHT=.76                                                         # the sun of the map is strong: darker paint than in real life
def P(*h): return [np.array(pigment(x))*LIGHT for x in h]
SAND=P('cdb891','bfa67c','a98f68','d8c7a3','98825f'); GREY=P('aaa498','938e84','bdb6a8','7f7a71','9c9483')
CREAM=P('e4d3b0','dcc9a3','e9dcc2','d3bb92'); CLAY=P('dcbd8d','d0a974','e2c79a','c99b66'); RUST=P('d59468','c98055','dda67c','bd7449')
WOOD=P('5b4230','6d4f38','4a3527','7a5a40'); TILE=P('b9552f','a5472a','c76b40','93402a','c05f37'); SLATE=P('66707a','757b82','59616a','80827f')
THATCH=P('b99550','a38146','c8a764','947238'); SHUT=P('4f7484','587a5f','7b4a34','8a7748'); DARK=np.array([.012,.010,.009]); GOLD=P('d9a63a')[0]*1.5
SNOW=P('dbe6f3','ccdaea','e6eef7'); LOGS=P('8b6e50','785d43','9c7f5f'); MIRE=P('74705c','625f4f','817c67','56544a'); REED=P('8a7449','75623d','9c8656'); WHITE=P('eee8da','e4ddcd','f3eee3','dad3c2')
if kind=='coast': SHUT=P('3c78a6','4a87b2','326690')
style=dict(coast=(SAND,WHITE,TILE),snow=(GREY,LOGS+GREY[:1],SLATE),swamp=(MIRE,P('6f5a42','5f4c38','806a4f'),REED),capital=(SAND,CREAM,TILE),forest=(GREY,CREAM,TILE),plains=(SAND,CREAM,TILE),sand=(SAND,CLAY,TILE),red=(SAND+RUST,RUST+CLAY[:2],TILE),rock=(GREY,GREY[:3]+CREAM[:1],SLATE))[kind]
STONE,PLASTER,ROOF=style
desert=kind in('sand','red')

# ---- one heap of small boxes; every face knows its colour and what it is made of
V=[];C=[];M=[]
CORNER=np.array([[x,y,z] for x in(-.5,.5) for y in(-.5,.5) for z in(-.5,.5)])
QUAD=np.array([[0,1,3,2],[4,6,7,5],[0,4,5,1],[2,3,7,6],[0,2,6,4],[1,5,7,3]]); TRI=QUAD[:,[0,1,2,0,2,3]].ravel()
here=[np.eye(3),np.zeros(3)]
def rz(a): return np.array([[cos(a),-sin(a),0],[sin(a),cos(a),0],[0,0,1]])
def at(x=0,y=0,yaw=0,z=0): here[0],here[1]=rz(radians(yaw)),np.array([x,y,z],float)
def world(p): return np.asarray(p,float)@here[0].T+here[1]
def tris(v,c,m=0):                                                # v: n x 3 corners in the world, three for each triangle
    V.append(v); C.append(np.broadcast_to(c,v.shape)); M.append(np.full(len(v)//3,m))
def boxes(c,s,col,R=None,m=0):
    c=np.atleast_2d(np.asarray(c,float)); n=len(c); s=np.broadcast_to(np.asarray(s,float),(n,3)); col=np.broadcast_to(np.asarray(col,float),(n,3))
    q=CORNER[None]*s[:,None]                                      # n x 8 x 3
    if R is not None: q=np.einsum('nij,nkj->nki',np.broadcast_to(R,(n,3,3)),q)
    q=(q+c[:,None])@here[0].T+here[1]
    tris(q[:,TRI].reshape(-1,3),np.repeat(col,36,0),m)
def shades(base,n,lo=.80,hi=1.17):
    b=np.array(base)[rng.integers(0,len(base),n)]; return b*rng.uniform(lo,hi,(n,1))
def masonry(p0,p1,z0,z1,t,base,h=.36,lo=.5,hi=.95,proud=.035):
    p0,p1=np.array(p0,float),np.array(p1,float); L=np.linalg.norm(p1-p0); d=(p1-p0)/L; a=atan2(d[1],d[0]); k=max(1,round((z1-z0)/h)); hh=(z1-z0)/k
    c=[];s=[]
    for j in range(k):
        x=-U(0,.7)
        while x<L:
            w=U(lo,hi); a0,a1=max(0,x),min(L,x+w); x+=w
            if a1-a0<.08: continue
            m=p0+d*(a0+a1)/2; c.append((m[0],m[1],z0+(j+.5)*hh)); s.append((a1-a0-.025,t+U(-proud,proud),hh-.022))
    boxes(c,s,shades(base,len(c)),rz(a))
    m=(p0+p1)/2; boxes([(m[0],m[1],(z0+z1)/2)],[(L,t-.1,z1-z0-.02)],np.mean(base,0)*.34,rz(a))
def ring(x,y,r,z0,z1,t,base,h=.36,w=.55):
    k=max(1,round((z1-z0)/h)); hh=(z1-z0)/k; n=max(8,round(tau*r/w)); c=[];s=[];R=[]
    for j in range(k):
        q=U(0,1)
        for i in range(n):
            a=(i+q)*tau/n; rr=r-t/2+U(-.03,.03); c.append((x+rr*cos(a),y+rr*sin(a),z0+(j+.5)*hh)); s.append((tau*r/n-.015,t,hh-.02)); R.append(rz(a+pi/2))
    boxes(c,s,shades(base,len(c)),np.array(R))
    for i in range(n): boxes([(x+(r-t/2-.05)*cos(i*tau/n),y+(r-t/2-.05)*sin(i*tau/n),(z0+z1)/2)],[(tau*r/n*1.1,t-.12,z1-z0-.02)],np.mean(base,0)*.34,rz(i*tau/n+pi/2))
def merlons(p0,p1,z,base,w=.52,gap=.42,h=.58,t=.34,shift=0):
    p0,p1=np.array(p0,float),np.array(p1,float); L=np.linalg.norm(p1-p0); d=(p1-p0)/L; o=np.array([d[1],-d[0]]); a=atan2(d[1],d[0]); n=max(2,round((L+gap)/(w+gap)))
    for i in range(n):
        m=p0+d*(w/2+(L-w)*i/(n-1))+o*shift
        boxes([(m[0],m[1],z+h/2)],[(w,t,h)],shades(base,1,.92,1.18),rz(a)); boxes([(m[0],m[1],z+h+.035)],[(w+.07,t+.07,.07 if kind!='snow' else .16)],shades(base,1,1.1,1.3) if kind!='snow' else SNOW[0],rz(a))
def tile_rows(o,u,v,n,widths,step,base,tw=.27):                   # rows of roof tiles up a slope: widths(s) = where a row starts and ends at the height s
    c=[];s=[];high=[]; a=radians(8); vv=v*cos(a)-n*sin(a); nn=n*cos(a)+v*sin(a); R=np.stack([u,vv,nn],1)
    L,rows=step
    for j in range(rows):
        s_=(j+.5)*L/rows; x0,x1=widths(s_)
        if x1-x0<.1: continue
        k=max(1,round((x1-x0)/tw)); w=(x1-x0)/k
        for i in range(k): c.append(o+u*(x0+(i+.5)*w)+v*s_+n*(.05+.045*(i%2)+U(0,.018))); s.append((w*.97,L/rows*1.30,.05)); high.append((j+.5)/rows)
    if c:
        patch=.93+.12*np.sin(np.array(c)@np.array([1.3,2.1,.7])+seed)
        col=shades(base,len(c),.80,1.20)*patch[:,None]
        if kind=='snow': white=np.array(high)>.20+.13*np.sin(np.array(c)@np.array([1.7,1.1,.4])+seed)+rng.uniform(-.09,.09,len(c)); col[white]=shades(SNOW,int(white.sum()),.94,1.05); s=[(a_*1.03,b_*1.04,.13 if w_ else c_) for (a_,b_,c_),w_ in zip(s,white)]
        boxes(c,s,col,R)
E=lambda *p:np.array(p,float)
def gable(w,d,z,base,over=.32,pitch=.86,body=None):               # the ridge runs along x
    rise=d/2*pitch; L=hypot(d/2,rise); ex=over; slope=(d/2+over*.8); up_=slope*pitch; Ls=hypot(slope,up_)
    for sgn in(-1,1):
        v=E(0,-sgn*slope,up_)/Ls; n=E(0,sgn*up_,slope)/Ls; o=E(-w/2-ex,sgn*slope,z-over*.8*pitch)
        tile_rows(o,E(1,0,0),v,n,lambda s:(0,w+2*ex),(Ls,max(2,round(Ls/.30))),base)
        boxes([o+E(w/2+ex,0,0)+v*Ls/2],[(w+2*ex-.1,Ls,.06)],WOOD[2]*.6,np.stack([E(1,0,0),v,n],1))
        for e in(-1,1): boxes([o+E(w/2+ex,0,0)+E(e*(w/2+ex-.03),0,0)+v*Ls/2+n*-.02],[(.09,Ls,.17)],shades(WOOD,1),np.stack([E(1,0,0),v,n],1))
    k=round((w+2*ex)/.34); boxes([(-w/2-ex+(i+.5)*(w+2*ex)/k,0,z+rise+.10) for i in range(k)],(.36,.24,.13),shades(base,k,.9,1.25))
    for e in(-1,1):                                               # the wall under the gable
        a,b,c_=world([(e*w/2,-d/2,z),(e*w/2,d/2,z),(e*w/2,0,z+rise)]); tris(np.array([a,b,c_]),body if body is not None else PLASTER[0])
    return rise
def pyramid(w,z,h,base,over=.3):
    r=w/2+over
    for k in range(4):
        a=k*pi/2; o_=E(cos(a),sin(a),0); u=E(-sin(a),cos(a),0); L=hypot(r,h); v=(-o_*r+E(0,0,h))/L; n=(o_*h+E(0,0,r))/L
        tile_rows(o_*r-u*r+E(0,0,z),u,v,n,lambda s:(r*s/L,2*r-r*s/L),(L,max(2,round(L/.30))),base)
    p=world([(-r,-r,z),(r,-r,z),(r,r,z),(-r,r,z),(0,0,z+h)]); tris(np.concatenate([p[[i,(i+1)%4,4]] for i in range(4)]),TILE[3]*.5); boxes([(0,0,z-.04)],[(2*r-.12,2*r-.12,.1)],WOOD[2]*.8)
    boxes([(0,0,z+h+.12)],[(.13,.13,.42)],GOLD,m=3)
def cone(r,z,h,base):
    L=hypot(r,h); rows=max(3,round(L/.29)); c=[];s=[];R=[]
    for j in range(rows):
        q=(j+.5)/rows; rr=r*(1-q); n=max(5,round(tau*max(rr,.1)/.27)); f=U(0,1)
        for i in range(n):
            a=(i+f)*tau/n; o=E(cos(a),sin(a),0); u=E(-sin(a),cos(a),0); v=(-o*r+E(0,0,h))/L; nn=(o*h+E(0,0,r))/L; t=radians(8)
            c.append(o*rr+E(0,0,z+h*q)+nn*(.04+.04*(i%2))); s.append((tau*rr/n*1.02+.02,L/rows*1.3,.05)); R.append(np.stack([u,v*cos(t)-nn*sin(t),nn*cos(t)+v*sin(t)],1))
    boxes(c,s,shades(base,len(c),.8,1.2),np.array(R)); cyl(0,0,z,z+h,r,base[3%len(base)]*.5,20,.02); boxes([(0,0,z+h+.1)],[(.12,.12,.4)],GOLD,m=3)
def dome(x,y,z,r,base,ribs=True,tall=1.0):
    c=[];s=[];R=[]; rows=max(5,round(pi/2*r/.26))
    for j in range(rows):
        f=(j+.5)/rows*pi/2; rr=r*cos(f); n=max(5,round(tau*rr/.34)); q=U(0,1)
        for i in range(n):
            a=(i+q)*tau/n; o=E(cos(a)*cos(f),sin(a)*cos(f),sin(f)); u=E(-sin(a),cos(a),0); v=np.cross(o,u)
            c.append(E(x,y,z)+o*E(r,r,r*tall)); s.append((tau*rr/n*1.04,pi/2*r/rows*1.05,.09)); R.append(np.stack([u,v,o],1))
    boxes(c,s,shades(base,len(c),.9,1.12),np.array(R))
    for q in range(6): boxes([(x,y,z+r*tall*(q+.5)/6*.94)],[(2*r*cos((q+.6)/6*pi/2)*.70,)*2+(r*tall/6,)],np.mean(base,0)*.5)
    boxes([(x,y,z+r*tall+.28)],[(.09,.09,.6)],GOLD,m=3); boxes([(x,y,z+r*tall+.30)],[(.26,.26,.24)],GOLD,m=3)
def cyl(x,y,z0,z1,r,col,n=12,r1=None,m=0):
    a=np.arange(n)*tau/n; r1=r if r1 is None else r1; lo=np.stack([x+r*np.cos(a),y+r*np.sin(a),np.full(n,z0)],1); hi=np.stack([x+r1*np.cos(a),y+r1*np.sin(a),np.full(n,z1)],1); j=np.roll(np.arange(n),-1)
    v=np.stack([lo,lo[j],hi[j],lo,hi[j],hi],1).reshape(-1,3); top=np.stack([hi,hi[j],np.broadcast_to([x,y,z1],hi.shape)],1).reshape(-1,3)
    tris(world(v),np.asarray(col),m); tris(world(top),np.asarray(col)*1.05,m)
def bar(a,b,w,col,m=0,h=None):                                    # a beam from one point to another
    a,b=E(*a),E(*b); d=b-a; L=np.linalg.norm(d); d/=L; s=np.cross([0,0,1.],d); s=E(1,0,0) if np.linalg.norm(s)<.01 else s/np.linalg.norm(s); boxes([(a+b)/2],[(L,w,h or w)],col,np.stack([d,s,np.cross(d,s)],1),m)
def barrel(x,y,s=1,z=0):
    w=shades(WOOD,1,1.1,1.5)[0]
    for a,b,r,q in((0,.2,.22,.27),(.2,.45,.27,.27),(.45,.65,.27,.22)): cyl(x,y,z+a*s,z+b*s,r*s,w,10,q*s)
    for h in(.17,.48): cyl(x,y,z+h*s,z+(h+.05)*s,.285*s,DARK*4,10)
def crate(x,y,s=.5,z=0,yaw=0): boxes([(x,y,z+s/2)],[(s,s,s)],shades(WOOD,1,1.3,1.8),rz(yaw)); boxes([(x,y,z+s*.5),(x,y,z+s*.97)],[(s*1.04,s*1.04,.05)],shades(WOOD,1,.8,1.1),rz(yaw))
cloths=[]
def cloth(pts,owner,stripes=0,col=None):                          # a grid of points; striped with the owner's colour, or plain
    p=world(np.asarray(pts,float).reshape(-1,3)).reshape(np.asarray(pts).shape); a,b=p[:-1,:-1],p[1:,:-1]; c,d=p[1:,1:],p[:-1,1:]; n,m=a.shape[:2]
    v=np.stack([a,b,c,a,c,d],2).reshape(n,m,6,3)
    for j in range(m):
        own=owner and (not stripes or (j*stripes//m)%2==0)
        tris(v[:,j].reshape(-1,3),np.array([.42,.42,.42]) if own else (col if col is not None else CREAM[2]*1.0),1 if own else 0)
def flag(x,y,z,L=1.7,H=1.05,yaw=12,pole=2.6):
    old=here[0],here[1]; bar((x,y,z),(x,y,z+pole),.075,WOOD[0]); boxes([(x,y,z+pole+.06)],[(.15,.15,.15)],GOLD,m=3)
    n,k=16,8; a=radians(yaw); g=np.zeros((n+1,k+1,3))
    for i in range(n+1):
        for j in range(k+1):
            u,v=i/n,j/k; l=L*u*(1-.20*max(0,(u-.55)/.45)*(1-abs(2*v-1))); w=.15*u**.7*sin(7*u+1.2*v+x)*L*.6
            g[i,j]=(x+l*cos(a)-w*sin(a),y+l*sin(a)+w*cos(a),z+pole-.06-H*v-.12*u*u)
    cloth(g,True); here[0],here[1]=old
def hanging(x,y,z,w,h,yaw=0):                                     # a long banner on a wall that looks south
    g=np.zeros((5,9,3))
    for i in range(5):
        for j in range(9):
            u,v=i/4-.5,j/8; cut=.16*h*(1-abs(2*u))*max(0,v-.8)/.2; g[i,j]=(x+u*w*(1-.06*v),y-.06-.03*sin(3*v+x)-.02*sin(9*u),z-h*v+cut)
    cloth(g,True); boxes([(x,y-.06,z+.03)],[(w+.2,.09,.09)],WOOD[0])
def awning(x,y,w,d,z,owner=True,drop=.45,posts=True):             # leans out from a wall at y towards the south
    g=np.zeros((7,13,3))
    for i in range(7):
        for j in range(13):
            u,v=i/6,j/12; g[i,j]=(x+(v-.5)*w,y-d*u,z-drop*u-.10*sin(pi*u)-.05*abs(sin(pi*v*3)))
    cloth(g,owner,6)
    if posts:
        for e in(-.5,.5): bar((x+e*w*.94,y-d*.95,0),(x+e*w*.94,y-d*.95,z-drop+.02),.07,WOOD[1])

# ---- buildings
def opening(x,z,w,h,side,W_,D_,shutter=True,arch=False,door=False):  # on one of the four sides of a W_ x D_ house
    a=[0,pi/2,pi,-pi/2][side]; off=(D_ if side%2==0 else W_)/2; R=rz(a); o=R@E(0,-1,0); u=R@E(1,0,0); c=o*off+u*x+E(0,0,z)
    boxes([c+o*.01],[(w+.16,.10,h+.16)],shades(STONE if arch or desert else WOOD,1,.9,1.2),R); boxes([c+o*.035],[(w,.09,h)],DARK if not door else WOOD[2]*.8,R)
    if door:
        for i in range(3): boxes([c+o*.075+u*((i-1)*w/3)],[(w/3-.03,.05,h-.04)],shades(WOOD,1,.8,1.2),R)
    else:
        boxes([c+o*.075],[(.045,.03,h)],WOOD[1],R); boxes([c+o*.075],[(w,.03,.045)],WOOD[1],R)
        if shutter:
            col=pick(SHUT)*U(.8,1.2)
            for e in(-1,1): boxes([c+o*.06+u*e*(w*.5+w*.27)],[(w*.48,.05,h)],col,R)
def house(x,y,yaw,w,d,h,base=None,z=0):
    at(x,y,yaw,z); c=(pick(PLASTER) if base is None else base)*U(.85,1.08); half=not desert and U(0,1)<.62 and kind not in('rock','coast')
    masonry((-w/2,-d/2),(w/2,-d/2),0,.42,.16,STONE); masonry((w/2,-d/2),(w/2,d/2),0,.42,.16,STONE); masonry((-w/2,d/2),(-w/2,-d/2),0,.42,.16,STONE); masonry((w/2,d/2),(-w/2,d/2),0,.42,.16,STONE)
    if kind=='rock':
        for a_,b_ in(((-w/2,-d/2),(w/2,-d/2)),((w/2,-d/2),(w/2,d/2)),((w/2,d/2),(-w/2,d/2)),((-w/2,d/2),(-w/2,-d/2))): masonry(a_,b_,.42,h,.14,GREY)
    boxes([(0,0,h/2)],[(w,d,h)],c)
    rise=gable(w,d,h,ROOF if kind!='forest' or U(0,1)<.7 else THATCH,body=c)
    if half:
        b=lambda q,s,R=None:boxes(q,s,shades(WOOD,len(q),.8,1.1),R)
        for sx in(-1,1):
            for sy in(-1,1): b([(sx*(w/2-.04),sy*(d/2-.04),h/2)],[(.17,.17,h)])
        for sy in(-1,1):
            b([(0,sy*d/2,h-.07),(0,sy*d/2,h*.52),(0,sy*d/2,.47)],[(w,.10,.14)]); n=max(2,round(w/1.1))
            b([(-w/2+w*i/n,sy*d/2,h/2) for i in range(1,n)],[(.12,.09,h)])
        for sx in(-1,1):
            b([(sx*w/2,0,h-.07),(sx*w/2,0,h*.52),(sx*w/2,0,.47)],[(.10,d,.14)]); b([(sx*w/2,0,h/2+rise/2)],[(.09,.12,h+rise-.2)]); b([(sx*w/2,0,h+rise*.42)],[(.08,d*.56,.11)])
            for e in(-1,1): bar((sx*(w/2+.01),e*d*.44,.5),(sx*(w/2+.01),e*d*.12,h*.52),.10,WOOD[1])
    door=U(-.22,.22)*w; opening(door,.68,.72,1.34,0,w,d,door=True)
    n=max(1,int(w/1.25))
    for sd in(0,2):
        for i in range(n):
            q=(-.5+(i+.5)/n)*w*.92
            if sd==0 and abs(q-door)<.85: continue
            opening(q,h*.60,.40,.50,sd,w,d)
    for sd in(1,3): opening(0,h*.60 if not half else h*.30+.45,.40,.48,sd,w,d); opening(0,h+rise*.30,.28,.32,sd,w,d,False)
    if U(0,1)<.75:
        q=U(-.3,.3)*w; e=pick((-1,1)); s=d*.22; top=h+rise+.35; masonry((q-.25,e*s),(q+.25,e*s),h+rise*.25,top,.46,STONE,.24,.2,.3); boxes([(q,e*s,top+.05)],[(.62,.58,.10)],STONE[0]*1.1); boxes([(q,e*s,top+.11)],[(.30,.28,.08)],DARK)
    if U(0,1)<.35: awning(door+.1,-d/2,1.5,.9,1.95,U(0,1)<.6)
    if U(0,1)<.5: barrel(w/2-.3,-d/2-.38)
    if U(0,1)<.4: crate(-w/2+.35,-d/2-.4,U(.35,.5),0,U(0,1))
def flat(x,y,yaw,w,d,h,upper=True,z=0,top=None):                  # the desert's houses: thick walls, a roof to live on
    at(x,y,yaw,z); c=pick(PLASTER)*U(.86,1.08); boxes([(0,0,h/2)],[(w,d,h)],c); boxes([(0,0,.16)],[(w+.10,d+.10,.32)],c*.80)
    t=.17; q=h+.17
    boxes([(0,-d/2+t/2,q),(0,d/2-t/2,q),(-w/2+t/2,0,q),(w/2-t/2,0,q)],[(w,t,.38),(w,t,.38),(t,d,.38),(t,d,.38)],[c*1.05]*4); boxes([(0,0,h+.012)],[(w-.3,d-.3,.03)],c*U(.72,.86))
    for sx in(-1,1):
        for sy in(-1,1): boxes([(sx*(w/2-t/2),sy*(d/2-t/2),h+.46)],[(.26,.26,.26)],c*1.1)
    n=int(w/.55); boxes([(-w/2+(i+.5)*w/n,-d/2-.10,h-.22) for i in range(n)],[(.09,.30,.09)],shades(WOOD,n))
    door=U(-.25,.25)*w; opening(door,.68,.74,1.36,0,w,d,door=True,arch=True)
    for sd in range(4):
        k=max(1,int((w if sd%2==0 else d)/1.7))
        for i in range(k):
            v=(-.5+(i+.5)/k)*(w if sd%2==0 else d)
            if sd==0 and abs(v-door)<.8: continue
            opening(v,h*.62,.30,.44,sd,w,d,False,True)
    r=U(0,1)
    if top=='dome' or (top is None and r<.28): cyl(0,0,h,h+.35,min(w,d)*.36,c*1.02,20); dome(0,0,h+.33,min(w,d)*.35,[c*1.08,c*1.0],tall=1.0)
    elif upper and r<.68:
        s=pick((-1,1)); w2,d2,h2=w*.5,d*.62,U(1.35,1.7); k=(s*w*.22,d*.14)
        boxes([(k[0],k[1],h+h2/2)],[(w2,d2,h2)],c*1.03); boxes([(k[0],k[1],h+h2+.04)],[(w2+.16,d2+.16,.10)],c*.92); boxes([(k[0]-.1,k[1]-d2/2-.02,h+.55)],[(.42,.08,.95)],DARK)
    if U(0,1)<.6: awning(-door*.6,-d/2,min(w*.55,1.9),1.0,2.0,U(0,1)<.65)
    if U(0,1)<.6: cyl(U(-.3,.3)*w,-d*.25,h,h+.36,.17,RUST[3]*.8,9,.11)
    if U(0,1)<.5: barrel(w/2-.3,-d/2-.4,.9)
    if U(0,1)<.5: cyl(-w/2+.3,-d/2-.34,0,.52,.20,RUST[3]*.8,10,.12)
def tower(x,y,w,h,roof=None,z=0,base=None,banner=False,yaw=0,pen=0):
    b=base or STONE; at(x,y,yaw,z); r=w/2
    q=[(-r,-r),(r,-r),(r,r),(-r,r)]
    for i in range(4): masonry(q[i],q[(i+1)%4],0,h,.30,b)
    boxes([(0,0,h/2)],[(w-.2,w-.2,h)],np.mean(b,0)*.4); e=r+.16; q=[(-e,-e),(e,-e),(e,e),(-e,e)]
    for i in range(4): masonry(q[i],q[(i+1)%4],h-.42,h+.12,.34,b,.27)
    boxes([(0,0,h+.02)],[(w,w,.10)],WOOD[1]*1.2)
    for sd in range(4):
        for f in(.42,.74):
            if h*f>1.2: opening(0,h*f,.17,.62,sd,w+.26,w+.26,False,True)
    if roof=='tile':
        for sx in(-1,1):
            for sy in(-1,1): boxes([(sx*(r-.05),sy*(r-.05),h+.65)],[(.17,.17,1.2)],WOOD[0])
        for i in range(4): merlons(q[i],q[(i+1)%4],h+.12,b,h=.30)
        pyramid(w+.1,h+1.2,w*.62,ROOF)
    else:
        for i in range(4): merlons(q[i],q[(i+1)%4],h+.12,b)
    if banner: hanging(0,-r-.20,h*.86,w*.42,h*.50)
    if pen: flag(0,0,h+(1.2+w*.62 if roof=='tile' else .1),1.5*pen,.9*pen,U(4,18),1.5*pen+.6)
def roundtower(x,y,r,h,roof=False,z=0,pen=0,base=None):
    b=base or STONE; at(x,y,0,z); ring(0,0,r,0,h,.34,b); ring(0,0,r+.17,h-.40,h+.14,.36,b,.27); cyl(0,0,h-.1,h+.05,r,WOOD[1]*1.2,20)
    for a in(-pi/2,-pi/2-.9,-pi/2+.9):
        o=E(cos(a),sin(a),0)
        for f in(.45,.78): boxes([o*(r+.01)+E(0,0,h*f)],[(.17,.10,.58)],DARK,rz(a+pi/2))
    if roof: ring(0,0,r+.02,h+.14,h+.75,.22,b,.3); cone(r+.42,h+.72,r*1.75,ROOF)
    else:
        n=max(7,round(tau*(r+.1)/.95))
        for i in range(n):
            a=i*tau/n; boxes([((r+.02)*cos(a),(r+.02)*sin(a),h+.43)],[(.52,.32,.58)],shades(b,1,.95,1.2),rz(a+pi/2)); boxes([((r+.02)*cos(a),(r+.02)*sin(a),h+.75)],[(.58,.38,.07)],shades(b,1,1.1,1.3),rz(a+pi/2))
    if pen: flag(0,0,h+(.72+r*1.75 if roof else .1),1.5*pen,.9*pen,U(4,18),1.5*pen+.5)
def arch(x,y,z,w,h,yaw=0,depth=.25):                              # a gate that looks south: stones round a dark way in, and its doors
    old=here[:]; at(x,y,yaw,z); n=9; r=w/2; k=h-r
    boxes([(0,.02,k/2)],[(w,depth,k)],DARK)
    for i in range(12): f=(i+.5)/12*pi; boxes([(0,.02,k+r*sin((i+.5)/24*pi))],[(2*r*cos((i+.5)/24*pi),depth,r*pi/48*1.5)],DARK)
    for i in range(n): f=(i+.5)/n*pi; boxes([((r+.17)*cos(f),-depth/2+.02,k+(r+.17)*sin(f))],[(.36,.30,pi*(r+.17)/n*.93)],shades(STONE,1,1.05,1.3),np.array([[cos(f),0,-sin(f)],[0,1,0],[sin(f),0,cos(f)]]))
    for e in(-1,1):
        for j in range(int(k/.36)): boxes([(e*(r+.17),-depth/2+.02,(j+.5)*.36)],[(.36 if j%2 else .5,.30,.33)],shades(STONE,1,1.05,1.3))
        boxes([(e*(r-.10),-depth/2-.42,k*.52)],[(.10,.95,k*.98)],shades(WOOD,1,.9,1.2)); boxes([(e*(r-.17),-depth/2-.42,k*.25),(e*(r-.17),-depth/2-.42,k*.8)],[(.05,.9,.09)],DARK*5)
    here[0],here[1]=old
def well(x,y):
    at(x,y); ring(0,0,.72,0,.62,.24,STONE,.21,.34); cyl(0,0,.1,.36,.5,np.array([.02,.06,.09]),14)
    for e in(-1,1): bar((e*.62,0,.5),(e*.62,0,1.75),.10,WOOD[0])
    at(x,y); gable(1.5,1.2,1.72,ROOF,.14,.8,WOOD[1]); bar((-.6,0,1.35),(.6,0,1.35),.09,WOOD[1])
def fountain(x,y):
    at(x,y); ring(0,0,1.35,0,.42,.26,STONE,.21,.4); cyl(0,0,.05,.30,1.15,np.array([.035,.13,.17]),24); ring(0,0,.42,.1,.95,.2,STONE,.2,.3); cyl(0,0,.95,1.05,.72,SAND[3],16); cyl(0,0,1.05,1.09,.62,np.array([.05,.17,.21]),16); cyl(0,0,1.05,1.6,.13,SAND[0],8); dome(0,0,1.55,.16,[SAND[0]])
def stall(x,y,yaw,own=True):
    at(x,y,yaw); awning(0,.5,1.7,1.25,1.9,own,.35)
    for e in(-.8,.8): bar((e,.5,0),(e,.5,1.95),.07,WOOD[1])
    boxes([(0,-.1,.36)],[(1.5,.7,.72)],shades(WOOD,1,1.2,1.5))
    for i in range(7): cyl(-.6+i*.2,-.12+U(-.16,.16),.72,.72+U(.08,.17),.09,pick(P('c7512b','d79a34','7f9a3a','a8622d','d8c27a'))*1.1,7)
def cart(x,y,yaw):
    at(x,y,yaw); boxes([(0,0,.55)],[(1.6,.85,.08)],WOOD[3]*1.3)
    for e in(-1,1): boxes([(0,e*.42,.74)],[(1.6,.05,.32)],shades(WOOD,1,1.2,1.6)); bar((.8,e*.3,.55),(1.9,e*.22,.42),.06,WOOD[1])
    for ex in(-.35,):
        for e in(-1,1):
            for i in range(10): a=i*tau/10; boxes([(ex+.40*cos(a),e*.52,.42+.40*sin(a))],[(.28,.07,.08)],WOOD[0],np.array([[-sin(a),0,-cos(a)],[0,1,0],[cos(a),0,-sin(a)]]))
            for i in range(3): a=i*pi/3; boxes([(ex,e*.52,.42)],[(.74,.05,.05)],WOOD[1],np.array([[cos(a),0,-sin(a)],[0,1,0],[sin(a),0,cos(a)]]))
    for i in range(5): boxes([(U(-.6,.6),U(-.2,.2),.75)],[(.42,.34,.28)],THATCH[i%4]*1.0,rz(U(0,3)))
def fence(pts):
    at()
    for a,b in zip(pts,pts[1:]):
        L=hypot(b[0]-a[0],b[1]-a[1]); n=max(1,round(L/.9))
        for i in range(n+1): x,y=a[0]+(b[0]-a[0])*i/n,a[1]+(b[1]-a[1])*i/n; boxes([(x,y,.36)],[(.09,.09,.75+U(-.08,.08))],shades(WOOD,1,1.0,1.5))
        for h in(.30,.58): bar((a[0],a[1],h),(b[0],b[1],h+U(-.04,.04)),.055,WOOD[3]*1.2)

def lighthouse(x,y):
    at(x,y)
    for j in range(9): ring(0,0,1.32-.052*j,j*.95,(j+1)*.95,.30,WHITE if j not in(3,4) else SHUT,.32,.5)
    for z_ in(2.2,4.6,6.9): boxes([(0,-1.30+.055*z_,z_)],[(.26,.12,.55)],DARK)
    cyl(0,0,8.5,8.68,1.28,WOOD[1],20); n=14
    for i in range(n): a=i*tau/n; bar((1.18*cos(a),1.18*sin(a),8.68),(1.18*cos(a),1.18*sin(a),9.25),.05,WOOD[0]); b=(i+1)*tau/n; bar((1.18*cos(a),1.18*sin(a),9.22),(1.18*cos(b),1.18*sin(b),9.22),.05,WOOD[0])
    cyl(0,0,8.68,9.75,.58,P('ffe3a0')[0]*1.15,14)
    for i in range(7): a=i*tau/7; bar((.62*cos(a),.62*sin(a),8.68),(.62*cos(a),.62*sin(a),9.78),.07,DARK*4)
    cone(.98,9.72,.95,TILE); flag(0,0,10.7,2.0,1.2,9,2.0)
def boat(x,y,yaw,L=4.4):                                          # a fishing boat pulled up on the land
    at(x,y,yaw); n=14; wood=shades(WOOD,1,1.3,1.7)[0]; band=pick(SHUT+[TILE[0]])
    def rib(t): w=.80*(1-abs(t)**2.6); k=.06+.32*abs(t)**3; g=.68+.28*abs(t)**3; x_=t*L/2; return [(x_,-w,g),(x_*.98,-w*.93,g-.17),(x_*.95,-w*.62,(g+k)*.42),(x_*.92,0,k),(x_*.95,w*.62,(g+k)*.42),(x_*.98,w*.93,g-.17),(x_,w,g)]
    R=[rib(-1+2*i/n) for i in range(n+1)]
    for i in range(n):
        for j in range(6): a,b,c,d=R[i][j],R[i+1][j],R[i+1][j+1],R[i][j+1]; tris(world([a,b,c,a,c,d]),band if j in(0,5) else wood*U(.85,1.12))
        for j in(0,6): bar(R[i][j],R[i+1][j],.07,wood*1.2)
    for dx in(-1.0,.05,1.1): boxes([(dx,0,.52)],[(.24,1.28,.05)],wood*1.25)
    for e in(-1,1): bar((-1.7,e*.22,.60),(1.3,e*.42,.66),.05,wood*1.4)
    barrel(.6,.1,.7,.2)
def palisade(rx,ry,a0,a1,h=2.3):                                  # pointed logs side by side
    at(); L=abs(a1-a0)*pi/180*(rx+ry)/2; n=int(L/.33)
    for i in range(n):
        a=radians(a0+(a1-a0)*(i+.5)/n); x,y=rx*cos(a)+U(-.03,.03),ry*sin(a)+U(-.03,.03); t=h*U(.93,1.07); c=shades(LOGS if kind=='snow' else WOOD,1,.95,1.45)[0]
        cyl(x,y,0,t,.165,c,7); cyl(x,y,t,t+.34,.165,c*1.35,7,.02)
    for z_ in(.75,1.65):
        for i in range(12): a,b=radians(a0+(a1-a0)*i/12),radians(a0+(a1-a0)*(i+1)/12); bar(((rx-.2)*cos(a),(ry-.2)*sin(a),z_),((rx-.2)*cos(b),(ry-.2)*sin(b),z_),.12,WOOD[0])
def lookout(x,y,h=4.2,pen=0):                                     # a wooden tower on four legs
    at(x,y)
    for sx in(-1,1):
        for sy in(-1,1): bar((sx*.95,sy*.95,0),(sx*.75,sy*.75,h),.17,WOOD[1]); bar((sx*.72,sy*.72,h),(sx*.72,sy*.72,h+1.6),.12,WOOD[1])
    for z_ in(1.3,2.7): bar((-.9,-.9,z_-.5),(.9,-.9,z_+.5),.09,WOOD[0]); bar((.9,-.9,z_-.5),(-.9,-.9,z_+.5),.09,WOOD[0]); bar((.9,-.9,z_-.5),(.9,.9,z_+.5),.09,WOOD[0])
    boxes([((i-3)*.29,0,h) for i in range(7)],[(.27,2.0,.09)]*7,shades(WOOD,7,1.1,1.6))
    for e in(-1,1): boxes([(0,e*.96,h+.42),(e*.96,0,h+.42)],[(1.95,.06,.6),(.06,1.95,.6)],shades(WOOD,2,1.0,1.4))
    pyramid(1.7,h+1.6,1.25,ROOF,.35)
    if pen: flag(0,0,h+2.9,1.5*pen,.9*pen,9,1.5*pen+.6)

# ---- living things: the map's own trees, and palms for the desert
def grown(fn,h,cap=False):
    G['parts']=[];G['bunches']={};G['rng']=np.random.default_rng(seed+len(GROWN)*7); state=random.getstate(); random.seed(907+len(GROWN)*199); fn(); G['foliage'](); random.setstate(state)
    v,f,c=zip(*G['parts']); f=np.concatenate([a+k for a,k in zip(f,np.cumsum([0]+[len(q) for q in v[:-1]]))]).astype('i'); v=np.vstack(v); c=np.vstack(c)
    v[:,2]-=v[:,2].min(); v/=v[:,2].max(); c=c*(.24+.76*np.clip(v[:,2:3]*6,0,1))
    me=bpy.data.meshes.new('Grown'); me.vertices.add(len(v)); me.vertices.foreach_set('co',v.astype('f').ravel()); me.loops.add(f.size); me.loops.foreach_set('vertex_index',f.ravel()); me.polygons.add(len(f)); me.polygons.foreach_set('loop_start',np.arange(0,f.size,3,dtype='i')); me.polygons.foreach_set('use_smooth',np.ones(len(f),bool)); me.update()
    a=me.color_attributes.new(name='Dye',type='FLOAT_COLOR',domain='POINT'); a.data.foreach_set('color',np.column_stack((c,np.ones(len(v)))).astype('f').ravel()); me.materials.append(G['mat']); GROWN.append(me); return me
GROWN=[]; living=[]
def palm(i):
    B=props['bark']; limb,tuft,Vec=G['limb'],G['tuft'],type(G['up']); lean=[.10,-.13,.05][i]
    stem=lambda t:Vec((lean*t*t+.012*sin(9*t),.02*sin(5*t),t*.74)); limb([stem(t/9) for t in range(10)],[.040,.031]+[.027+.004*(k%2) for k in range(8)],np.array(pigment('8a6d4c')),9)
    top=stem(1); green=np.array(pigment(['6f8a35','62802f','7d8f3c'][i]))
    for j in range(19):
        a=j*2.399+i; d=Vec((cos(a),sin(a),0)); s=Vec((-sin(a),cos(a),0)); q=j/19; rise=1.15-1.55*q; L=.40*(1-.12*abs(q-.5)); col=green*U(.8,1.25)*(1.15-.4*q)
        path=lambda t:top+L*(d*t*(.62+.38*(1-abs(rise)*.4))+G['up']*(rise*t*.62-.78*t*t))
        limb([path(t) for t in(0,.3,.6,.85,1)],[.010,.007,.005,.003,.001],col*.7,5)
        for k in range(15):
            t=.10+k*.062; p=path(t); f=(path(min(1,t+.05))-path(t-.05)).normalized(); l=.115*(1-(2*t-1.02)**2*.72)
            for e in(-1,1): r=(s*e*.86+f*.60-G['up']*.26); tuft(p+r*l*.5,r*l*.62,.0085,.004,col*U(.75,1.35),1,.10,-l*.2,.35)
    for j in range(9): a=j*2.4; tuft(top+Vec((cos(a)*.05,sin(a)*.05,-.05-.02*(j%3))),Vec((0,0,-.03)),.018,.018,np.array(pigment('a9652a')),1,.3)
def plant(me,x,y,h,z=0):
    o=bpy.data.objects.new('Tree',me); sc.collection.objects.link(o); o.location=(x,y,z); o.scale=(h*U(.92,1.1),)*2+(h,); o.rotation_euler=(0,0,U(0,tau) if me not in PALMS else U(-.5,.5)); living.append((o,x,y,h+z)); return o
PALMS=[]
if desert: PALMS+=[grown(lambda i=i:palm(i),1) for i in range(3)]; TREES=PALMS
elif kind=='snow': TREES=[grown(lambda i=i:G['fir'](i,True),1) for i in(0,1,2)]
elif kind=='swamp': TREES=[grown(lambda i=i:G['bog'](i),1) for i in(0,1,2)]
else: TREES=[grown(lambda i=i:G['oak'](i,'leafy'),1) for i in((0,2,3) if kind!='rock' else (2,))]
PINES=[grown(lambda i=i:G['fir'](i,False),1) for i in(0,2)] if kind in('forest','rock','capital') else TREES if kind=='snow' else []
BUSH=[grown(lambda i=i:(G['fir'](i,True) if kind=='snow' else G['oak'](i,'bush') if not desert and kind!='swamp' else G['heath'](1)),1) for i in(0,1)]

# ---- the guards: Codex's infantryman
bpy.ops.import_scene.gltf(filepath=W+'/art/units/3d/infantry.glb'); src=[o for o in sc.objects if o.type=='MESH' and o.name not in[l[0].name for l in living]][0]; src.rotation_mode='XYZ'; men=[]
def guard(x,y,z,yaw):
    o=src.copy(); sc.collection.objects.link(o); o.location=(x,y,z); o.scale=(1.0,)*3; o.rotation_euler=(0,0,radians(yaw)); men.append(o)

# ---- the plans
used=[]                                                           # what stands where: x, y, yaw, half width, half depth
def free(x,y,yaw,w,d,gap=.35):
    def corners(q,g): a=radians(q[2]); return [(q[0]+cos(a)*i*(q[3]+g)-sin(a)*j*(q[4]+g),q[1]+sin(a)*i*(q[3]+g)+cos(a)*j*(q[4]+g)) for i,j in((-1,-1),(1,-1),(1,1),(-1,1))]
    me=(x,y,yaw,w/2,d/2)
    for q in used:
        if hypot(q[0]-x,q[1]-y)>hypot(q[3],q[4])+hypot(w,d)/2+gap: continue
        A,B=corners(me,gap/2),corners(q,gap/2); apart=False
        for a in(radians(yaw),radians(yaw)+pi/2,radians(q[2]),radians(q[2])+pi/2):
            n=(cos(a),sin(a)); pa=[p[0]*n[0]+p[1]*n[1] for p in A]; pb=[p[0]*n[0]+p[1]*n[1] for p in B]
            if max(pa)<min(pb) or max(pb)<min(pa): apart=True; break
        if not apart: return False
    return True
def hold(x,y,yaw,w,d): used.append((x,y,yaw,w/2,d/2))
def build(x,y,yaw,w,d,h,**k):
    hold(x,y,yaw,w,d)
    if kind=='swamp':                                             # on posts, over the wet ground
        k['z']=z=U(.45,.75); at(x,y,yaw); n=round((w+1.0)/.27)
        boxes([((i-(n-1)/2)*(w+1.0)/n,0,z-.05) for i in range(n)],[((w+1.0)/n-.02,d+1.0,.09)]*n,shades(WOOD,n,1.0,1.5))
        for sx in(-1,0,1):
            for sy in(-1,1): boxes([(sx*w/2,sy*(d/2+.32),z/2)],[(.17,.17,z)],WOOD[0])
    (flat if desert else house)(x,y,yaw,w,d,h,**k)
def settle(n,rx,ry,small=(3.0,4.3),deep=(2.5,3.2),tall=(2.0,2.9),inner=0,mid=(0,0),tries=900):
    made=0
    for _ in range(tries):
        if made>=n: break
        a=U(0,tau); f=U(max(inner,.05),1)**.5; x,y=mid[0]+rx*f*cos(a),mid[1]+ry*f*sin(a); w,d,h=U(*small),U(*deep),U(*tall)
        yaw=math.degrees(atan2(y-mid[1],(x-mid[0])*ry/rx))+90+U(-9,9); yaw=(yaw+90)%180-90                      # along the ring, its door towards the south
        if abs(yaw)>62: yaw+= -90 if yaw>0 else 90
        if free(x,y,yaw,w,d,.32): build(x,y,yaw,w,d,h); made+=1
    return made
def greens(n,rx,ry,tall=(2.6,3.6),lo=0,mid=(0,0),what=None):
    k=0
    for _ in range(n*30):
        if k>=n: break
        a=U(0,tau); f=U(lo,1)**.5; x,y=mid[0]+rx*f*cos(a),mid[1]+ry*f*sin(a)
        if free(x,y,0,1.0,1.0,.1): plant(pick(what or TREES),x,y,U(*tall)); hold(x,y,0,.7,.7); k+=1
def shrubs(n,rx,ry,lo=.3):
    k=0
    for _ in range(n*20):
        if k>=n: break
        a=U(0,tau); f=U(lo,1)**.5; x,y=rx*f*cos(a),ry*f*sin(a)
        if free(x,y,0,.5,.5,.05): plant(pick(BUSH),x,y,U(.45,.85)); k+=1
def crops(x,y,yaw,w,d,col):
    hold(x,y,yaw,w,d); at(x,y,yaw); boxes([(0,0,.03)],[(w,d,.07)],P('7c5a3a')[0]*.8); rows=int(d/.48)
    for j in range(rows):
        v=-d/2+(j+.5)*d/rows; boxes([(0,v,.10)],[(w-.15,.26,.10)],P('6b4b30')[0]*.8); n=int(w/.26)
        c=[(-w/2+.15+(i+.5)*(w-.3)/n,v+U(-.04,.04),.22) for i in range(n)]; boxes(c,[(.17,.17,U(.2,.34)) for _ in c],shades(col,n,.7,1.3),np.array([rz(U(0,3)) for _ in c]))
road=[]; inside=lambda x,y:0.0
WALLH=3.6
if kind=='capital':
    rx,ry=16.6,12.0; N=10; corner=[]
    for i in range(N):
        a=-pi/2+(i+.5)*tau/N; corner.append((rx*cos(a)*U(.96,1.04),ry*sin(a)*U(.96,1.04)))
    gate=(( corner[0][0]+corner[-1][0])/2,(corner[0][1]+corner[-1][1])/2); gx,gy=gate
    for i in range(N):
        p,q=np.array(corner[i]),np.array(corner[(i+1)%N])
        def curtain(p,q):
            at(); masonry(p,q,0,WALLH,1.0,STONE); d=(q-p)/np.linalg.norm(q-p); o=np.array([d[1],-d[0]]); merlons(p,q,WALLH,STONE,shift=.33); n=int(np.linalg.norm(q-p)/.42); a=atan2(d[1],d[0])
            boxes([tuple(p+(q-p)*(k+.5)/n)+(WALLH+.02,) for k in range(n)],[(.40,.98,.06)],shades(STONE,n,.85,1.05)*.95,rz(a)); m=(p+q)/2-o*.38; boxes([(m[0],m[1],WALLH+.16)],[(np.linalg.norm(q-p),.18,.26)],STONE[1],rz(a))
        if i==N-1: d=(q-p)/np.linalg.norm(q-p); g=np.array(gate); curtain(p,g-d*1.5); curtain(g+d*1.5,q)
        else: curtain(p,q)
        m=(p+q)/2; hold(m[0],m[1],math.degrees(atan2(*(q-p)[::-1])),np.linalg.norm(q-p),1.6)
    for i,(x,y) in enumerate(corner): roundtower(x,y,1.5,5.5 if i not in(0,N-1) else 5.0,roof=i in(1,3,6,8),pen=.8 if i in(2,7) else 0); hold(x,y,0,3.2,3.2)
    tower(gx-2.45,gy-.15,2.6,6.5,banner=True,pen=.85); tower(gx+2.45,gy-.15,2.6,6.5,banner=True,pen=.85); hold(gx,gy,0,7.4,3.0)
    at(gx,gy); masonry((-1.2,-.35),(1.2,-.35),3.2,5.0,.5,STONE); masonry((-1.2,.6),(1.2,.6),0,5.0,.5,STONE); boxes([(0,.1,5.0)],[(2.5,1.5,.12)],STONE[1]); merlons((-1.2,-.5),(1.2,-.5),5.05,STONE); arch(gx,gy-.45,0,2.1,3.2)
    # the keep, on its own stone step, behind the square
    kx,ky=.4,5.3; hold(kx,ky,0,9.6,7.4); at(kx,ky)
    for q in(((-4.4,-3.1),(4.4,-3.1)),((4.4,-3.1),(4.4,3.1)),((4.4,3.1),(-4.4,3.1)),((-4.4,3.1),(-4.4,-3.1))): masonry(*q,0,.75,.4,STONE)
    boxes([(0,0,.70)],[(8.7,6.1,.12)],SAND[1]*.95)
    for i in range(4): boxes([(0,-3.35-.30*i,.62-.17*i-.08)],[(2.8,.36,.18)],shades(SAND,1,1.0,1.2))
    at(kx,ky,0,.75); hw,hd,hh=6.4,4.8,5.3; q=[(-hw/2,-hd/2),(hw/2,-hd/2),(hw/2,hd/2),(-hw/2,hd/2)]
    for i in range(4): masonry(q[i],q[(i+1)%4],0,hh,.36,STONE); merlons(q[i],q[(i+1)%4],hh,STONE)
    boxes([(0,0,hh/2)],[(hw-.2,hd-.2,hh-.05)],SAND[4]*.5); boxes([(0,0,hh-.02)],[(hw-.3,hd-.3,.08)],SAND[1])
    ring(0,.1,1.95,hh,hh+1.0,.3,STONE,.3,.45); dome(0,.1,hh+.95,1.9,[CREAM[2]*.98,CREAM[2]*.92],tall=.95)
    for k in range(8): a=k*tau/8+.39; boxes([(1.97*cos(a),.1+1.97*sin(a),hh+.52)],[(.34,.12,.52)],DARK,rz(a+pi/2))
    arch(kx,ky-hd/2-.12,.75,1.45,2.5); at(kx,ky,0,.75)
    for e in(-1,1):
        hanging(e*1.85,-hd/2-.20,hh*.92,.95,3.0)
        for z_ in(1.4,3.2): opening(e*2.75,z_,.28,.62,0,hw+.3,hd+.3,False,True)
    for sd in(1,3):
        for v in(-1.1,1.1): opening(v,2.9,.30,.70,sd,hw+.3,hd+.3,False,True)
    for e in(-1,1): tower(kx+e*3.3,ky-2.1,1.8,7.3,z=0,roof='tile' if e>0 else None)
    tower(kx-2.7,ky+2.0,2.7,11.0,roof='tile',pen=1.6); tower(kx+3.0,ky+2.0,2.0,8.3,roof='tile')
    fountain(gx+.2,-2.5); hold(gx+.2,-2.5,0,4.4,3.6)
    for s in((-2.5,-1.4,40),(2.9,-1.5,-35),(-2.4,-4.2,140),(2.7,-4.0,-150)): stall(*s,own=True); hold(s[0],s[1],s[2],1.9,1.7)
    hold(gx,-7.4,0,1.9,6.4)
    print('CITY houses',settle(26,rx-2.0,ry-2.0,(3.0,4.3),(2.5,3.1),(2.3,3.3),.02,tries=5000),settle(14,rx-1.9,ry-1.9,(2.3,2.9),(2.0,2.4),(1.9,2.6),.02,tries=5000)); greens(10,rx-1.7,ry-1.7,(2.2,3.0))
    road=[(gx,-2.5),(gx,gy),(gx+.6,gy-4),(gx+2.4,gy-7)]
    for x,y,yaw in((-8.6,-13.4,9),(9.2,-13.5,-10),(15.4,-10.6,-38),(-14.8,-10.6,35),(-12.0,-12.6,25)):
        w,d=U(3.0,3.8),U(2.5,2.9)
        if free(x,y,yaw,w,d): build(x,y,yaw,w,d,U(1.9,2.3))
    crops(-4.4,-15.0,4,4.0,2.3,P('9aa53c','7f9434')); fence([(-6.6,-16.4),(-2.2,-16.2),(-2.2,-13.8)]); cart(5.0,-14.0,160); hold(5.0,-14.0,0,2.4,1.6)
    hold(gx+.3,-ry-3.0,0,9.6,6.0); greens(16,19.8,15.3,(2.6,3.6),.82); greens(10,19.6,15.0,(3.0,4.0),.84,what=PINES); shrubs(34,19.8,15.4,.80)
    for i in range(N):                                            # who watches from the wall
        p,q=np.array(corner[i]),np.array(corner[(i+1)%N])
        for f in((.5,) if i!=N-1 else ()): m=p+(q-p)*f; guard(m[0]*.985,m[1]*.985,WALLH+.05,math.degrees(atan2(m[1],m[0]))+90)
    for e in(-1,1): guard(gx+e*1.45,gy-1.75,0,U(-8,8)); guard(kx+e*1.2,ky-4.9,0,U(-8,8))
    size=(20.6,16.4); inside=lambda x,y:(x/rx)**2+(y/ry)**2
else:
    rx,ry=dict(forest=(9.6,7.2),plains=(10.4,7.6),coast=(10.0,7.4),sand=(10.0,7.4),red=(9.8,7.2),rock=(7.6,5.8),snow=(7.6,5.8),swamp=(8.6,6.6))[kind]
    hx,hy=dict(forest=(-.6,1.6),plains=(1.0,1.8),coast=(.9,1.7),sand=(-.8,1.7),red=(.8,1.6),rock=(-.4,1.4),snow=(.6,1.4),swamp=(-.5,1.5))[kind]
    # the hall of the town, with its tower and the owner's flag
    if desert:
        hold(hx,hy,0,6.4,5.0); at(hx,hy); w,d,h=4.4,3.6,3.2
        for q in(((-w/2,-d/2),(w/2,-d/2)),((w/2,-d/2),(w/2,d/2)),((w/2,d/2),(-w/2,d/2)),((-w/2,d/2),(-w/2,-d/2))): masonry(*q,0,h,.34,STONE); merlons(*q,h,STONE,h=.42,w=.42,gap=.36)
        boxes([(0,0,h-.03)],[(w,d,.1)],CLAY[1]*.9); boxes([(0,0,h/2)],[(w-.2,d-.2,h-.1)],SAND[4]*.5); cyl(.2,.2,h,h+.5,1.38,CLAY[0],24); dome(.2,.2,h+.45,1.34,[CREAM[0]*.95,CREAM[1]*.95],tall=1.02); arch(hx,hy-d/2-.12,0,1.25,2.1); at(hx,hy)
        for e in(-1,1): hanging(e*1.55,-d/2-.18,h*.88,.66,1.75)
        tower(hx-2.6,hy+1.2,1.9,6.6,pen=1.35); tower(hx+2.5,hy-1.0,1.6,4.3)
    else:
        hold(hx,hy,0,6.6,4.8)
        house(hx+.5,hy,0,4.8,3.5,3.4,base=STONE[3]*.9 if kind!='coast' else WHITE[1]); at(hx+.5,hy)
        for e in(-1,1): hanging(e*1.75,-1.84,3.0,.62,1.6)
        if kind=='coast': lighthouse(hx-3.0,hy+.4)
        elif kind=='swamp': lookout(hx-2.95,hy+.3,4.6,pen=1.35)
        else: tower(hx-2.75,hy+.3,2.1,6.4,roof='tile',pen=1.35)
    wx,wy=hx+.3,hy-4.3; well(wx,wy); hold(wx,wy,0,3.4,3.0)
    for s in((wx-2.1,wy+.5,35),(wx+2.2,wy+.3,-30)): stall(*s,own=True); hold(s[0],s[1],s[2],1.8,1.6)
    hold(wx,wy-2.6,0,1.7,2.6)
    n=dict(forest=12,plains=14,coast=14,sand=14,red=13,rock=9,snow=9,swamp=9)[kind]; print('CITY houses',settle(n//2,rx-1.1,ry-1.1,(2.9,3.9),(2.4,3.0),(2.0,2.8),.05,tries=3000),settle(n//2+2,rx-.9,ry-.9,(2.2,2.8),(1.9,2.4),(1.8,2.4),.05,tries=5000))
    road=[(wx,wy),(wx+.2,-ry),(wx+1.5,-ry-3.5)]
    if kind in('forest','plains'):
        c=P('c9a43c','b8923a') if kind=='plains' else P('8a9c3c','75903a')
        for x,y,yaw,w,d in((rx+.9,-2.6,-8,3.0,2.8),(-rx-.7,-3.4,12,2.9,2.4),(-rx+2.2,-ry-.9,4,3.6,2.0)):
            if free(x,y,yaw,w,d,.2): crops(x,y,yaw,w,d,c)
        fence([(rx-.9,-4.5),(rx+2.6,-4.9),(rx+2.8,-.9)])
    if kind=='coast':
        for x,y,yaw in((rx+.7,-3.0,-24),(-rx-.4,-3.8,28),(-rx+2.6,-ry-1.0,8)):
            if free(x,y,yaw,4.0,1.9,.2): hold(x,y,yaw,4.0,1.9); boat(x,y,yaw)
    if kind=='swamp':
        palisade(9.6,7.5,-166,-99); palisade(9.6,7.5,-71,-14); hold(-6.4,-5.8,38,6.6,1.0); hold(6.8,-5.5,-40,6.4,1.0); hold(-9.2,-2.4,75,3.2,1.0); hold(9.3,-2.2,-75,3.2,1.0)
        for a in(-101,-69): lookout(9.6*cos(radians(a)),7.5*sin(radians(a)),2.9); hold(9.6*cos(radians(a)),7.5*sin(radians(a)),0,2.2,2.2)
        for a in(-93,-77): guard(9.0*cos(radians(a)),7.5*sin(radians(a))-1.1,0,0)
    if kind in('rock','snow'):
        for i in range(9):                                        # a wall of rough stones on the side of the pass
            a=radians(-150+i*15); b=radians(-150+(i+1)*15)
            if i==4: continue
            at(); p,q=(8.4*cos(a),6.6*sin(a)),(8.4*cos(b),6.6*sin(b)); masonry(p,q,0,1.7,.6,GREY); merlons(p,q,1.7,GREY,h=.4,shift=.1); hold((p[0]+q[0])/2,(p[1]+q[1])/2,math.degrees(atan2(q[1]-p[1],q[0]-p[0])),2.3,.9)
        for a in(-157,-82.5,-97.5,-10): roundtower(8.4*cos(radians(a)),6.6*sin(radians(a)),.95,2.7); hold(8.4*cos(radians(a)),6.6*sin(radians(a)),0,2,2)
        for a in(-75,-105): guard(7.4*cos(radians(a)),6.6*sin(radians(a))-1.2,0,0)
    hold(wx+.3,-ry+.2,0,8.6,5.4); cart(wx+3.2,-ry-.2,25); greens(dict(forest=11,plains=9,coast=8,sand=11,red=8,rock=4,snow=5,swamp=9)[kind],rx+1.4,ry+1.2,(2.6,3.5) if not desert else (3.0,4.3),.25)
    if PINES: greens(9,rx+1.6,ry+1.4,(2.9,3.9),.7,what=PINES)
    shrubs(20,rx+1.8,ry+1.6,.55)
    for e in(-1,1): guard(hx+e*1.1+(0 if desert else .5),hy-2.9,0,U(-8,8))
    guard(wx+1.3,-ry-1.0,0,20); guard(wx-.9,-ry-1.1,0,-12)
    size=(rx+2.6,ry+2.4); inside=lambda x,y:(x/(rx+.3))**2+(y/(ry+.3))**2
src.hide_render=True; at()

# ---- the heap becomes one mesh
v=np.vstack(V); c=np.vstack(C).copy(); m=np.concatenate(M); print('CITY triangles',len(m),'in %.1f s'%(time.time()-t0),flush=True)
c*=(.70+.30*np.clip(v[:,2:3]/.9,0,1))                             # dust and damp at the foot of every wall
me=bpy.data.meshes.new('City'); me.vertices.add(len(v)); me.vertices.foreach_set('co',v.astype('f').ravel()); me.loops.add(len(v)); me.loops.foreach_set('vertex_index',np.arange(len(v),dtype='i')); me.polygons.add(len(m)); me.polygons.foreach_set('loop_start',np.arange(0,len(v),3,dtype='i')); me.polygons.foreach_set('material_index',m.astype('i')); me.update()
a=me.color_attributes.new(name='Dye',type='FLOAT_COLOR',domain='POINT'); a.data.foreach_set('color',np.column_stack((c,np.ones(len(v)))).astype('f').ravel())
stone=G['mat'].copy(); stone.name='City'
for n in stone.node_tree.nodes:
    if n.type=='TEX_NOISE': n.inputs['Scale'].default_value=5.2; n.inputs['Detail'].default_value=5; n.inputs['Roughness'].default_value=.68
    if n.type=='MAP_RANGE': n.inputs['To Min'].default_value=.66; n.inputs['To Max'].default_value=1.30
    if n.type=='BUMP': n.inputs['Distance'].default_value=.035; n.inputs['Strength'].default_value=.42
owner=bpy.data.materials.new('Owner cloth'); nt=owner.node_tree; owner.use_nodes=True; nt=owner.node_tree; nt.nodes.clear(); d=nt.nodes.new('ShaderNodeBsdfDiffuse'); d.inputs[0].default_value=(.42,.42,.42,1); tr=nt.nodes.new('ShaderNodeBsdfTranslucent'); tr.inputs[0].default_value=(.42,.42,.42,1); mx=nt.nodes.new('ShaderNodeMixShader'); mx.inputs[0].default_value=.3; nt.links.new(d.outputs[0],mx.inputs[1]); nt.links.new(tr.outputs[0],mx.inputs[2]); nt.links.new(mx.outputs[0],nt.nodes.new('ShaderNodeOutputMaterial').inputs[0])
gold=bpy.data.materials.new('Gold'); gold.use_nodes=True; b=gold.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(.62,.38,.08,1); b.inputs['Metallic'].default_value=.6; b.inputs['Roughness'].default_value=.4
for q in(stone,owner,stone,gold): me.materials.append(q)
city=bpy.data.objects.new('City',me); sc.collection.objects.link(city)

# ---- the trodden ground under it: opaque in the streets, gone into the map's own ground further out
gw,gd=size; nx,ny=int(gw*2*5),int(gd*2*5); X,Y=np.meshgrid(np.linspace(-gw,gw,nx),np.linspace(-gd,gd,ny))
def soft(f,k):
    q=rng.normal(size=(int(2*gd/f)+4,int(2*gw/f)+4)); i,j=(Y+gd)/f+1,(X+gw)/f+1; a,b=i.astype(int),j.astype(int); s,t=i-a,j-b; s,t=s*s*(3-2*s),t*t*(3-2*t); return k*((q[a,b]*(1-t)+q[a,b+1]*t)*(1-s)+(q[a+1,b]*(1-t)+q[a+1,b+1]*t)*s)
n=soft(3.1,.5)+soft(1.3,.30)+soft(.5,.2); fine=soft(.42,.5)+soft(.22,.5)
r=np.sqrt(np.array(inside(X,Y))); edge=dict(capital=1.10).get(kind,1.02); alpha=np.clip((edge-r+.075*n)/.20,0,1)
way=np.full(X.shape,9.)
for p,q in zip(road,road[1:]):
    p,q=np.array(p),np.array(q); d=q-p; t=np.clip(((X-p[0])*d[0]+(Y-p[1])*d[1])/(d@d),0,1); way=np.minimum(way,np.hypot(X-p[0]-t*d[0],Y-p[1]-t*d[1]))
tail=np.clip((1.0-np.hypot(X/gw,Y/gd))/.16,0,1); path=np.clip((1.15-way+.22*n)/.5,0,1); alpha=np.maximum(alpha,path*tail*.92)*np.clip((1.02-np.maximum(abs(X)/gw,abs(Y)/gd))/.10,0,1)
soil=dict(capital=('9c8059','84694a','b49a70'),forest=('8d7450','75603f','a38a62'),plains=('a58a5c','8d7348','b9a074'),coast=('b1976a','967c53','cdb68c'),snow=('ccd9e8','aebdd0','a79d8e'),swamp=('57492f','43381f','8a7450'),sand=('d3b077','bd9860','e0c390'),red=('c1734a','a95f3c','d18d63'),rock=('948a78','7c7364','aaa08d'))[kind]; s0,s1,s2=[q*1.1 for q in P(*soil)]
g=np.clip(.5+.45*n+.35*fine,0,1)[...,None]; col=(s1*(1-g)+s0*g)*(1+.16*fine[...,None]); col=col*(1-path[...,None]*.75)+s2*path[...,None]*.75*(1+.12*fine[...,None])
if not desert: grass=P(dict(snow='e2ebf5',swamp='4c5428').get(kind,'66752f'))[0]; k=(np.clip((n-.35)*2.2,0,.75)*(1-path))[...,None]; col=col*(1-k)+grass*(1+.3*fine[...,None])*k
gv=np.stack([X,Y,np.full(X.shape,.012)],-1).reshape(-1,3); idx=np.arange(nx*ny).reshape(ny,nx); gf=np.stack([idx[:-1,:-1],idx[:-1,1:],idx[1:,1:],idx[1:,:-1]],-1).reshape(-1,4)
gm=bpy.data.meshes.new('Ground'); gm.vertices.add(len(gv)); gm.vertices.foreach_set('co',gv.astype('f').ravel()); gm.loops.add(gf.size); gm.loops.foreach_set('vertex_index',gf.astype('i').ravel()); gm.polygons.add(len(gf)); gm.polygons.foreach_set('loop_start',np.arange(0,gf.size,4,dtype='i')); gm.update()
a=gm.color_attributes.new(name='Dye',type='FLOAT_COLOR',domain='POINT'); a.data.foreach_set('color',np.column_stack((np.clip(col.reshape(-1,3),0,1),alpha.ravel())).astype('f').ravel())
dirt=stone.copy(); dirt.name='Ground'; nt=dirt.node_tree; o=next(n for n in nt.nodes if n.type=='OUTPUT_MATERIAL'); s=o.inputs[0].links[0].from_socket; at_=next(n for n in nt.nodes if n.type=='ATTRIBUTE'); mx=nt.nodes.new('ShaderNodeMixShader'); nt.links.new(at_.outputs['Alpha'],mx.inputs[0]); nt.links.new(nt.nodes.new('ShaderNodeBsdfTransparent').outputs[0],mx.inputs[1]); nt.links.new(s,mx.inputs[2]); nt.links.new(mx.outputs[0],o.inputs[0]); gm.materials.append(dirt)
ground=bpy.data.objects.new('Ground',gm); sc.collection.objects.link(ground)
if not desert or True:                                            # flat stones in the road and in the square
    k=[];z=[]
    for i in range(ny):
        for j in range(nx):
            if way[i,j]<.95 and r[i,j]<1.05 and rng.random()<.42: k.append((X[i,j]+U(-.08,.08),Y[i,j]+U(-.08,.08),.02)); z.append((U(.16,.30),U(.14,.24),.05))
    if k:
        old=len(V); boxes(k,z,shades(STONE if kind!='swamp' else WOOD,len(k),.62,.98) if kind!='swamp' else shades(WOOD,len(k),1.1,1.7),np.array([rz(U(0,3)) for _ in k])); v2,c2=V[-1],C[-1]
        cm=bpy.data.meshes.new('Cobbles'); cm.vertices.add(len(v2)); cm.vertices.foreach_set('co',v2.astype('f').ravel()); cm.loops.add(len(v2)); cm.loops.foreach_set('vertex_index',np.arange(len(v2),dtype='i')); cm.polygons.add(len(v2)//3); cm.polygons.foreach_set('loop_start',np.arange(0,len(v2),3,dtype='i')); cm.update(); a=cm.color_attributes.new(name='Dye',type='FLOAT_COLOR',domain='POINT'); a.data.foreach_set('color',np.column_stack((c2,np.ones(len(v2)))).astype('f').ravel()); cm.materials.append(stone); cobbles=bpy.data.objects.new('Cobbles',cm); sc.collection.objects.link(cobbles)

# ---- pictures
bpy.ops.mesh.primitive_plane_add(size=160); floor=bpy.context.object; floor.is_shadow_catcher=True
things=[city]+[l[0] for l in living]+men
S,K=sin(radians(51)),cos(radians(51)); PPM=18 if draft else 34
top=v[::7]; X1=np.concatenate([top[:,0]+1.446*top[:,2],[l[1]+1.446*l[3]+.6*l[3] for l in living],[gw]]); Y1=np.concatenate([top[:,1]*S+top[:,2]*K,(top[:,1]+.527*top[:,2])*S,[l[2]*S+l[3]*K+.48*l[3]*S for l in living],[gd*S]])
X0=np.concatenate([top[:,0],[l[1]-.5*l[3] for l in living],[-gw]]); Y0=np.concatenate([top[:,1]*S,[l[2]*S-.4*l[3] for l in living],[-gd*S]])
x0,x1,y0,y1=X0.min()-.4,X1.max()+.5,Y0.min()-.4,Y1.max()+.4
r=sc.render; r.resolution_x,r.resolution_y=round((x1-x0)*PPM),round((y1-y0)*PPM); x1,y1=x0+r.resolution_x/PPM,y0+r.resolution_y/PPM
from mathutils import Vector
cam.data.sensor_fit='HORIZONTAL'; cam.data.ortho_scale=x1-x0; cam.location=cam.rotation_euler.to_matrix()@Vector(((x0+x1)/2,(y0+y1)/2,60)); cam.data.clip_end=300
def go(k): r.filepath=f'{out}/{kind}-{k}.png'; q=time.time(); bpy.ops.render.render(write_still=True); print(f'CITY {kind}-{k} {r.resolution_x}x{r.resolution_y} in {time.time()-q:.1f} s',flush=True)
floor.hide_render=True; go('body')
floor.hide_render=False; ground.hide_render=True; cobbles.hide_render=True
for o in things: o.visible_camera=False
cy.samples=min(samples,24); go('shadow'); floor.hide_render=True
for o in things: o.visible_camera=True
for q in {s.material for o in things for s in o.material_slots if s.material}:
    own=q.name.startswith('Owner'); nt=q.node_tree; nt.nodes.clear(); e=nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(float(own),)*3+(1,); nt.links.new(e.outputs[0],nt.nodes.new('ShaderNodeOutputMaterial').inputs[0])
sc.view_settings.view_transform='Raw'; cy.samples=16; cy.use_denoising=False; go('mask')
json.dump(dict(ppm=PPM,x0=x0,y0=y0,x1=x1,y1=y1,size=size),open(f'{out}/{kind}.json','w')); print('CITY done in %.0f s'%(time.time()-t0))
