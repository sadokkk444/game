"""Map sprite forge. Blender 5.3, no external modules or source assets.
blender -b -t 6 --factory-startup --python-exit-code 1 -P build-props.py -- pine leafy crag
Omit kinds for the complete set. Use pine-2 etc for one variant.
--proofs only refreshes the sheet and forest views from existing sprites.
--samples N overrides the production sample count for iteration.
"""
import os
for key in ('OMP_NUM_THREADS','OPENBLAS_NUM_THREADS','MKL_NUM_THREADS'):
    os.environ[key]='1'
import bpy, bmesh, numpy as np
import math, random, sys, argparse, time, json, struct, zlib
from pathlib import Path
from math import sin,cos,tau,radians
from mathutils import Vector
from functools import lru_cache

OUT=Path(__file__).resolve().parent
SPR=OUT/'sprites'
SPR.mkdir(exist_ok=True)
# Radius and height in thousandths of a map unit
SET={'pine':(5,37,116),'leafy':(5,50,85),'bush':(3,18,16),
     'crag':(4,50,80),'rock':(4,18,11),
     'snowpine':(3,37,116),'autumn':(2,50,85),'swamp':(3,45,85),
     'drybush':(2,18,15),'sandcrag':(2,50,80),'snowcrag':(2,50,80),
     'ship':(6,310,620)}  # Ship model uses hull length as its unit.
S,C=sin(radians(51)),cos(radians(51))
up=Vector((0,0,1))
zero=Vector((0,0,0))
u=random.uniform
pick=random.choice
def radial(a):
    return Vector((cos(a),sin(a),0))
def jitter(d):
    return Vector((u(-d,d),u(-d,d),u(-d,d)))
def unit(x):
    return x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1.e-8)
def mix(a,b,t):
    return a+(b-a)*t
def sat(t):
    return np.clip(t,0,1)
def pigment(hexcode):
    # Artist's palette specified as sRGB
    return ((np.array(list(bytes.fromhex(hexcode)))/255+.055)/1.055)**2.4

def png(path,im):
    def chunk(key,data):
        return struct.pack('>I',len(data))+key+data+struct.pack('>I',zlib.crc32(key+data))
    h,w,n=im.shape
    buf=np.zeros((h,w*n+1),np.uint8)
    buf[:,1:]=np.rint(sat(im.reshape(h,-1))*255)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+
        chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6 if n==4 else 2,0,0,0))+
        chunk(b'sRGB',b'\0')+chunk(b'IDAT',zlib.compress(buf.tobytes(),5))+chunk(b'IEND',b''))

def read(path):
    img=bpy.data.images.load(str(path),check_existing=False)
    img.alpha_mode='STRAIGHT'
    img.colorspace_settings.name='Non-Color'
    w,h=img.size
    a=np.empty(h*w*4,np.float32)
    img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    return a.reshape(h,w,4)[::-1].copy()

def link(data):
    ob=bpy.data.objects.new(data.name,data)
    scene.collection.objects.link(ob)
    return ob

def setup(samples):
    global scene,cam,mat,oak_tar,linen
    scene=bpy.context.scene
    for ob in list(scene.objects):
        bpy.data.objects.remove(ob,do_unlink=True)
    ren=scene.render
    ren.engine='CYCLES'
    ren.threads_mode='FIXED'
    ren.threads=6
    ren.film_transparent=True
    ren.resolution_percentage=100
    ren.image_settings.file_format='PNG'
    ren.image_settings.color_mode='RGBA'
    ren.image_settings.color_depth='8'
    ren.dither_intensity=0
    scene.display_settings.display_device='sRGB'
    scene.view_settings.view_transform='Standard'
    scene.view_settings.look='None'
    cy=scene.cycles
    cy.device='CPU'
    cy.samples=samples
    cy.use_adaptive_sampling=False
    cy.use_denoising=False
    cy.max_bounces=1
    cy.diffuse_bounces=1
    cy.filter_width=1.4
    cam=link(bpy.data.cameras.new('North'))
    scene.camera=cam
    cam.rotation_euler=(radians(39),0,0)
    cam.data.type='ORTHO'
    cam.data.sensor_fit='VERTICAL'
    sun=link(bpy.data.lights.new('Late sun','SUN'))
    sun.rotation_euler=Vector((.788,.287,-.545)).to_track_quat('-Z','Y').to_euler()
    sun.data.energy=6.2
    sun.data.angle=radians(5)
    sun.data.color=(1,.914,.76)
    sky=bpy.data.worlds.new('Open air')
    scene.world=sky
    nt=sky.node_tree
    nt.nodes.clear()
    def node(t):return nt.nodes.new('ShaderNode'+t)
    wire=nt.links.new
    tex=node('TexCoord')
    sep=node('SeparateXYZ')
    wire(tex.outputs['Generated'],sep.inputs[0])
    remap=node('MapRange')
    remap.inputs['From Min'].default_value=-1
    wire(sep.outputs['Z'],remap.inputs[0])
    ramp=node('ValToRGB')
    wire(remap.outputs[0],ramp.inputs[0])
    el=ramp.color_ramp.elements
    # World generated vector points towards the scene.
    el[0].color=(.45,.58,.79,1)
    el[1].color=(.086,.052,.031,1)
    el.new(.5).color=(.32,.38,.51,1)
    bg=node('Background')
    bg.inputs['Strength'].default_value=.72
    wire(ramp.outputs[0],bg.inputs[0])
    wire(bg.outputs[0],node('OutputWorld').inputs[0])
    mat=bpy.data.materials.new('Pigment')
    nt=mat.node_tree
    nt.nodes.clear()
    wire=nt.links.new
    col=node('Attribute')
    col.attribute_name='Dye'
    diff=node('BsdfDiffuse')
    # Fine broken pigment across the forms, soft enough to survive mipmaps.
    noise=node('TexNoise')
    noise.inputs['Scale'].default_value=27
    noise.inputs['Detail'].default_value=3
    noise.inputs['Roughness'].default_value=.64
    wire(node('TexCoord').outputs['Object'],noise.inputs['Vector'])
    grain=node('MapRange')
    grain.inputs['From Min'].default_value=.27
    grain.inputs['From Max'].default_value=.73
    grain.inputs['To Min'].default_value=.51
    grain.inputs['To Max'].default_value=1.47
    wire(noise.outputs['Fac'],grain.inputs[0])
    mul=node('VectorMath')
    mul.operation='SCALE'
    wire(col.outputs['Color'],mul.inputs[0])
    wire(grain.outputs[0],mul.inputs['Scale'])
    wire(mul.outputs[0],diff.inputs[0])
    bump=node('Bump')
    bump.inputs['Strength'].default_value=.38
    bump.inputs['Distance'].default_value=.014
    wire(noise.outputs['Fac'],bump.inputs['Height'])
    wire(bump.outputs[0],diff.inputs['Normal'])
    diff.inputs['Roughness'].default_value=.18
    wire(diff.outputs[0],node('OutputMaterial').inputs[0])
    oak_tar=mat.copy()
    oak_tar.name='Tar and timber'
    for n in oak_tar.node_tree.nodes:
        if n.type=='BUMP':n.inputs['Distance'].default_value=.0026
        if n.type=='TEX_NOISE':n.inputs['Scale'].default_value=58
    # Sunlit canvas transmits light through the back of the sail.
    linen=bpy.data.materials.new('Flax')
    nt=linen.node_tree
    nt.nodes.clear()
    wire=nt.links.new
    col=node('Attribute')
    col.attribute_name='Dye'
    front=node('BsdfDiffuse')
    back=node('BsdfTranslucent')
    for bs in [front,back]:wire(col.outputs['Color'],bs.inputs[0])
    fabric=node('MixShader')
    fabric.inputs[0].default_value=.42
    wire(front.outputs[0],fabric.inputs[1])
    wire(back.outputs[0],fabric.inputs[2])
    # Represent light scattering within a thin, tightly woven sail.
    light=node('Emission')
    wire(col.outputs['Color'],light.inputs[0])
    light.inputs['Strength'].default_value=.29
    fabric_sum=node('AddShader')
    wire(fabric.outputs[0],fabric_sum.inputs[0])
    wire(light.outputs[0],fabric_sum.inputs[1])
    wire(fabric_sum.outputs[0],node('OutputMaterial').inputs[0])
    linen.cycles.emission_sampling='NONE'

