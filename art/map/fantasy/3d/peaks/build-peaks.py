"""Blender -b -t 6 --factory-startup -P build-peaks.py -- [--draft]
Bake the fixed north-facing mountain layer and composite the two camera checks.
Writes unity/Assets/Map/Data/peaks.png; a draft is 2048 x 1024 and stays here, with the previews.
"""
import os,sys,math,time,struct,zlib,argparse,json
for key in ('OPENBLAS_NUM_THREADS','MKL_NUM_THREADS','OMP_NUM_THREADS'):
    os.environ[key]='1'
import bpy,numpy as np
from mathutils import Vector
from pathlib import Path

T=time.perf_counter()
def log(*args):print('PEAK %.1fs'%(time.perf_counter()-T),*args,flush=True)
OUT=Path(__file__).resolve().parent
UNITY=OUT.parents[4]/'unity'
DATA=UNITY/'Assets/Map/Data'
SHOTS=UNITY/'Logs/Map/now'
args=argparse.ArgumentParser()
args.add_argument('--draft',action='store_true')
opt=args.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
W=2048 if opt.draft else 4096
H=W//2
U=W/18
R=100 if opt.draft else 200
S,C=math.sin(math.radians(51)),math.cos(math.radians(51))
L,B=-7.2,-1.75
nx,ny=18*R+1,8*R+1
Y,X=np.ogrid[:ny,:nx]
X=X.astype('f')/R+L
Y=Y.astype('f')/R+B
rng=np.random.default_rng(20771)
def sat(x):return np.clip(x,0,1)
def ramp(a,b,x):
    t=sat((x-a)/(b-a))
    return t*t*(3-2*t)
def mix(a,b,f):return a+(b-a)*f
def color(a):return np.array(a,'f')/255
def blend(a,b,t):return mix(a,b,t[...,None])
def read(path):
    img=bpy.data.images.load(str(path),check_existing=False)
    img.colorspace_settings.name='Non-Color'
    w,h=img.size
    a=np.empty(w*h*4,'f')
    img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    return a.reshape(h,w,4)

def png(path,a):
    def chunk(k,b):
        return struct.pack('>I',len(b))+k+b+struct.pack('>I',zlib.crc32(k+b))
    h,w,n=a.shape
    buf=np.zeros((h,w*n+1),'B')
    buf[:,1:]=np.rint(sat(a[::-1].reshape(h,-1))*255)
    tmp=path.with_name(path.name+'.tmp')
    tmp.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6 if n==4 else 2,0,0,0))
                   +chunk(b'sRGB',b'\0')+chunk(b'IDAT',zlib.compress(buf.tobytes(),3))+chunk(b'IEND',b''))
    tmp.replace(path)

def sample(a,x,y):
    h,w=a.shape[:2]
    x=np.clip(x,0,w-1.001)
    y=np.clip(y,0,h-1.001)
    i=x.astype('i');j=y.astype('i')
    dx=x-i.astype('f');dy=y-j.astype('f')
    if a.ndim==3:dx=dx[...,None];dy=dy[...,None]
    return mix(mix(a[j,i],a[j,i+1],dx),mix(a[j+1,i],a[j+1,i+1],dx),dy)

def texture(file):
    a=read(DATA/file)
    h,w=a.shape[:2]
    log(file,w,h)
    return np.stack([sample(a[:,:,j],(X+12)*(w/24)-.5,(Y+6.75)*(h/13.5)-.5) for j in range(3)],axis=-1)

