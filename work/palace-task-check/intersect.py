import bpy, json, itertools
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='Assets/Resources/PalaceTaskModels.fbx')
layout=json.load(open('work/palace-task-check/fitted.json'))
problems=[]
for t,a in [("all",sum(layout.values(),[]))]:
 trees=[]
 for k,p,s in a:
  if '_state' in k: continue
  ob=bpy.data.objects[k]
  verts=[Vector([p[0]-v.co.x*s[0],p[1]+v.co.y*s[1],p[2]+v.co.z*s[2]]) for v in ob.data.vertices]
  b=BVHTree.FromPolygons(verts,[tuple(f.vertices) for f in ob.data.polygons])
  trees.append((k,b,p))
 for (n,b,p),(m,c,q) in itertools.combinations(trees,2):
  if 'stand' in [m,n] and n[2:4].isdigit() or n=='stand' and m[2:4].isdigit():continue
  if b.overlap(c):problems.append((t,n,m,[round(v,2) for v in p],[round(v,2) for v in q]))
print("mesh intersections",len(problems),problems)

