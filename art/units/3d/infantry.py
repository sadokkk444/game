"""Blender 5.3. From this directory, run atlas.py first, then:
blender -b -t 6 --factory-startup --python-exit-code 1 -P infantry.py -- final
Run proof.py last. Use 'study' or 'game' in place of 'final' for small tests.
"""
import sys,runpy,struct,json
from pathlib import Path
from math import *
import bpy,bmesh
from mathutils import Vector as V, Matrix
sys.dont_write_bytecode=True
root=Path(__file__).resolve().parent
work=root/'_study'
props=runpy.run_path(str(root.parents[1]/'map/fantasy/3d/props/build-props.py'))
mode=sys.argv[-1]
final=mode=='final'
props['setup'](48 if final else 9)
scene=bpy.context.scene
cam=scene.camera
Z=V((0,0,1))
X=V((1,0,0))
Y=V((0,1,0))
def init(high):
    global hi,vs,fs,uvs,mats,flat
    hi=high
    vs=[]; fs=[]; uvs=[]; mats=[]; flat=[]
def point(p):
    vs.append(tuple(p))
    return len(vs)-1
def face(ids,t,uv,smooth=True):
    fs.append(ids)
    mats.append(1 if t in (8,9,10,15) else (2 if t in (4,5,12,13) else 0))
    flat.append(not smooth)
    for u,v in uv:
        uvs.append(((t%4+.014+.972*u)/4,1-(t//4+.014+.972*v)/4))
def interp(rows,t):
    z=t*(len(rows)-1)
    i=min(int(z),len(rows)-2)
    s=z-i
    a,b,c,d=[rows[max(0,min(len(rows)-1,i+k))] for k in (-1,0,1,2)]
    return [x+(y-x)*s if not hi else x+.5*s*((y-w)+s*(2*w-5*x+4*y-h+s*(3*(x-y)+h-w))) for w,x,y,h in zip(a,b,c,d)]
def sheet(fn,n,m,t,wrap=False,caps=False,rev=False,tex=None):
    cols=n if wrap else n+1
    rings=[[point(fn(i/n,j/m)) for i in range(cols)] for j in range(m+1)]
    for j in range(m):
        for i in range(n):
            ids=[(i,j),(i+1,j),(i+1,j+1),(i,j+1)]
            if rev: ids.reverse()
            face([rings[b][a%cols] for a,b in ids],t,[(tex(a/n,b/m) if tex else (a/n,1-b/m)) for a,b in ids])
    if caps:
        for end,row in enumerate((rings[0],rings[-1])):
            ids=list(range(n))
            if bool(end)==rev: ids.reverse()
            face([row[i] for i in ids],t,[(.5+.45*cos(tau*i/n),.5+.45*sin(tau*i/n)) for i in ids],False)
def loft(rows,t,n=10,warp=None,transform=None,tex=None):
    # horizontal contour sections: height, centre x/y, transverse and sagittal radii
    def fn(u,v):
        a=u*tau
        z,x,y,w,d=interp(rows,v)
        p=V((x-w*sin(a),y+d*cos(a),z))
        if warp: p=warp(p,a,v)
        return transform(p) if transform else p
    sheet(fn,n*(4 if hi else 1),(len(rows)-1)*(3 if hi else 1),t,True,True,tex=tex)
def bar(start,end,sections,t,n=8,axis=None,warp=None):
    a,b=V(start),V(end)
    w=(b-a).normalized()
    i=V(axis) if axis is not None else (X if abs(w.x)<.89 else Y)
    j=w.cross(i).normalized()
    i=j.cross(w)
    rows=[(s[0],0,0,s[1],s[-1]) for s in sections]
    def transform(p):
        return a.lerp(b,p.z)+i*p.x+j*p.y
    loft(rows,t,n,warp,transform)
def rod(a,b,r,t,n=7,r2=None):
    bar(a,b,[(0,r),(1,r2 if r2 is not None else r)],t,n)
def oval(c,r,t,n=8,k=5,axis=Z,side=None):
    c=V(c); w=V(axis).normalized()*r[2]
    rows=[]
    for j in range(k):
        a=(j/(k-1)-.5)*2.78
        rows.append(((1+sin(a))/2,r[0]*cos(a),r[1]*cos(a)))
    bar(c-w,c+w,rows,t,n,side)
def bead(p,r,t=5):
    oval(p,(r,r,r),t,6 if hi else 4,4 if hi else 3)
def tube(path,r,t,n=6,ratio=1,normal=None,close=False):
    # Swept cord, strapping or welt
    pts=list(map(V,path))
    rows=[]
    for i,p in enumerate(pts):
        f=(pts[(i+1)%len(pts) if close else min(i+1,len(pts)-1)]-pts[i-1 if close else max(i-1,0)]).normalized()
        A=V(normal) if normal is not None else (X if abs(f.x)<.9 else Y)
        B=f.cross(A).normalized()
        rows.append((p,B.cross(f),B))
    if close: rows.append(rows[0])
    def fn(u,v):
        p,x,y=rows[round(v*(len(rows)-1))]
        return p+r*(x*cos(tau*u)*ratio+y*sin(tau*u))
    sheet(fn,n*(2 if hi else 1),len(rows)-1,t,True,not close,tex=lambda u,v:(v,u))
def wrinkle(p,a,v):
    f=sin(v*pi)
    h=(.006*sin(22*v+2*sin(2*a)+a)+.004*sin(33*v-3*sin(3*a)))*f
    return p+V((-sin(a),cos(a),.35))*h
def legs():
    for s in (-1,1):
        x=s*.185
        y=s*-.064
        # Heel to toe, feet set at different angles
        def foot(p):
            return V((x,y,0))+Matrix.Rotation(s*(.26 if s==1 else .43),3,'Z')@p
        loft([(0,0,-.058,.069,.146),(.017,0,-.06,.077,.156),(.032,0,-.06,.076,.155)],14,10,transform=foot)
        loft([(.024,0,-.06,.075,.154),(.052,0,-.06,.076,.155),(.079,0,-.05,.073,.14),(.112,0,-.021,.064,.108),(.157,0,0,.058,.073),(.19,0,0,.065,.07)],2,10,wrinkle,foot)
        loft([(.128,x,y,.064,.071),(.185,x,y,.061,.069),(.23,x,y+.006,.068,.077),(.318,x-.009*s,y+.017,.081,.093),(.395,x-.018*s,y+.015,.078,.087),(.435,x-.02*s,y,.073,.08)],2,9,wrinkle)
        for z,w,d in [(.145,.069,.082),(.205,.069,.077),(.362,.089,.1)]:
            loft([(z-.016,x-s*.008,y+.008,w,d),(z+.016,x-s*.008,y+.008,w*.98,d*.98)],1,9)
        loft([(.322,x-.01*s,y+.01,.098,.11),(.404,x-.018*s,y+.008,.084,.098),(.425,x-.018*s,y,.089,.092)],1,10,lambda p,a,v:p+Z*(.023*cos(a)+.012*sin(a*3))* (1-v))
        knee=V((s*.15,y-.02,.512))
        hip=V((s*.102,0,.933))
        bar((s*.166,y,.38),hip,[(0,.07),(.21,.097),(.31,.094),(.48,.105),(.77,.12),(1,.112)],14,10,warp=wrinkle)
        for z in (.446,.563):
            rod((s*.151,y-.015,z-.017),(s*.151,y-.015,z+.017),.1,1,9)
        oval(knee-Y*.068,(.087,.046,.098),12,8,5)
        oval(knee-Y*.083,(.076,.043,.083),4,7,4)
        if hi:
            for k in (-1,1):
                bead(knee+V((.066*k,-.104,0)),.008)
        for z,w in [(.151,.068),(.358,.088)]:
            p=V((x+s*w*.52,y-w*.81,z))
            oval(p,(.022,.009,.019),5,6,3)
            if hi:
                oval(p-Y*.007,(.015,.005,.012),14,6,3)
                for i in range(10):
                    a=i*.21-1
                    bead((x+w*sin(a)-.009*s,y-w*cos(a)*1.11,z+.008),.0026,5)
        if hi:
            for z in (.031,.096):
                path=[foot(V((.075*sin(a*.12),-.06-.151*cos(a*.12),z if z<.04 else z-.032*cos(a*.12)))) for a in range(-15,16)]
                tube(path,.0026,1,4,normal=Z)
def surcoat():
    # Mail hauberk and the open, weighted skirts of the surcoat
    def hem(p,a,v):
        d=(.007*sin(13*a+v*4)+.004*sin(8*a-v*2))*(1-v)
        return p+V((-sin(a)*d,cos(a)*d,(.019*sin(6*a+.4)+.032*cos(2*a))*(1-v)))
    loft([(.604,0,0,.266,.177),(.8,0,0,.228,.16),(.98,0,0,.185,.13),(1.08,0,0,.18,.138)],3,20,hem)
    for s in (-1,1):
        def panel(u,v):
            a=(.29-.235*v)*((1-u)**4)+u*(pi-.09)
            c=cos(a)
            f=.017*sin(14*a+v*2+s)+.009*sin(6*a-v*3)
            w=.308-.112*v+f*(1-.68*v)
            z=.593+v*.427+(.063*cos(3*a+.55)+.017*sin(11*a+s))*(1-v)**2
            return V((s*w*sin(a),-(.226-.081*v+f*(1-.7*v))*c-.018*(1-v),z))
        sheet(panel,74 if hi else 16,20 if hi else 5,9,rev=s<0)
        for edge in [0,1]:
            count=72 if hi else (13 if edge else 5)
            tube([panel(i/count,0) if edge else panel(0,i/count) for i in range(count+1)],.009 if edge else .013,13,5,normal=Z if edge else X)
    loft([(.942,0,0,.189,.137),(1.042,0,0,.188,.144),(1.135,0,-.004,.203,.157),(1.265,0,-.009,.233,.17),(1.366,0,.002,.244,.15),(1.448,0,.012,.194,.12),(1.507,0,0,.103,.112)],3,16)
    # Shaped leather cuirass, diagonal baldric and crossed harness
    loft([(1.013,0,0,.194,.154),(1.145,0,-.005,.215,.16),(1.26,0,-.008,.252,.181),(1.36,0,0,.26,.171),(1.425,0,0,.208,.154)],2,16)
    for s in (-1,1):
        path=[]
        for i in range(17 if hi else 8):
            t=i/(16 if hi else 7)
            x=s*(-.163+.302*t)
            y=-.013-(.151+.031*sin(t*pi*.86)) *sqrt(max(.11,1-(x/(.206+.058*t))**2))
            path.append((x,y-(.022 if s<0 else .008),1.025+.287*t))
        tube(path, .026,1,6,.39,-Y)
        if hi:
            for p in path[2::4]: bead(V(p)-Y*.009,.006)
    loft([(.949,0,0,.216,.166),(.966,0,0,.219,.169),(1.043,0,0,.209,.168),(1.055,0,0,.201,.159)],14,16)
    loft([(.962,0,0,.22,.174),(1.04,0,0,.215,.174)],1,16)
    oval((0,-.179,1.002),(.06,.018,.052),5,10,4)
    oval((0,-.193,1.002),(.043,.012,.037),12,9,4)
    bead((0,-.205,1.002),.021)
    for s in (-1,1):
        for i in [1,2,3] if hi else [1]:
            a=i*.42
            bead((s*.22*sin(a),-.171*cos(a),1),.009)
    # Belt pouch
    loft([(.787,-.203,-.117,.054,.042),(.807,-.202,-.12,.071,.061),(.926,-.18,-.113,.063,.046),(.974,-.176,-.107,.05,.045)],2,8)
    oval((-.194,-.151,.919),(.068,.03,.047),1,8,4)
    bead((-.197,-.179,.897),.013)

def mantle():
    def cape(u,v):
        t=2*u-1
        h=1-v
        a=pi*(5.7*t+.37*h+.26*sin(4*t+v*3))
        fold=(.034*sin(a)+.012*sin(2*a+1)+.014*cos(t*9-v))*(1+.35*h)
        x=t*(.268+.114*h)-.054*h*h-.012*sin(h*pi)+.014*sin(6*h+4*u)
        y=.189+.244*h**1.33-(.182-.153*min(1,4*h))*abs(t)**3+fold
        z=1.415-h*(.938+.126*t+.039*sin(8*t+1)+.025*cos(16*t))+.021*cos(t*3)
        return V((x,y,z))
    sheet(cape,128 if hi else 24,42 if hi else 7,9,rev=True)
    if hi:
        for edge in (0,1): tube([cape(edge,j/36) for j in range(37)],.006,15,5,normal=X)
    n=110 if hi else 24
    tube([cape(i/n,0) for i in range(n+1)],.008,5,4,normal=Z)
    # A deep falling point over the chest with three nested rolls
    def drape(p,a,v):
        return p-Z*((.157*(1-v)+.024)*max(0,-cos(a))**3+.012*sin(a*2+.7))
    loft([(1.387,0,0,.286,.222),(1.423,0,0,.291,.221),(1.49,0,0,.22,.19),(1.56,0,.004,.136,.132)],8,20,drape)
    for k in range(3):
        def cowl(p,a,v):
            return p+Z*(.011*sin(3*a+1.7*k+v)+.016*sin(a+k*.6)-(.121-.027*k)*max(0,-cos(a))**2+.009*sin(4*a+v*4))
        z=1.419+k*.059
        w=.28-k*.047
        d=.239-k*.032
        loft([(z-.028,0,.002,w*.89,d*.92),(z,0,0,w,d),(z+.033,0,.004,w*.96,d*.93),(z+.059,0,.008,w*.78,d*.79)],15 if k==1 else 8,18,cowl)
    oval((-.197,-.152,1.415),(.039,.02,.039),5,9,4)
    bead((-.206,-.165,1.418),.019,12)
def head():
    # Slightly raised chin so the face remains visible from the north camera
    start=len(vs)
    loft([(1.49,0,0,.08,.071),(1.58,0,.018,.11,.108),(1.72,0,.015,.111,.114)],3,12)
    loft([(1.513,0,-.058,.048,.065),(1.54,0,-.044,.079,.09),(1.598,0,-.032,.096,.11),(1.636,0,-.021,.107,.118),(1.665,0,-.018,.103,.115),(1.707,0,-.012,.11,.123),(1.76,0,0,.094,.102)],11,14)
    # Jaw, split moustache and eye sockets
    loft([(1.49,0,-.083,.039,.048),(1.52,0,-.081,.072,.066),(1.56,0,-.069,.09,.077),(1.6,0,-.042,.099,.082)],7,12,lambda p,a,v:p+Z*(.047*abs(sin(a))**2+.006*sin(7*a)))
    oval((0,-.139,1.566),(.046,.011,.012),14,7,4)
    oval((0,-.148,1.561),(.031,.007,.005),11,6,3)
    for s in [-1,1]:
        bar((s*.003,-.15,1.586),(s*.074,-.122,1.548),[(0,.013),(.5,.02),(1,.009)],7,6)
        oval((s*.042,-.123,1.648),(.031,.014,.011),14,7,4)
        if hi:
            oval((s*.042,-.132,1.648),(.019,.006,.005),6)
            oval((s*.041,-.138,1.648),(.006,.004,.006),14)
            oval((s*.06,-.116,1.622),(.032,.01,.015),11)
        rod((s*.014,-.136,1.66),(s*.082,-.106,1.676),.01,7,5,.014)
        oval((s*.097,-.042,1.596),(.022,.06,.095),12,7,5)
    loft([(1.593,0,-.137,.021,.018),(1.606,0,-.142,.024,.024),(1.665,0,-.127,.014,.021)],11,7)
    # Spangenhelm with dark brow liner, applied brass ribs and a leaf nasal
    loft([(1.657,0,0,.138,.153),(1.71,0,0,.136,.148),(1.767,0,.002,.118,.132),(1.813,0,.002,.083,.095),(1.85,0,0,.028,.031),(1.858,0,0,.009,.01)],4,20)
    loft([(1.648,0,0,.137,.156),(1.657,0,0,.144,.161),(1.697,0,0,.145,.161),(1.707,0,0,.138,.155)],12,20)
    for z in (1.655,1.699):
        loft([(z-.005,0,0,.145,.162),(z+.005,0,0,.145,.162)],5,14)
    for i in range(4):
        a=pi/2*i
        path=[V((w*sin(a),-d*cos(a),z)) for z,w,d in [(1.695,.137,.15),(1.734,.132,.145),(1.77,.119,.134),(1.814,.085,.097),(1.849,.033,.038)]]
        tube(path,.009,12 if i else 4,5,.65,V((sin(a),-cos(a),.35)))
    for i in range(14 if hi else 7):
        a=i*tau/(14 if hi else 7)
        bead((.144*sin(a),-.162*cos(a),1.677),.008,5)
    loft([(1.837,0,0,.039,.042),(1.856,0,0,.032,.034),(1.867,0,0,.017,.017),(1.906,0,0,.003,.003)],12,9)
    loft([(1.586,0,-.166,.011,.006),(1.598,0,-.166,.021,.008),(1.653,0,-.158,.015,.012),(1.686,0,-.157,.027,.013)],4,6)
    anchor=V((0,0,1.554))
    for j in range(start,len(vs)):
        vs[j]=tuple(anchor+Matrix.Rotation(-.28,3,'X')@(V(vs[j])-anchor)-Y*.043)
def shaft(z):
    return V((-.59-.042*z,-.217+.171*z,z))
def spear():
    rod(shaft(.01),shaft(1.938),.022,0,10,.019)
    rod(shaft(.006),shaft(.096),.026,12,9,.023)
    for z in (1.04,1.189,1.837,1.903):
        rod(shaft(z),shaft(z+.021),.025,5,9)
    rod(shaft(1.859),shaft(1.97),.0235,12,7,.019)
    for i in range(9 if hi else 1):
        z=1.06+i*.014
        rod(shaft(z),shaft(z+(.013 if hi else .133)),.0228,2,8)
    start=len(flat)
    # Hammered diamond section with a thin honed edge
    tangent=(shaft(2)-shaft(1)).normalized()
    front=V((-.41,-.91,0))
    across=tangent.cross(front).normalized()
    front=across.cross(tangent)
    blade=[(1.929,.016,.013),(1.996,.06,.031),(2.086,.044,.025),(2.285,.001,.001)]
    def facet(u,v):
        h,r,d=interp(blade,v)
        return shaft(h)+across*(r*cos(u*tau))+front*(d*sin(u*tau))
    sheet(facet,4,12 if hi else 3,4,True,True)
    for i in range(start,len(flat)): flat[i]=True
    if hi:
        for s in (-1,1):
            tube([shaft(h)+across*r*s for h,r,d in blade],.0027,4,5,normal=front)
        tube([shaft(h)+front*d for h,r,d in blade],.003,4,5,normal=across)
def arms():
    for s in (-1,1):
        shoulder=V((s*.249,.002,1.344))
        elbow=V((s*(.431 if s<0 else .332),-.012 if s<0 else -.025,1.069))
        fist=shaft(1.118) if s<0 else V((.27,-.29,.986))
        bar(elbow,shoulder,[(-.1,.072),(.09,.094),(.24,.084),(.49,.105),(.71,.107),(1,.104),(1.17,.071)],6,10,warp=wrinkle)
        bar(elbow,shoulder,[(.27,.095),(.5,.112),(.76,.117),(1,.109)],3,10)
        bar(elbow,shoulder,[(.35,.108),(.46,.114)],1,10)
        bar(elbow,shoulder,[(.578,.13),(.7,.127),(.95,.114),(1.19,.082),(1.29,.025)],4,11)
        bar(elbow,shoulder,[(.55,.132),(.61,.135)],5,11)
        bar(elbow,shoulder,[(.715,.129),(.95,.126)],8,9)
        bar(elbow,fist,[(-.17,.05),(.02,.079),(.3,.085),(.57,.074),(.86,.053),(1,.049)],2,9,warp=wrinkle)
        bar(elbow,fist,[(.088,.096),(.32,.09),(.735,.072),(.81,.071)],12,9)
        for t,r in ((.105,.1),(.715,.078)):
            bar(elbow,fist,[(t,r),(t+.084,r-.004)],1,9)
            if hi: bead(elbow.lerp(fist,t+.04)+Z*(r-.003),.009)
        oval(fist+X*.017,(.067,.056,.078),2,8,4)
        for i in range(4):
            p=fist+V((-.014,-.032,.048-.03*i))
            oval(p,(.048-.002*i,.029,.018),1,5,3)
        bar(fist+V((.051,-.025,.061)),fist+V((.012,-.06,.005)),[(0,.02),(.52,.026),(1,.013)],2,6)

def shield():
    first=len(vs)
    o=V((.329,-.395,.986))
    w=V((-.15,-1,.38)).normalized()
    x=Z.cross(w).normalized()
    y=w.cross(x)
    def pos(a,b,h=0):
        return o+a*x+b*y+(.103-.55*(a*a+b*b)+h)*w
    # curved planked back, canvas and rolled rim
    rod(o-w*.088-x*.159,o-w*.088+x*.159,.026,2)
    for s in (-1,1):
        rod(o-w*.108+x*s*.14,o+w*.066+x*s*.14,.026,12)
    bar(o,o+w,[(-.009,.35),(.021,.349),(.058,.239),(.076,.097)],0,32,x)
    n=96 if hi else 32
    def disk(u,v):
        return pos(.345*v*cos(tau*u),.345*v*sin(tau*u))
    def tex(u,v):return (.5+.5*v*cos(tau*u),.5-.5*v*sin(tau*u))
    sheet(lambda u,v:disk(u,.01+.99*v),n,12 if hi else 4,10,True,False,True,tex)
    rod(pos(0,0,-.018),pos(0,0,.001),.009,10)
    def ring(radius,r,t,h):
        tube([pos(radius*cos(i*tau/n),radius*sin(i*tau/n),h) for i in range(n)],r,t,5,1,w,True)
    ring(.352,.026,12,-.014)
    ring(.347,.012,5,.008)
    if hi:
        ring(.325,.004,13,.002)
        for i in range(24):bead(pos(.348*cos(tau*i/24),.348*sin(tau*i/24),.018),.007)
    # Relief fleur-de-lis, tapered lobes with a central ridge
    def leaf(rows):
        def fn(u,v):
            a,b,c,d=interp(rows,v)
            return pos(a+(c-a)*u,b+(d-b)*u,.007+.015*sin(pi*u))
        sheet(fn,6 if hi else 2,(len(rows)-1)*(3 if hi else 1),13)
    leaf([(-.002,-.224,.002,-.224),(-.033,-.165,.033,-.165),(-.018,-.107,.018,-.107),(-.028,.006,.028,.006),(-.066,.096,.066,.096),(-.053,.147,.053,.147),(-.002,.248,.002,.248)])
    for s in (-1,1):
        leaf([(s*a,b,s*c,d) for a,b,c,d in [(.077,-.15,.082,-.14),(.057,-.151,.071,-.12),(.022,-.1,.048,-.09),(.037,.014,.06,-.02),(.089,.077,.106,.01),(.151,.075,.136,.009),(.189,.019,.152,-.019),(.175,-.052,.159,-.035),(.153,-.063,.15,-.058)]])
    bar(pos(-.095,-.078,.021),pos(.095,-.078,.021),[(0,.009),(.12,.021),(.88,.021),(1,.009)],13,7)
    for j in range(first,len(vs)):
        vs[j]=tuple(o+(V(vs[j])-o)*.935)
def build(high):
    init(high)
    for fn in (legs,surcoat,mantle,head,spear,arms,shield):
        count=sum(len(f)-2 for f in fs)
        fn()
        print(fn.__name__,sum(len(f)-2 for f in fs)-count)
    m=bpy.data.meshes.new('Household Guard')
    m.from_pydata(vs,[],fs)
    m.update()
    uv=m.uv_layers.new(name='Livery')
    uv.data.foreach_set('uv',[v for pair in uvs for v in pair])
    img=bpy.data.images.load(str(work/('detail.png' if hi else 'Infantry.png')))
    for k,name in enumerate(['Hide and mail','Owner','Metal']):
        mat=bpy.data.materials.new(name)
        m.materials.append(mat)
        mat.use_backface_culling=False
        nt=mat.node_tree
        bs=next(node for node in nt.nodes if node.type=='BSDF_PRINCIPLED')
        bs.inputs['Roughness'].default_value=[.68,.83,.39][k]
        bs.inputs['Metallic'].default_value=[0,0,.76][k]
        tx=nt.nodes.new('ShaderNodeTexImage')
        tx.image=img
        nt.links.new(tx.outputs[0],bs.inputs['Base Color'])
        if hi:
            bump=nt.nodes.new('ShaderNodeBump')
            bump.inputs['Strength'].default_value=.36
            bump.inputs['Distance'].default_value=.0012
            nt.links.new(tx.outputs[0],bump.inputs['Height'])
            nt.links.new(bump.outputs[0],bs.inputs['Normal'])
    m.polygons.foreach_set('material_index',mats)
    m.polygons.foreach_set('use_smooth',[not f for f in flat])
    bm=bmesh.new()
    bm.from_mesh(m)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000003)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4])
    bm.to_mesh(m)
    bm.free()
    ob=bpy.data.objects.new('Infantry',m)
    scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    print('Triangles',len(m.loop_triangles),'Size',ob.dimensions,flush=True)
    return ob
