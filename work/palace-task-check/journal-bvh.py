import bpy, json, itertools, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='Assets/Resources/PalaceTaskModels.fbx')
layout=json.load(open('work/palace-task-check/journal-layout.json'))
props=json.load(open('work/palace-task-check/props.json'))
problems=[]
trees=[]
def tree(ob,verts):
 return BVHTree.FromPolygons(verts,[tuple(f.vertices) for f in ob.data.polygons])
for t,a in layout.items():
 for k,p,s in a:
  ob=bpy.data.objects[k]
  verts=[Vector([p[0]-v.co.x*s[0],p[1]+v.co.y*s[1],p[2]+v.co.z*s[2]]) for v in ob.data.vertices]
  trees.append((t,k,tree(ob,verts),p))
for (t,n,b,p),(u,m,c,q) in itertools.combinations(trees,2):
 if b.overlap(c): problems.append((t,n,u,m))
print("task intersections",problems)
cache={};heights={}
for name,q,y,w,scl in props:
 if name not in 'Cabinet Wardrobe DiningTable Worktable Flowers Service Teacup Cookware StorageRack Barrel Bench Chair Candelabrum Luggage Bath Bed Sink Fireplace'.split():continue
 near=[(t,n,b,p) for t,n,b,p in trees if not n[2:4].isdigit() and math.dist(p,q)<2.6]
 if not near:continue
 if name not in cache:
  bpy.ops.import_scene.fbx(filepath='Assets/Art/Palace/Models/'+name+'.fbx')
  cache[name]=[(ob,[ob.matrix_world@v.co for v in ob.data.vertices]) for ob in bpy.context.selected_objects if ob.type=='MESH']
 for ob,vs in cache[name]:
  verts=[]
  for v in vs:
   x=-v.x*scl[0];z=-v.y*scl[2]
   verts.append(Vector((q[0]+x*(1-2*y*y)+z*2*y*w,q[1]+v.z*scl[1],q[2]-2*y*w*x+z*(1-2*y*y))))
  c=tree(ob,verts)
  for t,n,b,p in near:
   if b.overlap(c):problems.append((t,n,name,p))
   hit=c.ray_cast(Vector((p[0],p[1]+.02,p[2])), Vector((0,-1,0)), 2)[0]
   if hit:heights[tuple(p)]=max(heights.get(tuple(p),-1),hit.y)
print('map intersections',len(problems),problems[:18])
mesh=json.load(open('work/palace-task-check/mesh.json'))
for t,a in layout.items():
 for k,p,s in a:
  if k[2:4].isdigit():continue
  bottom=p[1]+mesh[k][0][1]*s[1]
  floor=0 if t in ('HA-01','HA-04') else 1.8
  gap=bottom-max(floor,heights.get(tuple(p),-1))
  if gap>.012:print('gap',t,k,p,round(gap,3))
