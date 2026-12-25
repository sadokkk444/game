# A hero in one picture for the map: the same camera and sun as the trees, and the real shadow on the ground.
# blender -b --factory-startup --python-exit-code 1 -P hero.py -- <out folder> <name> <the hero's rigged model, .glb>
# Then art/map/fantasy/3d/towns/pack.py puts it into the game's picture. Made for Sadok's Mirell (bones UpperArm.L and .R, arms out).
import bpy,sys,runpy,random,json
from pathlib import Path
from math import radians,sin,cos,pi
from mathutils import Vector as V
W=str(Path(__file__).resolve().parents[3]).replace('\\','/'); out,which,model=sys.argv[sys.argv.index('--')+1:][:3]
sys.dont_write_bytecode=True
props=runpy.run_path(W+'/art/map/fantasy/3d/props/build-props.py'); props['setup'](40)
sc=bpy.context.scene; cam=sc.camera; sc.render.threads=4
bpy.ops.import_scene.gltf(filepath=model)
men=[o for o in sc.objects if o.type=='MESH' and len(o.vertex_groups)]
for o in sc.objects:
    if o.type=='MESH' and o not in men: o.hide_render=True
arm=next(o for o in sc.objects if o.type=='ARMATURE')
from mathutils import Matrix
for n,a in (('UpperArm.L',38),('UpperArm.R',-38)):
    p=arm.pose.bones[n]; m=p.matrix.copy(); p.matrix=Matrix.Translation(m.translation)@Matrix.Rotation(radians(a),4,'Y')@Matrix.Translation(-m.translation)@m; bpy.context.view_layer.update()
arm.rotation_mode='XYZ'; arm.rotation_euler.z+=radians(24)
bpy.ops.mesh.primitive_plane_add(size=80); floor=bpy.context.object; floor.is_shadow_catcher=True
PPM=44; x0,x1,y0,y1=(-1.4,4.2,-1.3,2.7)
r=sc.render; r.resolution_x,r.resolution_y=round((x1-x0)*PPM),round((y1-y0)*PPM); cam.data.sensor_fit='HORIZONTAL'; cam.data.ortho_scale=x1-x0
cam.location=cam.rotation_euler.to_matrix()@V(((x0+x1)/2,(y0+y1)/2,30)); cam.data.clip_end=200
def go(k): r.filepath=f'{out}/{which}-{k}.png'; bpy.ops.render.render(write_still=True)
floor.hide_render=True; go('body')
floor.hide_render=False
for o in men: o.visible_camera=False
go('shadow'); floor.hide_render=True
for o in men: o.visible_camera=True
for m in {s.material for o in men for s in o.material_slots}:
    own=m.name.startswith('Owner'); nt=m.node_tree; nt.nodes.clear(); e=nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(float(own),)*3+(1,); nt.links.new(e.outputs[0],nt.nodes.new('ShaderNodeOutputMaterial').inputs[0])
sc.view_settings.view_transform='Raw'; sc.cycles.samples=16; go('mask')
json.dump(dict(ppm=PPM,x0=x0,y0=y0,x1=x1,y1=y1,men=1),open(f'{out}/{which}.json','w'))