def raster():
    # Import to Blender axes and rasterize the tops with barycentric heights.
    for ob in list(bpy.context.scene.objects):bpy.data.objects.remove(ob,do_unlink=True)
    bpy.ops.import_scene.gltf(filepath=str(DATA/'lands.glb'))
    tris=[]
    for ob in bpy.context.scene.objects:
        if ob.type!='MESH':continue
        m=ob.data
        p=np.empty(len(m.vertices)*3,'f')
        m.vertices.foreach_get('co',p)
        p=p.reshape(-1,3)
        matrix=np.array(ob.matrix_world,dtype='f')
        p=p@matrix[:3,:3].T+matrix[:3,3]
        m.calc_loop_triangles()
        idx=np.empty(len(m.loop_triangles)*3,'i')
        m.loop_triangles.foreach_get('vertices',idx)
        tri=p[idx.reshape(-1,3)]
        # vertical coast walls have no top area and are excluded by material
        slots=np.empty(len(m.polygons),'i')
        m.polygons.foreach_get('material_index',slots)
        faces=np.empty(len(tri),'i')
        m.loop_triangles.foreach_get('polygon_index',faces)
        ids=[i for i,mat in enumerate(m.materials) if mat and mat.name.startswith('ground')]
        tris.append(tri[np.isin(slots[faces],ids)])
    for ob in list(bpy.context.scene.objects):bpy.data.objects.remove(ob,do_unlink=True)
    tri=np.concatenate(tris)
    top=tri.reshape(-1,3)
    x,y,z=top[np.argmax(top[:,2])]
    log('summit',x,y,z,'triangles',len(tri))
    nw=top[(top[:,0]>-6.5)&(top[:,0]<-1)&(top[:,1]>2.5)&(top[:,1]<5.5)]
    log('NW summit',nw[np.argmax(nw[:,2])])
    assert 1.5<z<1.95 and y>2.5 and nw[:,2].max()>1.4
    tri[:,:,:2]=(tri[:,:,:2]-[L,B])*R
    lo=np.maximum(np.ceil(tri[:,:,:2].min(1)).astype('i'),0)
    hi=np.minimum(np.floor(tri[:,:,:2].max(1)).astype('i'),[nx-1,ny-1])
    size=hi-lo+1
    keep=(size>0).all(1)
    tri=tri[keep];lo=lo[keep];size=size[keep]
    out=np.zeros((ny,nx),'f')
    for k in range(0,len(tri),6000):
        sl=slice(k,k+6000)
        n=size[sl].prod(1)
        idx=np.repeat(np.arange(len(n)),n)
        r=np.arange(len(idx))-(n.cumsum()-n)[idx]
        j,i=np.divmod(r,size[sl][idx,0])
        i+=lo[sl][idx,0];j+=lo[sl][idx,1]
        a,b,c=tri[sl].transpose(1,2,0)
        ax,ay,az=a
        bx,by,bz=b-a
        cx,cy,cz=c-a
        dx=i-ax[idx];dy=j-ay[idx]
        det=(bx*cy-cx*by)[idx]
        u=(dx*cy[idx]-dy*cx[idx])/det
        v=(dy*bx[idx]-dx*by[idx])/det
        ok=(u>=-1e-4)&(v>=-1e-4)&(u+v<1.0001)
        out[j[ok],i[ok]]=(az[idx]+u*bz[idx]+v*cz[idx])[ok]
    log('heightfield',out.max())
    return out

def blur(a,s,n=2):
    w=max(1,round(s*R))
    for _ in range(n):
        for axis in (1,0):
            b=np.pad(a,((0,0),(w+1,w)) if axis else ((w+1,w),(0,0)),mode='edge')
            b=np.cumsum(b,axis,dtype='d')
            a=(((b[:,2*w+1:]-b[:,:-2*w-1]) if axis else (b[2*w+1:]-b[:-2*w-1]))/(2*w+1)).astype('f')
    return a

def noise(s,x=X,y=Y):
    a=rng.standard_normal((int(10/s)+5,int(20/s)+5),dtype='f')
    return sample(a,(x-L+1)/s,(y-B+1)/s)

def drainage(surface,domain):
    # Route meltwater down the steepest of the eight neighbours. Transport
    # is attenuated each step, leaving a fan where the gradient weakens.
    fall=np.zeros_like(surface)
    offset=np.zeros(surface.shape,'i')
    for j,i in [(0,1),(0,-1),(1,0),(-1,0),(1,1),(1,-1),(-1,1),(-1,-1)]:
        dz=(surface-np.roll(surface,(-j,-i),(0,1)))/math.hypot(i,j)
        use=dz>fall
        offset[use]=j*nx+i
        fall=np.maximum(fall,dz)
    wet=np.flatnonzero((domain>.04)&(fall>.00001))
    dst=(wet+offset.ravel()[wet]).clip(0,surface.size-1)
    rain=np.ones(len(wet),'f')
    for _ in range(round(.185*R)):
        flow=np.bincount(dst,rain,minlength=surface.size).astype('f')
        rain=1+flow[wet]*.945
    runoff=np.log1p(flow.reshape(surface.shape))
    return blur(runoff,.008,1),blur(runoff,.027,1)