def shot(ob,name,angle,down,size,scale,center):
    ob.rotation_euler.z=radians(angle)
    cam.rotation_euler.x=radians(90-down)
    cam.location=V(center)+cam.rotation_euler.to_matrix()@V((0,0,6))
    cam.data.ortho_scale=scale
    scene.render.resolution_x,scene.render.resolution_y=size
    scene.render.filepath=str(work/(name+'.png'))
    assert bpy.ops.render.render(write_still=True)=={'FINISHED'}
def mask(ob):
    for k,mat in enumerate(ob.data.materials):
        nt=mat.node_tree
        nt.nodes.clear()
        emit=nt.nodes.new('ShaderNodeEmission')
        emit.inputs[0].default_value=(float(k==1),)*3+(1,)
        nt.links.new(emit.outputs[0],nt.nodes.new('ShaderNodeOutputMaterial').inputs[0])
    scene.view_settings.view_transform='Raw'
    scene.render.filepath=str(work/'mask.png')
    assert bpy.ops.render.render(write_still=True)=={'FINISHED'}
def study(ob):
    shot(ob,'front',0,3,(388,528),2.43,(-.015,0,1.141))
    shot(ob,'back',-145,10,(360,516),2.42,(0,0,1.1))
    shot(ob,'north',35,51,(490,480),2.18,(0,0,.926))
    mask(ob)