@lru_cache(None)
def ico(sub):
    bm=bmesh.new()
    bmesh.ops.create_icosphere(bm,subdivisions=sub,radius=1)
    bm.verts.index_update()
    v=np.array([tuple(p.co) for p in bm.verts])
    f=np.array([[p.index for p in face.verts] for face in bm.faces])
    bm.free()
    return v,f

# Batched organic forms. Each lobe has its own local frame, taper, curl and
# surface breakup. Fine sprays share a mesh with the twigs that support them.
def tuft(p,d,width,thick,color,detail=2,ruffle=.14,curl=0,taper=0):
    axis=d.normalized()
    side=up.cross(axis)
    if side.length<.001:side=radial(0)
    side.normalize()
    normal=axis.cross(side)
    bunches.setdefault(detail,[]).append((p,d,side*width,normal*thick,color,(ruffle,curl,taper)))

def batch(v,f,color):
    v=v.reshape(-1,3)
    parts.append((v,f.reshape(-1,3),np.broadcast_to(color,v.shape)))

def foliage():
    for level,specs in bunches.items():
        base,faces=ico(level)
        n=len(base)
        p,x,y,z,dye,params=np.asarray(specs).transpose(1,0,2)
        amount,curl,taper=params.T[:,:,None,None]
        a,b,c=base.T[:,None,:,None]
        pts=a*x[:,None]+(1-taper*a)*(b*y[:,None]+c*z[:,None])
        rough=rng.uniform(-1,1,(*pts.shape[:2],1))*amount
        pts*=(1+rough)
        pts[:,:,2:3]+=a*a*curl
        pts+=p[:,None]
        colors=dye[:,None]*(1+rough*.9+c*.25)
        batch(pts,faces+np.arange(len(p))[:,None,None]*n,colors.reshape(-1,3))

def limb(points,radii,color,sides=8):
    # Corner cutting rounds off elbows while keeping branch junctions fixed.
    if len(points)>2 and max(radii)>.008:
        for _ in range(2):
            def smooth(arr):
                return [arr[0]]+[mix(a,b,t) for a,b in zip(arr,arr[1:]) for t in (.23,.77)]+[arr[-1]]
            points=smooth(points)
            radii=smooth(radii)
    # Tapered tube with parallel transported cross-sections
    v=[]; f=[]; shades=[]
    m=sides
    side=Vector((.83,.48,.25))
    for i,(p,r) in enumerate(zip(points,radii)):
        pole=(points[min(i+1,len(points)-1)]-points[max(0,i-1)]).normalized()
        side=(side-pole*side.dot(pole)).normalized()
        cross=pole.cross(side)
        for j in range(m):
            ang=tau*j/m
            v.append(p+r*(side*cos(ang)+cross*sin(ang))*(1+.12*sin(j*9)))
            shades.append(color*(1+.42*sin(j*7.7+i*.29)))
            k=i*m+j
            l=i*m+(j+1)%m
            if i:f.extend(((k-m,l-m,k),(k,l-m,l)))
    for j in range(1,m-1):
        k=len(v)-m
        f.extend(((0,j+1,j),(k,k+j,k+j+1)))
    batch(np.array(v),np.array(f),np.array(shades))

bark=pigment('735038')
def roots(w):
    for i in range(7):
        d=radial(i*2.4)*w
        limb([up*w*2.4,d*.9+up*w*.55,d*u(1.51,2.24)+up*.007],
             [w*.51,w*.56,w*.16],bark)

frost=pigment('afc1d7')
def fir(i,snow):
    lean=[-.044,.065,.02,-.085,.05][i]
    def stem(t):
        return Vector((lean*t*t+.01*sin(7*t),.026*sin(4*t),t))
    roots(.019)
    limb([stem(t/13) for t in range(14)],[.021-.020*t/13 for t in range(14)],bark)
    dye=pigment(['3e6125','365b31','476326','305938','405d24'][i])
    power=[.99,.66,1.32,.78,1.05][i]
    droop=[.32,.59,.4,.21,.56][i]
    tiers=[13,15,12,16,13][i]
    for k in range(tiers):
        t=k/tiers
        height=.21+.76*t
        turn=u(0,tau)
        count=int(u(8,11)-4*t)
        for j in range(count):
            a=turn+(j+u(-.28,.28))*tau/count
            d=radial(a); side=radial(a+tau/4)
            L=[.294,.269,.277,.31,.30][i]*(1-t)**power*u(.73,1.18)
            rise=(t*.49+u(-.16,.16)-droop+.06)
            start=stem(height+u(-.024,.024))
            sway=u(-.2,.2)
            rise=max(rise,(4.25*(.009+L*.063)-start.z)/L+.06)
            def path(q):
                return start+L*(q*d+side*sway*q*q+up*(rise*q-.16*sin(q*3.14)))
            leaf=dye*u(.67,1.4)*(.56+t*.88)
            limb([path(q) for q in (0,.48,.85,1)],[.005,.0034,.002,.0008],bark,5)
            w=.009+L*.063
            tuft(path(.54),(path(1)-path(.1))*.53,w*1.5,w,leaf*.73,2,.24,.024*(1-t),.3)
            for g in range(7):
                for sign in (-1,1):
                    q=.18+g*.115+u(-.04,.04)
                    p=path(q)
                    spread=u(.66,1.18)*(1.22-.77*q)
                    ray=(side*sign*u(.45,.94)+d*u(.42,.86)+up*u(-.84,.23))*w*spread*2.95
                    tone=leaf*u(.7,1.44)*(.72+q*.5)
                    tuft(p+ray*.49,ray*.68,w*.52,w*.41,tone,2,.28,w*.53,.4)
                    for _ in range(6):
                        twig=(ray.normalized()+jitter(.66)+up*.24)*w*u(.85,1.39)
                        tuft(p+ray*u(.4,1.07)+twig*.39,twig*.68,w*.184,w*.17,tone*u(.8,1.46),1,.29,0,.4)
                    if snow and u(0,1)<.62:
                        cap=p+ray*.44+up*w*.42
                        tuft(cap,ray*.57,w*.54,w*.37,frost*u(.8,1.15),2,.2,w*.16,.26)
            if snow and u(0,1)<.94:
                tuft(path(.62)+up*w*.92,(path(1)-path(.19))*.47,w*1.42,w*.57,
                     frost,3,.22,.015*(1-t),.32)
            tuft(path(1),d*w+up*w*.65,w*.55,w*.58,leaf*1.35)
    if snow:
        tuft(stem(.982),up*.05,.014,.015,frost,3,.25,0,.56)
    tuft(stem(.97),up*.054,.015,.016,dye*1.7,3,.27,0,.55)