def rubble(z,mask,dye,fan,mountain,frost):
    # Split slabs and detached blocks on ledges and talus. Each one
    # intersects the terrain, with its long axis in the bedding direction.
    import bmesh
    bm=bmesh.new()
    bmesh.ops.create_icosphere(bm,subdivisions=2,radius=1)
    bm.verts.index_update()
    unit=np.array([tuple(v.co) for v in bm.verts],'f')
    faces=np.array([[v.index for v in f.verts] for f in bm.faces],'i')
    bm.free()
    chance=(mask>.94)*(1-.92*frost)*(.0019+.041*fan+.006*mountain)*(160/R)**2
    j,i=np.nonzero(rng.random(z.shape)<chance)
    n=len(i)
    radii=(.003+.012*rng.random(n)**4).astype('f')[:,None]
    u=unit[None,:,:]*rng.uniform(.79,1.17,(n,len(unit),1)).astype('f')
    u=u/np.sum(abs(u)**4,axis=2,keepdims=True)**.25
    u[:,:,0]=u[:,:,0]*1.2+.42*u[:,:,2]
    u[:,:,1]*=.82
    u[:,:,2]*=.62+mountain[j,i,None]*.49
    u*=radii[:,:,None]
    u+=np.column_stack((X[0,i],Y[j,0],z[j,i]))[:,None,:]
    cols=dye[j,i]*rng.uniform(.5,1.16,(n,1))
    cols=cols[:,None,:]*np.clip(1+unit[:,2:3]*.4,0,1.28)
    return u.reshape(-1,3),(faces+np.arange(n,dtype='i')[:,None,None]*len(unit)).reshape(-1,3),cols.reshape(-1,3)

