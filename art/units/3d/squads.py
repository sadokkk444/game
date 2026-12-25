# Companies of the infantryman in one picture each: the same sun as the trees, and their real shadows on the ground and on each other.
# blender -b --factory-startup --python-exit-code 1 -P squads.py -- <out folder> <few, some or many>
# Then art/map/fantasy/3d/towns/pack.py puts them into the game's picture.
import bpy,sys,runpy,random,json
from pathlib import Path
from math import radians,sin,cos,pi
from mathutils import Vector as V
W=str(Path(__file__).resolve().parents[3]).replace('\\','/'); out,which=sys.argv[sys.argv.index('--')+1:][:2]
sys.dont_write_bytecode=True
props=runpy.run_path(W+'/art/map/fantasy/3d/props/build-props.py'); props['setup'](40)
sc=bpy.context.scene; cam=sc.camera; sc.render.threads=4
bpy.ops.import_scene.gltf(filepath=W+'/art/units/3d/infantry.glb')
src=[o for o in sc.objects if o.type=='MESH'][0]; src.rotation_mode='XYZ'
bpy.ops.mesh.primitive_plane_add(size=80); floor=bpy.context.object; floor.is_shadow_catcher=True
owner=next(s.material for s in src.material_slots if s.material.name.startswith('Owner'))
wood=bpy.data.materials.new('Pole'); wood.use_nodes=True; wood.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.10,.05,.025,1)
cloth=bpy.data.materials.new('Owner banner'); cloth.use_nodes=True; b=cloth.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(.62,.62,.62,1); b.inputs['Roughness'].default_value=.9
men=[]
def man(x,y,yaw,s=1,lean=0):
    o=src.copy(); sc.collection.objects.link(o); o.location=(x,y,0); o.scale=(s,s,s); o.rotation_euler=(radians(lean),0,radians(yaw)); men.append(o)
def banner(x,y,yaw):
    bpy.ops.mesh.primitive_cylinder_add(vertices=10,radius=.035,depth=4.9,location=(x,y,2.45)); p=bpy.context.object; p.data.materials.append(wood); men.append(p)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=.08,location=(x,y,4.92)); k=bpy.context.object; k.data.materials.append(wood); men.append(k)
    n,m=26,18; vs=[];fs=[]
    for j in range(m+1):
        for i in range(n+1):
            u,v=i/n,j/m; L=1.55*u*(1-.17*max(0,(u-.55)/.45)*(1-abs(2*v-1))); w=.17*u**.7*sin(7.2*u+1.2*v)
            vs.append((L*.97,w,-.02-1.02*v-.13*u*u+.03*sin(6*u)))
            if i and j: a=len(vs)-1; fs.append((a-n-2,a-n-1,a,a-1))
    me=bpy.data.meshes.new('Banner'); me.from_pydata(vs,[],fs); me.polygons.foreach_set('use_smooth',[True]*len(fs)); me.materials.append(cloth)
    o=bpy.data.objects.new('Banner',me); sc.collection.objects.link(o); o.location=(x,y,4.8); o.scale=(1.75,1.75,1.75); o.rotation_euler=(0,0,radians(yaw)); men.append(o)
random.seed(7)
FORM={'few':(1,3),'some':(2,4),'many':(3,4)}      # how many blocks of men, and how deep; each block is four men wide
blocks,ranks=FORM[which]; wide=4; gap,deep,room,face=1.3,1.62,1.5,26
t=radians(face)
def at(x,y): return x*cos(t)-y*sin(t),x*sin(t)+y*cos(t)      # the ranks stand across the way the men look
spots=[]; step=wide*gap+room
for b in range(blocks):
    mx=(b-(blocks-1)/2)*step; my=random.uniform(-.35,.35)
    for r in range(ranks):
        for i in range(wide):
            x,y=at(mx+(i-(wide-1)/2)*gap+(.3 if r%2 else -.1)+random.uniform(-.2,.2),my+(r-(ranks-1)/2)*deep+random.uniform(-.24,.24))
            man(x,y,face+random.uniform(-12,12),random.uniform(.94,1.06),random.uniform(-3,3)); spots.append((x,y,2.35))
x,y=at(.4,-(ranks+1.0)/2*deep-.35); man(x,y,face-6,1.06); spots.append((x,y,2.4))       # who leads them
for b in range(blocks):                                                                   # each block has its banner
    x,y=at((b-(blocks-1)/2)*step-.3,(ranks/2+.25)*deep); banner(x,y,14+random.uniform(-6,6)); spots.append((x,y,4.9))
src.hide_render=True
S,C=sin(radians(51)),cos(radians(51)); PPM=34
X=[p for x,y,h in spots for p in (x-1.0,x+1.1,x+1.446*h+.5)]+[x+3.2 for x,y,h in spots if h>4]
Y=[p for x,y,h in spots for p in (y*S-.75,y*S+h*C+.4,(y+.527*h)*S+.4)]
x0,x1,y0,y1=min(X)-.8,max(X)+.3,min(Y)-.8,max(Y)+.3
r=sc.render; r.resolution_x,r.resolution_y=round((x1-x0)*PPM),round((y1-y0)*PPM); x1,y1=x0+r.resolution_x/PPM,y0+r.resolution_y/PPM
cam.data.sensor_fit='HORIZONTAL'; cam.data.ortho_scale=x1-x0
cam.location=cam.rotation_euler.to_matrix()@V(((x0+x1)/2,(y0+y1)/2,40)); cam.data.clip_end=300
def go(k): r.filepath=f'{out}/{which}-{k}.png'; bpy.ops.render.render(write_still=True)
floor.hide_render=True; go('body')
floor.hide_render=False
for o in men: o.visible_camera=False
go('shadow'); floor.hide_render=True
for o in men: o.visible_camera=True
for m in {s.material for o in men for s in o.material_slots}:
    own=m.name.startswith('Owner'); nt=m.node_tree; nt.nodes.clear(); e=nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(float(own),)*3+(1,); nt.links.new(e.outputs[0],nt.nodes.new('ShaderNodeOutputMaterial').inputs[0])
sc.view_settings.view_transform='Raw'; sc.cycles.samples=16; go('mask')
json.dump(dict(ppm=PPM,x0=x0,y0=y0,x1=x1,y1=y1,men=blocks*ranks*wide+1),open(f'{out}/{which}.json','w'))