HEADINGS=[(.88,.47),(-.91,-.41),(-.80,-.60),(.86,-.52),(.93,.36),(-.91,.42)]

def ship(index):
    """Carrack in hull lengths. Local X runs aft to forward, port is +Y."""
    global sails
    sails=set()
    two=index==4
    oak,tar,brass,edge,deck,rope,navy,flax=map(pigment,(
        '633f2b','271e1b','c69048','9b6239','916445','392727','172b37','ede6d4'))
    flag=pigment(['ae1112','ab1717','21427c','a0181c','ad5516','891624'][index])
    def pt(x,y,z):return Vector((x,y,z))
    def rod(a,b,r,col,end=None):
        limb([a,b],[r,r if end is None else end],col,10 if r>.004 else 6)
    def cord(a,b,r=.00155,sag=.01,col=rope):
        m=(a+b)*.5-up*sag
        limb([a,m,b],[r]*3,col,5)
    def grid(n,m,func,color,reverse=False,cloth=False):
        # Parameterized surface with custom pigment at each knot.
        v=[];f=[];colors=[]
        for j in range(m+1):
            for k in range(n+1):
                a,b=k/n,j/m
                v.append(func(a,b))
                colors.append(color(a,b) if callable(color) else color)
                if j and k:
                    t=len(v)-1
                    f.extend(((t-n-2,t-n-1,t),(t-n-2,t,t-1)))
        if cloth:sails.add(len(parts))
        batch(np.asarray(v),np.array(f)[:,::-1] if reverse else np.array(f),np.array(colors))
    def curve(fn,r,col,n=18):
        limb([fn(j/n) for j in range(n+1)],[r]*(n+1),col,7)
    def ball(p,r,col):
        v,f=ico(2)
        batch(v*r+p,f,col)
    def chest(x,y,z,l,w,h,col):
        vs=[pt(x+l*a/2,y+w*b/2,z+h*c) for c in (0,1) for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]]
        for a,b,c,d in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:
            batch(np.array([vs[t] for t in (a,b,c,d)]),np.array([(0,1,2),(0,2,3)]),col)
    # Swept sides narrow at the water, flare at the waist and tuck under
    # the upper rail. The stern gallery overhangs the transom.
    def beam(t):
        return .141*(.035+.965*(1-abs((t-.435)/.565)**2.38)**.73)
    def sheer(t):
        return .119+.091*(1-t)**5+.060*t**7
    def side(t,s,h):
        return pt(t-.5+(.054*(1-t)-.066*t)*(1-h),
                  s*beam(t)*(.85+.10*h+.134*sin(h*3.14)),h*sheer(t))
    def rise(t):
        return .075*min(1,max(0,(.263-t)*22))+.035*min(1,max(0,(t-.77)*33))
    def rail(t,s):
        return side(t,s,1)+up*rise(t)
    for s in [-1,1]:
        for j in range(12):
            color=(navy if j==0 else tar if j in (1,5,9) else oak)*u(.71,1.18)
            grid(56,2,lambda t,q:side(t,s,(j+q)/12),color,s==1)
        for h,r,col in [(.17,.0045,tar),(.43,.006,edge),(.74,.005,tar),(.82,.003,brass),(1,.007,edge)]:
            curve(lambda t:side(t,s,h),r,col,46)
        for start,end in [(0,.263),(.77,1)]:
            def bulwark(a,q):
                t=mix(start,end,a)
                return side(t,s,1)+up*max(.0002,rise(t))*q
            grid(22,4,bulwark,lambda t,q:navy if q>.2 else tar,s==1)
        for j in range(6):
            t=.028+j*.036
            p=side(t,s,1)+up*.035
            chest(p.x,p.y,p.z-.015,.024,.006,.029,brass)
            chest(p.x,p.y+s*.004,p.z-.011,.017,.006,.022,tar)
        for j in range(14):
            t=.057+.065*j
            p=side(t,s,.615)
            ball(p,.012,tar)
            ball(p+pt(0,s*.006,0),.008,brass if j<3 else navy)
        # Stanchions, cap rails and gilded rubbing strakes
        for j in range(33):
            p=rail(j/32,s)
            rod(p,p+up*.033,.0038,edge)
        for h,r,col in [(0,.006,brass),(.014,.0024,oak),(.033,.0046,brass)]:
            curve(lambda t:rail(t,s)+up*h,r,col,72)
        for j in range(7):
            t=.035+j*.139
            curve(lambda a:side(t,s,.15+.84*a),.0037,oak,9)
    # End plates and deck planking
    for t in (0,1):
        grid(10,10,lambda a,b:mix(side(t,-1,b),side(t,1,b),a),oak,t==0)
        grid(8,4,lambda a,b:mix(side(t,-1,1),side(t,1,1),a)+up*rise(t)*b,navy,t==0)
        for h in (0,.03):
            rod(rail(t,-1)+up*h,rail(t,1)+up*h,.006,brass)
    for j in range(19):
        grid(72,1,lambda t,q:mix(rail(t,-1),rail(t,1),(j+q)/19),deck*u(.68,1.21))
    for j in range(1,19):
        curve(lambda t:mix(rail(t,-1),rail(t,1),j/19),.00083,oak,72)
    for s in (-1,1):
        p=rail(.016,s)
        rod(p,p+up*.061,.005,oak)
        ball(p+up*.06,.014,brass)
    for j in range(5):
        chest(-.502,(j-2)*.033,.218,.011,.027,.044,brass)
        chest(-.509,(j-2)*.033,.223,.006,.021,.033,navy)
    chest(-.482,0,.035,.034,.019,.151,tar)
    for t in (.38,.6):
        chest(t-.5,0,sheer(t),.084,.102,.023,tar)
        for j in range(6):
            chest(t-.534+j*.014,0,sheer(t)+.022,.008,.098,.005,edge)
    # Capstan, iron-bound casks, handrails and quarterdeck lanterns.
    def cask(t,y,r):
        p=pt(t-.5,y,sheer(t)+rise(t)-.006)
        limb([p,p+up*r,p+up*r*2.18],[r*.87,r,r*.87],oak*1.39,12)
        for j in (.41,1.73):
            rod(p+up*r*j,p+up*r*(j+.17),r*.99,tar)
        rod(p+up*r*2.17,p+up*r*2.23,r*.81,deck)
    for s in [-1,1]:
        for j in range(3):
            cask(.13+j*.044,s*.054,.021)
        for j in range(2):
            cask(.824+j*.037,s*.039,.017)
        p=rail(.022,s)+up*.033
        rod(p,p+up*.051,.005,tar)
        ball(p+up*.049,.014,edge)
        rod(p+up*.05,p+up*.07,.012,pigment('ffdb80'))
        rod(p+up*.068,p+up*.089,.017,brass,.002)
        for t in (.236,.787):
            rod(rail(t,s),pt(t-.5,0,sheer(t)+rise(t)),.004,brass)
    base=pt(-.435,0,sheer(.065)+rise(.065))
    rod(base,base+up*.048,.018,oak)
    rod(base+up*.041,base+up*.053,.027,brass)
    for j in range(3):
        d=radial(j*tau/6)*.046
        rod(base+up*.043+d,base+up*.043-d,.003,edge)
    # Bowsprit, stem and gilded figurehead.
    stem=side(1,0,1)
    sprit=pt(.652,0,.302)
    rod(side(1,0,0)+up*.012,stem+up*.058,.012,oak)
    rod(pt(.337,0,.183),sprit,.012,edge,.004)
    rod(stem,stem+pt(.062,0,.042),.015,brass,.009)
    ball(stem+pt(.061,0,.047),.012,brass)
    cord(side(1,0,.22),sprit,.0022)
    for s in (-1,1):cord(rail(.894,s),sprit,.0017)

    def streamer(p,length,width):
        def banner(t,q):
            return p+pt(-length*t*(1-.26*(1-abs(q*2-1))),.013*sin(t*7)-.038*t,
                        (q-1)*width*(1-.45*t)+.012*sin(t*8)-.014*t)
        grid(20,6,banner,lambda t,q:brass if t<.06 else flag)
    # Wind the yards off square for each tack. The cloth stretches between
    # the four corners with a rounded belly and a scalloped foot.
    angle=math.atan2(HEADINGS[index][1],HEADINGS[index][0])
    yaw=[.59,.48,.42,-.57,.65,-.62][index]
    def square(x,z,width,height,tilt,upper=False):
        ahead=radial(tilt)
        yard=radial(tilt+tau/4)
        center=pt(x,0,z)+ahead*.017
        def cloth(t,q):
            a=2*t-1
            wave=sin(q*math.pi)
            swell=height*(.32-.18*a*a)*wave
            seams=.0036*sin(9*math.pi*t)**2*wave
            return (center+yard*(a*width*.5*(1+q*.24-.072*wave))+
                    ahead*(swell+seams+.014*q)+up*height*(-q+.15*(1-a*a)*q**3+.035*a))
        def sailcloth(t,q):
            seam=1-.057*cos(t*18*math.pi)
            return flax*seam*(.81+.108*sin(math.pi*q)+.05*cos(t*7))
        grid(54,26,cloth,sailcloth,cloth=True)
        for q in (0,1):
            curve(lambda t:cloth(t,q),.0025,edge if q==0 else flax*.71,24)
        for t in (0,1):
            curve(lambda q:cloth(t,q),.0018,flax*.63)
            tip=cloth(t,0)+yard*((t-.5)*width*.16)
            rod(center-yard*((t-.5)*.007),tip,.0057 if upper else .0077,oak,.0036)
            cord(tip,pt(x,0,z+.051),.0016,.003)
            cord(cloth(t,1),rail(x+.419,2*t-1),.0017,.012)
            cord(tip,rail(x+.5-(.177 if upper else .201),2*t-1),.0012,.012)
    main=-.096 if not two else -.148
    fore=.225 if not two else .182
    height=.884 if not two else .753
    foreheight=height*[.747,.775,.8,.79,.721,.756][index]
    masts=[(main,height,.014),(fore,foreheight,.011)]
    if not two:masts.append((-.368,.588,.008))
    for j,(x,h,r) in enumerate(masts):
        base=pt(x,0,sheer(x+.5)+rise(x+.5))
        peak=pt(x-.004,0,h)
        rod(base,peak,r,oak,.004)
        ball(peak,.009,brass)
        if j==0:
            peak+=up*.039
            rod(peak-up*.048,peak,.0041,edge)
            ball(peak,.008,brass)
        streamer(peak,[.189,.115,.093][j],[.071,.047,.043][j])
        foot=pt(x,0,h*.72)
        for s in (-1,1):
            for k in range(4):
                t=x+.5-.116+.036*k
                cord(rail(t,s),foot,.0022,.003)
            for k in range(1,12):
                cord(mix(rail(x+.384,s),foot,k/13),mix(rail(x+.492,s),foot,k/13),.0011,.002)
        if j<2:
            # Tapered fighting top, hoops and rim.
            for k in range(5):
                rod(foot+up*(k*.007),foot+up*(k*.007+.0075),
                    .022+k*.004,brass if k==4 else tar)
        if j:cord(peak-up*.045,pt(main,0,height-.069),.0022,.015)
    cord(sprit,pt(fore,0,foreheight-.055),.0021,.012)
    cord(sprit,pt(fore,0,foreheight*.71),.0017,.009)
    square(main,height*.705,.36 if not two else .326,height*.385,yaw)
    square(main,height-.088,.233,height*.173,yaw+.03,True)
    square(fore,foreheight*.704,.296,foreheight*.357,yaw-.045)
    if index not in (4,):
        square(fore,foreheight-.073,.191,foreheight*.169,yaw,True)
    if not two:
        # Lateen mizzen
        a,b,c=pt(-.562,.034,.565),pt(-.247,-.033,.343),pt(-.517,-.055,.313)
        rod(a,b,.0063,oak,.004)
        def lateen(t,q):
            mid=mix(a,b,t)
            return mix(mid,c,.99*q)+pt(0,.044*sin(q*math.pi)*sin(t*math.pi),0)
        grid(19,13,lateen,flax*.89,cloth=True)
        for t in (0,1):curve(lambda q:lateen(t,q),.0017,rope)
        cord(a,pt(-.368,0,.56))
    if index in (1,5):
        # Small staysail above the bowsprit
        a,b,c=pt(fore+.055,0,foreheight-.105),sprit-up*.002,pt(.417,0,.276)
        grid(23,16,lambda t,q:mix(mix(a,b,t),c,.99*q)+
             pt(0,-.044*sin(q*math.pi)*sin(t*math.pi),0),flax*.84,cloth=True)

