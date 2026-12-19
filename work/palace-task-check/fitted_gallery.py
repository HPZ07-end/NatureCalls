import bpy, math, json,os
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='Assets/Resources/PalaceTaskModels.fbx')
scene=bpy.context.scene
scene.world=bpy.data.worlds.new('World')
scene.world.color=(.55,.52,.45)
for o in list(scene.objects):o.hide_render=True
layout=json.load(open('work/palace-task-check/fitted.json'))
for n,(key,items) in enumerate(layout.items()):
 x0=sum(p[0] for k,p,s in items)/len(items)
 z0=sum(p[2] for k,p,s in items)/len(items)
 floor=0 if key in ('HA-01','HA-02','HA-04','HA-05','HA-06') else 1.8
 for k,p,s in items:
  ob=bpy.data.objects[k].copy()
  scene.collection.objects.link(ob);ob.hide_render=False
  ob.location=((n%6-2.5)*2.9+x0-p[0],-(n//6)*4+p[2]-z0,p[1]-floor)
  ob.scale=s
bpy.ops.mesh.primitive_plane_add(size=100)
bpy.ops.object.light_add(type='SUN',rotation=(.4,-.35,-.45))
bpy.context.object.data.energy=2
bpy.ops.object.camera_add(location=(0,-42,24))
c=scene.camera=bpy.context.object;c.rotation_euler=(Vector((0,-12,.58))-c.location).to_track_quat('-Z','Y').to_euler()
c.data.type='ORTHO';c.data.ortho_scale=18.2
scene.render.engine='CYCLES';scene.cycles.samples=10;scene.cycles.use_denoising=False
scene.render.resolution_x=1300;scene.render.resolution_y=1330
scene.render.filepath=os.path.abspath('work/palace-task-check/gallery.png')
bpy.ops.render.render(write_still=True)