def sculpt(z):
    rock,plants,white=texture('ground-kinds.jpg').transpose(2,0,1)
    ground=texture('ground.jpg')
    land=z>.24
    z=np.where(land,z,.4)
    base=blur(z,.014)
    body=blur(base,.062)
    dy,dx=np.gradient(body,1/R)
    slope=np.hypot(dx,dy)
    fine=noise(.014)
    mid=noise(.055)
    wide=noise(.21)
    snowland=ramp(.035,.36,blur(white,.15)+.16*white)
    mask=np.maximum(rock,white)
    # Noise roughens the fade only where genuine rock/snow is present.
    strength=blur(mask,.046)+.19*mask
    fringe=ramp(.024,.24,strength)
    coverage=ramp(.07,.62,strength+fringe*(.055*mid+.028*fine))
    assert not np.any(coverage[strength<.024])
    coverage*=land*ramp(0,.06,blur(land.astype('f'),.025)-.21)
    # The lone outcrops of the plains keep the game's own ground and its crags.
    coverage*=ramp(.13,.27,blur(mask,.21))
    coverage*=ramp(.008,.14,X-L)*ramp(.008,.14,Y-B)*ramp(.008,.14,L+18-X)
    # Bands of sheared stone. A flow-aligned wave at each lattice site,
    # tapered into its neighbours, branches as the slope changes direction.
    def ribs(period):
        span=period*1.48
        u=(X-L+.011*mid+.004*fine)/span
        v=(Y-B+.008*mid+.003*fine)/span
        a=np.floor(u).astype('i')
        b=np.floor(v).astype('i')
        seed=rng.uniform(-1,1,(int(8/span)+5,int(18/span)+5,3)).astype('f')
        signal=np.zeros_like(base)
        for j in (0,1):
            for k in (0,1):
                i1=a+k;j1=b+j
                x=u-i1.astype('f');y=v-j1.astype('f')
                ii=np.minimum(nx-1,(i1*span*R).astype('i'))
                jj=np.minimum(ny-1,(j1*span*R).astype('i'))
                angle=np.arctan2(dy[jj,ii],dx[jj,ii])+.44*seed[j1,i1,0]
                t=(x*np.sin(angle)-y*np.cos(angle))*(1.5+.32*seed[j1,i1,1])+seed[j1,i1,2]
                wave=1-4*abs(t-np.floor(t+.5))
                signal+=wave*ramp(1,0,abs(x))*ramp(1,0,abs(y))
        return signal
    flute=ribs(.255)
    fin=ribs(.113)
    grain=noise(.026)
    beds=(base+.56*X-.28*Y+.027*wide+.009*mid)*41
    ledge=np.tanh(np.sin(beds)*5)
    # Chipped faces, gully walls and harder caprock. Limit displacement
    # against the original triangle surface, including after smoothing.
    hard=ramp(.09,.63,slope+.38*rock+.14*white)*coverage
    sharp=.92*(base-body)+.57*(base-blur(base,.031))
    broad=.040*np.tanh((sharp+.061*flute+.013*wide)/.045)
    fissure=np.exp(-abs(mid+.26*grain+.12*fine)*10)
    fracture=.015*fin+.009*(.44-abs(grain))+.005*ledge-.007*fissure+.0021*fine
    # Distinct vertical joint sets, tilted strata and a hard break at the lip.
    planes=np.sin((X+.24*Y+.14*base+.019*mid)*49)
    chips=np.tanh(planes*4)*.005+np.tanh(np.sin(beds*.67)*6)*.009
    runoff,catchment=drainage(base+.59*broad+.004*grain,coverage)
    chute=ramp(.72,2.22,runoff)
    fan=ramp(.63,1.21,catchment)*ramp(1.2,.29,slope)*ramp(.06,.32,slope)
    fracture=.73*fracture+chips-.016*chute
    raw=z.copy()
    z=raw+np.clip((base-raw)*.55+hard*(broad+fracture),-.059,.059)
    # Let the flanks flatten into inclined planes between seams.
    polish=blur(z,.016,1)
    z+=np.clip((polish-z)*.65,-.004,.004)*hard
    z=raw+np.clip(z-raw,-.056,.056)
    # Break up broad exposed slabs with subparallel joints. Narrow
    # troughs and harder upper lips catch a thin rim of raking sunlight.
    crack=np.sin((X*.44-Y*.22+z+.009*mid+.002*fine)*77)
    cut=ramp(.39,.024,abs(crack))
    z+=hard*(.0033*np.tanh(crack*4)-.0048*cut)
    z=raw+np.clip(z-raw,-.056,.056)
    assert np.max(abs(z-raw))*C<.036
    dy2,dx2=np.gradient(z,1/R)
    steep=np.hypot(dx2,dy2)
    ridge=z-blur(z,.023)
    rim=z-blur(z,.009,1)
    gullies=ramp(-.002,-.022,ridge)
    crown=ramp(.002,.026,ridge)
    cap=ramp(.95,1.39,z)
    snowland=np.maximum(snowland,ramp(.62,.88,z)*ramp(2.24,2.91,Y))
    crest=ramp(.008,.065,z-body)
    # The slope of a whole face decides, not of each chip: large clean fields and chutes, rock on the ribs.
    face=blur(z,.030)
    fy,fx=np.gradient(face,1/R)
    lean=np.hypot(fx,fy)
    hold=.31*white+.39*snowland+.22*cap+.10*mid+.02*fine-.40*lean-.05*steep-3.2*(z-face)
    hold+=.08+.10*ramp(-.35,.45,fx+.36*fy)     # more of it lies where the sun shines, on the west and south-west
    hold+=.17*chute+.30*crest+.39*ramp(1.21,1.65,z)
    frost=ramp(.19,.41,hold)*snowland
    frost=np.maximum(frost,snowland*ramp(.007,.016,rim)*.8)
    frost=sat((blur(frost,.013,1)-.40)*4.6)
    # Snow fills the cracks and lies smooth, so a field takes the light as one piece.
    z=mix(z,.65*blur(z,.024,1)+.35*blur(z,.010,1)+.004,.92*frost)
    z=raw+np.clip(z-raw,-.056,.056)
    # Highlight thin lips where two faces meet.
    ridge_line=sat(ramp(.0018,.008,rim)*.83+.38*crown)*hard
    warm=blend(color([116,68,36]),color([192,143,84]),sat(.53+.26*wide+.08*mid+.21*ledge))
    grey=blend(color([92,72,62]),color([160,140,114]),sat(.48+.25*wide+.09*mid+.19*ledge))
    grey=blend(grey,color([74,71,78]),snowland*.87)
    dye=blend(warm,grey,sat(.04+.30*wide+.36*ramp(.51,.95,z)+snowland+.24*crown))
    # Lichen, talus and plants recolonising ledges low on the range.
    moss=ramp(.66,.96,.35*mid+.32*wide+.16*fine+plants+.39-steep*.42)*(1-snowland)
    dye=blend(dye,color([102,105,47]),moss*.79)
    dye=blend(dye,ground,sat(.38*(1-coverage)+.23*plants))
    dye*=np.maximum(.39,1+.073*fine+.085*grain-.34*gullies+.09*crown-.25*fissure)[...,None]
    edge=sat(.44*ramp(.004,.016,rim)+.31*crown*ramp(.22,1.12,dx2+.37*dy2))
    vein=ramp(.28,.037,abs(planes+.33*grain))*(1-gullies)
    edge=sat(edge+.23*vein+.33*crest+.16*ramp(.003,.014,rim))
    dye=blend(dye,color([211,178,129]),edge)
    dye=blend(dye,color([134,102,73]),fan*.43)
    dye=blend(dye,color([72,80,102]),snowland*.40)
    dye*=((1+.114*fine-.29*cut)*(.97+.07*ledge))[...,None]
    # Vary the bounced blue light with the orientation of the snow pocket.
    skylight=sat(.56+.21*(dx2+.44*dy2)+.22*wide+.084*mid-.21*gullies)
    dye=blend(dye,color([214,221,232]),frost)
    dye=blend(dye,color([206,173,121]),ridge_line*(1-snowland)*.58)
    log('coverage',np.mean(coverage),'snow',frost.sum()/max(1,snowland.sum()))
    return z,coverage,dye,snowland,frost,ridge_line,skylight,rubble(z,coverage,dye,fan*(1-.78*snowland),.32*crest,frost)