def make(name,i):
    global parts,bunches,rng
    start=time.perf_counter()
    seed=907+i*199+sum(ord(c)*j**2 for j,c in enumerate(name))
    rng=np.random.default_rng(seed)
    random.seed(seed)
    parts=[];bunches={}
    _,r,h=SET[name]
    if name in ('pine','snowpine'):fir(i,name=='snowpine')
    elif name=='ship':ship(i)
    elif name=='swamp':bog(i)
    elif name=='drybush':heath(i)
    elif name=='autumn':oak([1,3][i],name)
    elif name in ('leafy','bush'):oak(i,name)
    else:stone(i,name)
    foliage()
    verts,faces,dyes=zip(*parts)
    f=np.concatenate([a+k for a,k in zip(faces,np.cumsum([0]+[len(v) for v in verts[:-1]]))]).astype('i')
    v=np.vstack(verts)
    dye=np.vstack(dyes)
    if name=='ship':
        # Local +X is the bow. Preserve the origin on the waterline.
        x,y=unit(np.array(HEADINGS[i]))
        v[:,:2]=v[:,:2]@np.array([[x,y],[-y,x]])
        assert v[:,2].min()>=0
    else:
        v[:,2]-=v[:,2].min()
        v[:,2]/=v[:,2].max()
        v[:,:2]*=(r/h)/np.linalg.norm(v[:,:2],axis=1).max()
        dye*=(.24+.76*sat(v[:,2:3]*6))
    assert np.isfinite(v).all() and f.min()==0 and f.max()==len(v)-1
    mesh=bpy.data.meshes.new(f'{name}-{i+1}')
    mesh.vertices.add(len(v))
    mesh.vertices.foreach_set('co',v.astype('f').ravel())
    mesh.loops.add(f.size)
    mesh.loops.foreach_set('vertex_index',f.ravel())
    mesh.polygons.add(len(f))
    mesh.polygons.foreach_set('loop_start',np.arange(0,f.size,3,dtype='i'))
    mesh.polygons.foreach_set('use_smooth',np.ones(len(f),bool))
    mesh.update()
    assert not mesh.validate()
    attr=mesh.color_attributes.new(name='Dye',type='FLOAT_COLOR',domain='POINT')
    attr.data.foreach_set('color',np.column_stack((dye,np.ones(len(v)))).astype('f').ravel())
    mesh.materials.append(oak_tar if name=='ship' else mat)
    if name=='ship':
        mesh.materials.append(linen)
        mask=np.concatenate([np.full(len(a),int(k in sails),'i') for k,a in enumerate(faces)])
        mesh.polygons.foreach_set('material_index',mask)
    ob=link(mesh)
    bpy.context.view_layer.update()
    # Frame in the camera plane. Ortho scale corresponds to sensor height.
    side=v[:,0]
    vert=v[:,1]*S+v[:,2]*C
    H=128 if r==18 else 256
    scale=(H-8)/(np.ptp(vert))
    W=math.ceil(scale*np.ptp(side))+8
    mx,my=map(lambda a:(a.max()+a.min())*.5,(side,vert))
    cam.location=(mx,S*my-C*5,C*my+S*5)
    cam.data.ortho_scale=H/scale
    scene.render.resolution_x=W
    scene.render.resolution_y=H
    path=SPR/(ob.name+'.png')
    scene.render.filepath=str(path)
    result=bpy.ops.render.render(write_still=True)
    assert result=={'FINISHED'}
    # Cycles writes straight sRGB. Keep the four-pixel gutter clear of
    # subpixel filter spill. Extend edge RGB under alpha for bilinear sampling.
    buf=read(path)
    alpha=buf[:,:,3]
    alpha[:4]=alpha[-4:]=0
    alpha[:,:4]=alpha[:,-4:]=0
    mask=alpha>0
    rgb=buf[:,:,:3]
    for _ in range(4):
        take=mask.copy()
        for ax in (0,1):
            for step in (-1,1):
                near=np.roll(mask,step,ax)&~take
                rgb[near]=np.roll(rgb,step,ax)[near]
                take|=near
        mask=take
    assert np.any((alpha>0)&(alpha<1)) and np.max(alpha)==1
    assert max(np.nonzero(alpha)[0])-min(np.nonzero(alpha)[0])>=H-11
    png(path,buf)
    data=dict(kind=name,variant=i+1,file='sprites/'+path.name,width=W,height=H,
              pixelsPerUnit=round(scale*1000/h,5),
              footX=round(W*.5-mx*scale,4),footY=round(H*.5+my*scale,4))
    assert 0<data['footX']<W and 0<data['footY']<H
    print('DONE',ob.name,len(f),'tris',W,H,'in %.2fs'%(time.perf_counter()-start),flush=True)
    bpy.data.objects.remove(ob,do_unlink=True)
    bpy.data.meshes.remove(mesh)
    return data

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('kinds',nargs='*')
    parser.add_argument('--samples',type=int,default=32)
    parser.add_argument('--proofs',action='store_true')
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    begin=time.perf_counter()
    manifest=OUT/'sprites.json'
    data={}
    if manifest.exists():
        for d in json.loads(manifest.read_text())['sprites']:
            if (OUT/d['file']).exists():data[Path(d['file']).stem]=d
    ids={f'{k}-{i+1}':(k,i) for k,(n,_,_) in SET.items() for i in range(n)}
    for k in args.kinds:
        if k not in SET and k not in ids:parser.error(k)
    if not args.proofs:
        setup(args.samples)
        for key,(k,i) in ids.items():
            if not args.kinds or k in args.kinds or key in args.kinds:
                data[key]=make(k,i)
                manifest.write_text(json.dumps(dict(
                    coordinates='Pixels from top left canvas edge, x right, y down. Foot = projected ground origin.',
                    sprites=[data[id] for id in ids if id in data]),indent=2)+'\n')
    proofs(data)
    print('TOTAL %.2fs'%(time.perf_counter()-begin))