if mode=='study':study(build(True))
if mode=='game':study(build(False))


def export_game():
    ob=build(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active=ob
    count=len(ob.data.loop_triangles)
    if mode=='qa':
        import qa_check
        print(json.dumps(qa_check.run(objects=[ob.name],profile='game',eps=.0002),indent=1))
        import review_shots
        for style in ['random','wire']:
            print(review_shots.run(objects=[ob.name],out=str(work/(style+'.png')),res=300,mode=style))
    assert count<=10000,count
    path=root/'infantry.glb'
    assert bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_animations=False,export_yup=True)=={'FINISHED'}
    raw=path.read_bytes()
    doc=json.loads(raw[20:20+int.from_bytes(raw[12:16],'little')])
    assert len(doc['images'])==1
    # Blender writes a separate texture reference for each material, even when
    # the image and sampler are identical. Share a single entry in Unity.
    if len(doc['textures'])>1:
        assert all(t==doc['textures'][0] for t in doc['textures'])
        doc['textures']=doc['textures'][:1]
        for mat in doc['materials']:
            mat['pbrMetallicRoughness']['baseColorTexture']['index']=0
        payload=json.dumps(doc,separators=(',',':')).encode()
        payload+=b' '*(-len(payload)%4)
        binary=raw[20+int.from_bytes(raw[12:16],'little'):]
        raw=raw[:8]+struct.pack('<II',20+len(payload)+len(binary),len(payload))+b'JSON'+payload+binary
        path.write_bytes(raw)
    assert sum(doc['accessors'][p['indices']]['count'] for m in doc['meshes'] for p in m['primitives'])==3*count
    print('Verified',count,'triangles',len(raw),'bytes',doc['materials'])
if mode in ('qa','export','final'):export_game()


if mode=='final':
    # Orthographic map render. Preserve the props setup's camera angle and lighting.
    low=bpy.data.objects['Infantry']
    scene.cycles.samples=18
    shot(low,'game-front',0,4,(388,528),2.43,(-.015,0,1.141))
    shot(low,'game-back',-155,8,(388,528),2.43,(0,0,1.141))
    bpy.data.objects.remove(low,do_unlink=True)
    hero=build(True)
    scene.cycles.samples=36
    shot(hero,'north',35,51,(1080,1080),2.16,(0,0,.926))
    scene.cycles.samples=16
    mask(hero)