def link(data):
    ob=bpy.data.objects.new(data.name,data)
    scene.collection.objects.link(ob)
    return ob

def setup(samples):
    global scene,cam,mat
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
    cy.max_bounces=0
    cy.diffuse_bounces=1
    cy.filter_width=1.1
    cam=link(bpy.data.cameras.new('North'))
    scene.camera=cam
    cam.rotation_euler=(math.radians(39),0,0)
    cam.data.type='ORTHO'
    cam.data.sensor_fit='VERTICAL'
    sun=link(bpy.data.lights.new('Late sun','SUN'))
    sun.rotation_euler=Vector((.788,.287,-.545)).to_track_quat('-Z','Y').to_euler()
    sun.data.energy=6.2
    sun.data.angle=math.radians(5)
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
    wire(col.outputs['Color'],diff.inputs[0])
    # A small amount of sky scatter preserves chroma in deep ravines.
    glow=node('Emission')
    glow.inputs[0].default_value=(.014,.017,.028,1)
    add=node('AddShader')
    wire(diff.outputs[0],add.inputs[0])
    wire(glow.outputs[0],add.inputs[1])
    wire(add.outputs[0],node('OutputMaterial').inputs[0])
    mat.cycles.emission_sampling='NONE'
    cam.location=(1.8,S*1.9-C*18,C*1.9+S*18)
    cam.data.ortho_scale=9
    ren.resolution_x=W
    ren.resolution_y=H