def crown(p,r,leaf,density=1):
    # A shaded heart, offset secondary clumps and sprays of cupped leaves
    tuft(p,radial(u(0,tau))*r*.79,r*.76,r*.78,leaf*.53,3,.32)
    for j in range(16):
        a=j*2.4+u(-.37,.37)
        normal=(radial(a)+up*u(-1.15,1.7)).normalized()
        center=p+normal*r*u(.61,.88)
        size=r*u(.33,.55)
        color=leaf*u(.72,1.44)*(1+.29*normal.z)
        tuft(center,normal*size*.84,size*.87,size*.8,color*.75,2,.34)
        for k in range(int(40*density)):
            n=(normal*.57+jitter(1)).normalized()
            mid=center+n*size*u(.82,1.19)
            direction=(n+up*.36+jitter(.64)).normalized()
            l=size*u(.205,.40)
            tuft(mid,direction*l,l*u(.46,.94),l*.217,color*u(.75,1.48),1,.17,-l*.22,.18)

def oak(i,kind):
    scrub=kind=='bush'
    if scrub:
        dye=pigment(['78812b','525f20','647632'][i])
        for j in range([8,6,10][i]):
            a=j*2.4
            p=radial(a)*u(.33,.86)+up*u(.22,.55)
            limb([zero,p*.5+up*.14,p],[.052,.032,.014],bark)
            crown(p,u(.24,.47),dye*u(.66,1.3))
        crown(up*.66,.43,dye*1.3)
        return
    dye=pigment(['657c27','576f22','637224','46642a','767930'][i])
    if kind=='autumn':
        dye=pigment('857533' if i==1 else '74512d')
    w=[.047,.048,.042,.049,.047][i]
    roots(w)
    lean=[-.17,.14,-.055,.043,-.1][i]
    def trunk(t):
        return Vector((lean*t+.056*sin(8*t),.055*sin(6*t),t))
    limb([trunk(t/10) for t in range(9)],[w*1.36,w,w*.95,w*.81,.033,.026,.022,.016,.009],bark,11)
    # Branch whorls with staggered foliage masses, leaving windows to the trunk
    num=[10,13,9,15,11][i]
    for j in range(num):
        a=j*2.4+u(-.3,.3)
        t=j/num
        d=radial(a)
        h=.445+t*.40+u(-.065,.08)+max(0,-d.y)*.16
        start=trunk(.21+t*.36)
        length=(1-t**2)*u(.289,.447)*(1-.45*max(0,-d.y)**3)
        p=trunk(h)*.6+d*length+up*h*.4
        p.y+=.063
        mid=mix(start,p,.46)+jitter(.056)
        limb([start,mid,mix(mid,p,.6)-up*.04,p],[w*.65,w*.53,.019,.006],bark)
        color=dye*u(.66,1.32)*(.62+t*.72)
        size=u(.14,.212)
        crown(p,size,color)
        q=p+radial(a+1.65)*size*.84+up*u(-.13,.1)
        limb([mid,mix(mid,q,.62)+jitter(.04),q],[.018,.012,.004],bark)
        crown(q,size*.73,color*u(.79,1.27),.62)
    crown(trunk(.85),.212,dye*1.36)

