import bpy, math
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='Assets/Resources/PalaceTaskModels.fbx')
scene=bpy.context.scene
scene.world=bpy.data.worlds.new('World')
scene.world.color=(.42,.4,.35)
for o in list(scene.objects):
 if o.type!='MESH':continue
 o.hide_render=True
for k,position,size in [('ki04_sink',(.15,0,.75),(.55,.45,.45)),('ki04_valve',(-.3,.2,1),(.24,.18,.24)),('wrench',(-.16,-.44,.035),(.10,.32,.07)),('drain_auger',(-.55,.12,.42),(.08,.08,.42)),('be02_wardrobe',(1.24,.56,.95),(.7,.45,1.2)),('be01_bed',(-1.68,.45,.45),(1.2,1.5,.35))]:
 o=bpy.data.objects[k];o.hide_render=False
 print(k,tuple(round(s,2) for s in o.dimensions),tuple(round(s,2) for s in o.rotation_euler))
 o.location=position;o.scale=(size[0],size[2],size[1])
bpy.ops.mesh.primitive_plane_add(size=100)
bpy.ops.object.light_add(type='AREA',location=(1,-2,4))
l=bpy.context.object;l.data.energy=260;l.data.shape='DISK';l.data.size=3
bpy.ops.object.camera_add(location=(-2.4,-5,2.7))
c=scene.camera=bpy.context.object;c.rotation_euler=(Vector((-.12,0,.66))-c.location).to_track_quat('-Z','Y').to_euler()
c.data.type='ORTHO';c.data.ortho_scale=4.5
scene.render.engine='CYCLES';scene.cycles.samples=4;scene.cycles.use_denoising=False
scene.render.resolution_x=820;scene.render.resolution_y=480
scene.render.filepath='//work/palace-task-check/props.png'
import os
scene.render.filepath=os.path.abspath('work/palace-task-check/props.png')
bpy.ops.render.render(write_still=True)