def render(z,mask,dye,debris):
    active=mask>.0001
    # Leave an opaque apron around the material fade, for camera filtering.
    keep=blur(active.astype('f'),.026,1)>0.00001
    ids=np.flatnonzero(keep[:-1,:-1].ravel())
    y,x=np.divmod(ids,nx-1)
    corners=(y*nx+x).astype('i')[:,None]+np.array([0,1,nx+1,nx],dtype='i')
    used=np.zeros_like(z,bool).ravel()
    used[corners]=True
    f=(np.cumsum(used,dtype='i')-1)[corners]
    y,x=np.nonzero(used.reshape(z.shape))
    v=np.column_stack((X[0,x],Y[y,0],z[y,x]))
    stones,tris,stonecols=debris
    tris+=len(v)
    v=np.vstack((v,stones))
    mesh=bpy.data.meshes.new('Sculpted ranges')
    mesh.vertices.add(len(v))
    mesh.vertices.foreach_set('co',v.astype('f').ravel())
    mesh.loops.add(f.size+tris.size)
    mesh.loops.foreach_set('vertex_index',np.concatenate([f.ravel(),tris.ravel()]))
    mesh.polygons.add(len(f)+len(tris))
    mesh.polygons.foreach_set('loop_start',np.r_[np.arange(0,f.size,4,dtype='i'),np.arange(f.size,f.size+tris.size,3,dtype='i')])
    mesh.polygons.foreach_set('use_smooth',np.r_[np.ones(len(f),bool),np.zeros(len(tris),bool)])
    mesh.update()
    assert not mesh.validate()
    attr=mesh.color_attributes.new(name='Dye',type='FLOAT_COLOR',domain='POINT')
    linear=((np.vstack((dye[y,x],stonecols))+.055)/1.055)**2.4
    attr.data.foreach_set('color',np.column_stack((linear,np.ones(len(v),'f'))).ravel())
    mesh.materials.append(mat)
    ob=link(mesh)
    log('mesh',len(v),'points',len(f)*2+len(tris),'triangles')
    path=OUT/'render-temp.png'
    scene.render.filepath=str(path)
    result=bpy.ops.render.render(write_still=True)
    assert result=={'FINISHED'}
    img=read(path)
    path.unlink()
    bpy.data.objects.remove(ob,do_unlink=True)
    bpy.data.meshes.remove(mesh)
    log('lit')
    return img

def project(z,mask):
    # North camera, no roll. At fixed x the closest hit is the first
    # crossing of the target v as we walk northwards on the heightfield.
    out=np.zeros((H,W),'f')
    v=np.arange(H,dtype='f')/U+(.5/U-2.6)
    for i in range(W):
        x=(i+.5)*R/U
        j=int(x)
        p=Y[:,0]*S+C*mix(z[:,j],z[:,j+1],x-j)
        a=mix(mask[:,j],mask[:,j+1],x-j)
        k=np.searchsorted(np.maximum.accumulate(p),v).clip(1,ny-1)
        out[:,i]=mix(a[k-1],a[k],sat((v-p[k-1])/np.maximum(.000001,p[k]-p[k-1])))
    return out

def spread(img):
    # Exact squared Euclidean distance transform carrying the nearest
    # nontransparent texel's coordinates. First minimise along each row.
    valid=img[:,:,3]>0
    col=np.arange(W,dtype='i')
    left=np.maximum.accumulate(np.where(valid,col,-100000),axis=1)
    right=np.minimum.accumulate(np.where(valid,col,100000)[:,::-1],axis=1)[:,::-1]
    near=np.where(col-left<right-col,left,right)
    del left,right
    # For each column, each nonempty row offers a parabola of squared
    # distance. Keep its lower envelope, then sample it in reverse order.
    rows=np.flatnonzero(valid.any(1))
    terms=(near-col)**2+np.arange(H,dtype='i')[:,None]**2
    sites=np.empty((len(rows),W),'i')
    cuts=np.empty_like(sites,dtype='f')
    sites[0]=rows[0]
    cuts[0]=-np.inf
    k=np.zeros(W,'i')
    for q in rows[1:]:
        lo=np.zeros(W,'i')
        hi=k+1
        while np.any(hi-lo>1):
            mid=(lo+hi)//2
            p=sites[mid,col]
            survives=terms[q]-terms[p,col]>cuts[mid,col]*(2*(int(q)-p))
            lo=np.where(survives,mid,lo)
            hi=np.where(survives,hi,mid)
        p=sites[lo,col]
        k=hi
        cuts[k,col]=(terms[q]-terms[p,col])/(2*(int(q)-p))
        sites[k,col]=q
    for j in reversed(range(H)):
        while np.any(pop:=cuts[k,col]>j):
            k-=pop
        y=sites[k,col]
        img[j,:,:3]=img[y,near[y,col],:3]