# Trilinear fractal fields, in continuous local coordinates across the strata.
def field(x,f=1):
    x=x*f
    cell=np.floor(x).astype(int)
    t=x-cell
    t=t*t*(3-2*t)
    arr=rng.uniform(-1,1,(48,48,48))
    i,j,k=cell.T
    a,b,c=t.T
    def layer(i):
        def row(j):
            return mix(arr[i%48,j%48,k%48],arr[i%48,j%48,(k+1)%48],c)
        return mix(row(j),row(j+1),b)
    return mix(layer(i),layer(i+1),a)

def boulder(center,radius,height,angle,tint,detail):
    v,f=ico(detail)
    # Round the intersections of inclined joint planes, then erode
    # each bedding seam. Unevenly clipped corners make chipped shoulders.
    power=u(3.0,4.8)
    d=(abs(v)**power).sum(axis=1)**(1/power)
    for _ in range(19):
        n=unit(rng.normal(size=3))
        a=(v*n).sum(1)/u(.76,1.21)
        d=(d+a+np.sqrt((d-a)**2+.002))*.5
    pts=v/d[:,None]
    pts[:,0]*=radius
    pts[:,1]*=radius*u(.65,1.05)
    pts[:,2]*=height*.56
    pts[:,2]+=pts[:,0]*u(-.51,-.24)+pts[:,1]*u(-.21,.05)
    pts[:,0]+=pts[:,2]*u(-.07,.34)
    pts=pts@np.array([[cos(angle),sin(angle),0],[-sin(angle),cos(angle),0],[0,0,1]])
    pts+=np.array(center)+[0,0,height*.455]
    p=pts/radius
    slow=field(p,1.7)
    grain=field(p,9)
    fine=field(p,24)
    bed=pts@np.array([.46,-.24,1])+.022*slow+.006*grain
    layer=field(np.column_stack((pts[:,:2]*3,bed*27)))
    seam=np.exp(-(np.sin(bed*18+.15*slow)/.11)**2)
    split=np.exp(-((field(p*[1,1,.29],1.25)+.043*grain)/.048)**2)
    relief=(.065*slow+.026*layer+.018*grain+.006*fine-.037*seam-.068*split)*.67
    pts+=unit(pts-center-[0,0,height*.5])*radius*relief[:,None]
    pts[:,2]=np.where(pts[:,2]<.02,.02*np.exp((pts[:,2]-.02)*20),pts[:,2])
    patches=field(p,3.9)+grain*.54+fine*.59
    col=tint*(1+.25*layer+.26*slow+.35*fine+.18*grain-.6*seam-.81*split)[:,None]
    col=mix(col,pigment('818039'),sat((patches-.46)*4)[:,None]*.76)
    col*=.58+.7*sat(pts[:,2:]/height)
    batch(pts,f,col)

def outcrop(i,kind,color):
    # A single mass cut by two sets of joints. Intersect the inclined
    # planes along each radial ray, with a narrow bevel at their seams.
    shape={'crag':(0,1,2,3),'sandcrag':(1,3),'snowcrag':(2,0)}[kind][i]
    tilt,roll,taper,depth,slant=[
        (.22,-.17,.42,.81,.5),(-.44,.12,.21,.64,-.48),
        (.31,-.33,.31,.85,.72),(-.22,.25,.4,.71,-.64)][shape]
    v,f=ico(8)
    x,y,z=v.T
    d=(abs(x)**6+abs(y)**6+abs(z)**6)**(1/6)
    def cut(plane,rounding):
        nonlocal d
        d=.5*(plane+d+np.sqrt((plane-d)**2+rounding**2))
    for k in range(10):
        a=tau*(k+u(-.17,.17))/10
        cut((x*cos(a)+y*sin(a)+z*u(-.13,.33))/u(.8,1.03),.055)
    # Two broad slopes with a broken crest, steeply undercut to the east
    cut((z-x*[.65,.38,.5,.94][shape]+y*roll)/.94,.042)
    cut((z+x*[1.32,1.8,1.13,1.03][shape]-y*.18)/1.09,.024)
    cut((z-y*.73+x*.15)/1.04,.044)
    cut((z+y*.49-x*.31)/1.12,.04)
    p=v/d[:,None]
    x,y,z=p.T
    x=x*(1-taper*(z+.3))+.28*z*slant
    y=y*depth*(1-.16*z)+z*roll
    p=np.column_stack((x*cos(tilt)-y*sin(tilt),x*sin(tilt)+y*cos(tilt),z))
    # Match the direction of the bedding across the whole cliff.
    x,y,z=p.T
    slow=field(p,1.94)
    medium=field(p,6.2)
    fine=field(p,20)
    grit=field(p,59)
    bed=z+slant*x-.29*y+.048*slow+.012*medium
    stratum=field(np.column_stack((x*2,y*2,bed*13)))
    joints=x-.17*y-[.22,-.25,.34,-.42][shape]*z+.075*slow+.021*medium+.006*fine
    main=np.abs(joints-[.29,-.36,.19,-.26][shape])
    fissure=np.exp(-main/.028)
    seam=np.exp(-abs(np.sin(bed*9.4+.26*slow))/.11)
    cross=np.exp(-abs(np.sin(joints*7.8+.5*slow))/.085)*sat(.59+slow)
    seam*=sat(.75+medium)
    ledge=np.tanh(np.sin(bed*9.4+.26*slow)*6)
    pos=sat((z+1)*.5)
    erosion=(.056*slow+.025*medium+.012*fine+.004*grit+
             .017*stratum+.019*ledge-.048*seam-.035*cross-.096*fissure)
    # Uneven buttresses at the base of the same continuous rock face.
    apron=sat((.06-z)*1.61)
    spur=np.arctan2(y,x)+shape*1.36+.13*medium
    flutes=abs(np.sin(spur*4+z*.84+slow*.44))
    erosion+=apron*(.12*flutes-.083+.09*medium-.12*np.exp(-flutes/.105))
    p+=unit(p)*erosion[:,None]
    p[:,0]+=[.09,-.08,.04,-.16][shape]*z
    p[:,:2]*=(1+.1*apron*np.sin(spur*3))[:,None]
    p[:,2]=np.where(p[:,2]<-.62,-.62-.08*(1-np.exp((p[:,2]+.62)*5)),p[:,2])
    wear=(1+.19*stratum+.16*medium+.18*fine+.19*grit-.42*seam-.41*cross-.71*fissure)
    # Warm oxide on the crown, dark mineral stains below the ledges.
    tint=color*mix(np.array([.55,.53,.55]),np.array([1.57,1.51,1.35]),pos[:,None])
    wear*=1-.37*apron*(1-flutes)
    tint*=np.maximum(.12,wear)[:,None]
    lichen=field(p,3.7)+.5*fine+.4*grit
    if kind=='sandcrag':
        tint=mix(tint,pigment('deb67d'),sat((stratum-.29)*1.7)[:,None]*.55)
    else:
        tint=mix(tint,pigment('888045'),sat((lichen-.61)*3.4)[:,None]*.65)
    if kind=='snowcrag':
        a,b,c=p[f].transpose(1,0,2)
        normals=np.zeros_like(p)
        for j in range(3):np.add.at(normals,f[:,j],np.cross(b-a,c-a))
        snow=sat((unit(normals)[:,2]-.49+.13*medium+.08*slow)*4)*sat(pos*3)
        for _ in range(5):
            snow=np.bincount(f.ravel(),np.repeat(snow[f].mean(axis=1),3))/np.bincount(f.ravel())
        snow=sat((snow-.24)*2.45)
        p[:,2]+=snow*.055
        tint=mix(tint,frost*(1+.115*fine[:,None]),snow[:,None])
    batch(p,f,tint)

def stone(i,kind):
    small=kind=='rock'
    color=pigment(['847c72','807976','947f6e','817772'][i])
    if kind=="sandcrag":color=pigment(["b57846","bb8954"][i])
    if kind=="snowcrag":color=pigment(["636575","716e6c"][i])
    if not small:return outcrop(i,kind,color)

    shapes=[[(0,0,1,1)],[(-.28,0,.75,1),(.5,.08,.45,.58)],[(0,0,1,1),(-.66,-.36,.23,.31)],[(.27,.12,.72,1),(-.49,-.1,.59,.69),(.1,-.51,.32,.45)]]
    for x,y,r,h in shapes[i]:
        boulder((x,y,0),r,h,u(-1,1),color*u(.8,1.22),6)