def previews(img):
    if not (SHOTS/'map.png').exists():return log('no game pictures in',SHOTS,'so no previews')
    src=img.copy()
    src[:,:,:3]*=src[:,:,3:]
    for name,ppu,cx,cv in [('map',90,1.3,.461),('zoomed',225,-4.6,.655)]:
        screen=read(SHOTS/(name+'.png'))[:,:,:3]
        h,w=screen.shape[:2]
        y,x=np.ogrid[:h,:w]
        ix=((x.astype('f')+.5-w/2)/ppu+cx-L)*U-.5
        iy=((y.astype('f')+.5-h/2)/ppu+cv+2.6)*U-.5
        n=math.ceil(U/ppu)
        top=np.zeros((h,w,4),'f')
        for j in range(n):
            for k in range(n):
                top+=sample(src,ix+((k+.5)/n-.5)*U/ppu,iy+((j+.5)/n-.5)*U/ppu)
        top/=n*n
        png(OUT/('preview-'+name+'.png'),screen*(1-top[:,:,3:])+top[:,:,:3])

def main():
    z,mask,dye,snow,frost,ridges,skylight,debris=sculpt(raster())
    setup(4 if opt.draft else 24)
    img=render(z,mask,dye,debris)
    a=project(z,mask)
    ice=project(z,snow)
    rgb=img[:,:,:3]
    # Cold open-air shadows and a gentle shoulder in sunlit snow.
    value=rgb[:,:,1]
    shadow=ramp(.77,.18,value)
    snowmask=project(z,frost)
    lip=project(z,ridges)
    rgb[:,:,0]*=1-ice*(.012+.125*shadow)
    rgb[:,:,1]*=1-.038*ice*shadow
    rgb[:,:,2]+=ice*shadow*.057
    # Reflected skylight from the surrounding snowfield brightens the
    # chutes even where the granite walls are in deep cast shadow.
    bounced=blend(color([58,92,152]),color([104,144,200]),project(z,skylight))
    rgb[:]=blend(rgb,np.maximum(rgb,bounced),snowmask*shadow*.81)
    rgb[:]+=blend(color([3,6,10]),color([4,7,13]),ice)*shadow[...,None]
    accent=blend(color([245,210,152]),color([228,237,249]),ice)
    rgb[:]=blend(rgb,accent,lip*(1-.6*ice)*(.08+.48*ramp(.31,.65,value)))
    rgb[:]=np.where(rgb>.82,.82+(rgb-.82)*.55,rgb)
    rgb[:]=np.minimum(.93,rgb)
    # Suppress pigment in the river corridor even when a distant slope
    # lies inside its screen projection. There are 40 source units per map unit.
    for x,y,h,r in json.loads((DATA/'river.json').read_text())['points']:
        i=((x/40-12)-L)*U-.5
        j=((6.75-y/40)*S+h*C+2.6)*U-.5
        extent=math.ceil((r/40+.105)*U)
        x0,x1=max(0,int(i)-extent),min(W,int(i)+extent+1)
        y0,y1=max(0,int(j)-extent),min(H,int(j)+extent+1)
        if y1<=y0 or x1<=x0:continue
        rows,cols=np.ogrid[y0:y1,x0:x1]
        dist=np.hypot(cols-i,rows-j)/U
        np.minimum(a[y0:y1,x0:x1],ramp(r/40+.021,r/40+.095,dist),out=a[y0:y1,x0:x1])
    img[:,:,3]=np.where(img[:,:,3]>.6,a,0)
    img[:,:,3][img[:,:,3]<.002]=0
    log('projected')
    assert not np.any(img[[0,-1],:,3]) and not np.any(img[:,[0,-1],3])
    spread(img)
    log('nearest fill')
    assert np.min(img[:,:,:3].max(2))>0
    png((OUT if opt.draft else DATA)/'peaks.png',img)
    log('baked')
    previews(img)
    log('done')

if __name__=='__main__':main()