def mipchain(a):
    a=a.copy()
    a[:,:,:3]*=a[:,:,3:]
    levels=[a]
    while min(a.shape[:2])>4:
        h,w=a.shape[:2]
        a=np.pad(a,((0,h%2),(0,w%2),(0,0)))
        a=a.reshape((h+1)//2,2,(w+1)//2,2,4).mean((1,3))
        levels.append(a)
    return levels

def forest(data,images):
    # Generate a sinuous stand and small outlying copses. World y here is
    # positive south to make painter's order explicit in top-down PNG space.
    world=[]
    random.seed(4576)
    def scatter(k,x,y,s):
        name=k+'-'+str(random.randint(1,SET[k][0]))
        if name not in data:name=k+'-1'
        world.append((y,x,name,s,random.random()<.37))
    def grove(x0,y0,n,spread,kind):
        for m in range(n):
            x=x0+random.gauss(0,spread)
            y=y0+random.gauss(0,spread)
            scatter(kind if u(0,1)<.69 else pick(['pine','leafy']),x,y,
                    .8+.7*u(0,1)**.69)
    def undergrowth(x,y):
        k=pick(['bush']*9+['rock','crag'])
        for j in range(random.randint(3,7)):
            scatter(k if j==0 or k!='crag' else 'rock',x+u(-.112,.112),y+u(-.098,.098),u(.8,1.5))
    def ridge(x):
        return -.31*x+sin(2.87*x)*.31+cos(x*3.5)*.17
    for j in range(28):
        x=-1.42+.105*j
        y=ridge(x)+u(-.087,.084)
        grove(x,y,9,.099,pick(['pine','leafy','leafy']))
    for j in range(36):
        x=u(-1.62,1.59)
        undergrowth(x,ridge(x)+u(-.38,.46))
    # Extend this same stand into larger woodlands in the distant view.
    close=len(world)
    for startx,starty,length,direction in [
        (-8.8,3.6,82,-.36),(-8,4.3,60,-.44),(-7.5,4.1,41,-.24),
        (1.43,-.97,91,-.57),(3.1,-2.9,54,-.08),(5,-1.3,40,-1.12),
        (-9,-2.1,47,-.69),(-8.5,-2.4,43,-.59),(-6.7,-3.3,30,-1.1),
        (2.1,6.3,63,-.62),(3.6,5.45,43,-.59),(7.8,3.88,29,-1.6)]:
        phase=u(0,tau)
        for j in range(length):
            t=j*.113
            q=sin(t*2.27+phase)*.312+.138*sin(t*4+phase*2)
            x=startx+t*cos(direction)-q*sin(direction)
            y=starty+t*sin(direction)+q*cos(direction)
            grove(x,y,random.randint(6,12),u(.092,.206),pick(['pine','leafy']))
            if u(0,1)<.46:undergrowth(x+u(-.5,.5),y+u(-.55,.55))
    mips={key:mipchain(im) for key,im in images.items() if key.split('-')[0] in ('rock','crag','pine','leafy','bush')}
    for ppu,title in [(225,'forest'),(90,'far')]:
        board=np.full((900,1600,3),[.339,.382,.163],dtype='f')
        items=[]
        for y,x,key,s,flip in sorted(world[:close] if ppu==225 else world):
            cx=800+x*ppu
            cy=450+y*ppu*S
            if key not in data or not (-60<cx<1660 and -60<cy<960):continue
            d=data[key]
            radius=SET[d['kind']][1]*s*ppu*.001
            w=math.ceil(1.92*radius)
            a,b=int(cx)-w,int(cy)-w
            y0,x0=max(0,b),max(0,a)
            y1,x1=min(900,b+2*w),min(1600,a+2*w)
            if y0>=y1 or x0>=x1:continue
            Y,X=np.ogrid[y0:y1,x0:x1]
            dist=((X+.5-cx)/radius)**2+((Y+.5-cy)/(S*radius))**2
            board[y0:y1,x0:x1]*=1-.66*np.exp(-dist*.89)[:,:,None]
            items.append((cx,cy,key,s,flip))
        for cx,cy,key,s,flip in items:
            d=data[key]
            scale=s*ppu/d['pixelsPerUnit']
            level=min(max(0,int(math.log2(1/scale))),len(mips[key])-1)
            im=mips[key][level]
            h,w=im.shape[:2]
            a=cx-scale*d['footX']*(-1 if flip else 1)
            b=cy-scale*d['footY']
            scale*=2**level
            sx=-scale if flip else scale
            end=a+sx*w
            x0,x1=max(0,int(min(a,end))-2),min(1600,math.ceil(max(a,end))+2)
            y0,y1=max(0,int(b)-2),min(900,math.ceil(b+h*scale)+2)
            if x0>=x1 or y0>=y1:continue
            X=(np.arange(x0,x1)+.5-a)/sx-.5
            Y=(np.arange(y0,y1)+.5-b)/scale-.5
            ix=np.floor(X).astype(int)
            iy=np.floor(Y).astype(int)
            def row(j):
                r=im[j.clip(0,h-1)]
                def tap(i):
                    return r[:,i.clip(0,w-1)]*((i>=0)&(i<w))[None,:,None]
                return mix(tap(ix),tap(ix+1),(X-ix)[None,:,None])*((j>=0)&(j<h))[:,None,None]
            src=mix(row(iy),row(iy+1),(Y-iy)[:,None,None])
            dst=board[y0:y1,x0:x1]
            dst[:]=src[:,:,:3]+dst*(1-src[:,:,3:])
        print('PROOF',title,len(items))
        png(OUT/('preview-'+title+'.png'),board)

def proofs(data):
    images={key:read(OUT/d['file']) for key,d in data.items()}
    rows=[]
    for kinds in [('pine','snowpine'),('leafy',),('autumn','swamp'),('crag',),
                  ('sandcrag','snowcrag'),('bush','drybush','rock'),('ship',)]:
        row=[images[f'{k}-{i+1}'] for k in kinds for i in range(SET[k][0])
             if f'{k}-{i+1}' in images]
        if kinds==('ship',) and len(row)>3:
            rows.extend([row[:3],row[3:]])
        elif row:rows.append(row)
    if not rows:return
    w=max(sum(im.shape[1]+24 for im in row) for row in rows)
    h=sum(row[0].shape[0]+24 for row in rows)
    width=w
    board=np.full((h,w,3),[.311,.393,.198],dtype='f')
    y=12
    for row in rows:
        x=12+(width-sum(im.shape[1]+24 for im in row))//2
        for im in row:
            h,w=im.shape[:2]
            dst=board[y:y+h,x:x+w]
            dst[:]=mix(dst,im[:,:,:3],im[:,:,3:])
            x+=w+24
        y+=h+24
    png(OUT/'sheet.png',board)
    forest(data,images)


def bog(i):
    wood=pigment(['665641','594c3d','6c604b'][i])
    sage=pigment(['59653c','526149','686f43'][i])
    roots(.072)
    hand=[1,-1,1][i]
    trunk=[zero,Vector((.073*hand,.02,.19)),Vector((-.048*hand,0,.35)),
           Vector((.03*hand,-.01,.52)),Vector((.14*hand,.02,.65))]
    limb(trunk,[.105,.072,.073,.059,.026],wood,12)
    # Coarse ridges spiralling up the old bole.
    for j in range(8):
        lane=[p+radial(j*tau/8+t*.53)*r for t,(p,r) in enumerate(zip(trunk,[.09,.063,.062,.047,.021]))]
        limb(lane,[.031,.021,.015,.009,.003],wood*u(.66,1.45))
    def moss(p,length,width):
        shade=sage*u(.7,1.25)
        bend=radial(u(0,tau))*.032
        for n in range(8):
            size=length*u(.46,1.14)
            a=p+jitter(width)
            b=a-up*size*.44+bend
            end=a-up*size+bend+jitter(.017)
            limb([a,b,end],[width*.35,width*.21,.00084],shade*u(.72,1.53),5)
            tuft(b,b.lerp(end,.52)-b,width*.23,width*.27,shade,2,.31)
    def fork(p,d,l,thick,depth,live):
        kink=radial(u(0,tau))
        b=p+l*(d*.42+kink*.19)
        c=p+l*(d*.78+up*u(-.17,.22))
        end=p+l*(d+up*u(.04,.32))
        limb([p,b,c,end],[thick,thick*.79,thick*.6,thick*.31],wood*u(.82,1.33))
        if depth:
            if u(0,1)<.64:moss(c,u(.15,.36),.021)
            for sign in (-1,1):
                branch=(d*.68+up.cross(d)*sign*.87+up*u(-.18,.4)+jitter(.31)).normalized()
                fork(end if sign==1 else c,branch,l*u(.51,.74),thick*.56,depth-1,live)
        else:
            if live and u(0,1)<.85:
                crown(end,u(.067,.134),sage*u(.8,1.32),.5)
                if u(0,1)<.74:moss(end,u(.22,.46),.03)
            else:
                tip=end+up*u(.041,.13)+jitter(.043)
                limb([c,end,tip],[.006,.004,.001],wood*1.42,5)
                limb([end,end+jitter(.086)+up*.03],[.004,.001],wood*1.17,5)
    for j in range(8):
        a=j*2.4+i*.87
        d=(radial(a)+up*(u(.13,1.55)+.84*max(0,-sin(a)))).normalized()
        fork(trunk[2+j%3],d,u(.23,.35),u(.031,.043),2,j in ([0,3,4,6],[1,3,5],[0,1,4,5])[i])

def heath(i):
    straw=pigment(['a98b4d','838151'][i])
    for j in range([34,21][i]):
        a=j*2.399
        d=radial(a)
        lean=u(.1,1)
        base=d*.11
        p=d*lean+up*(u(.55,.98)-lean*.44)
        mid=mix(base,p,.53)+jitter(.11)
        limb([base,mid,p],[.027,.019,.004],straw*.42,6)
        for k in range(7):
            q=mid.lerp(p,u(.18,1))
            direction=(d*.55+up*.89+jitter(.66)).normalized()
            end=q+direction*u(.12,.29)
            limb([q,end],[.008,.003],straw*.75,5)
            for n in range(9):
                leaf=(direction+jitter(.78)).normalized()
                size=u(.05,.136)
                width=size*(.142 if not i else .3)
                tuft(end+jitter(.054)+leaf*size*.42,leaf*size,width,width*.73,
                     straw*u(.62,1.38),1,.19,-size*.18,.34)
        if i and j%2:crown(mid,.22,straw*.79,.32)

if __name__=='__main__':
    main()
