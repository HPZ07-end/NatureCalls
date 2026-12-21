import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='Assets/Resources/PalaceTaskModels.fbx')
for key in ['ki04_sink','ba05_faucet']:
 o=bpy.data.objects[key]
 for mat,i in [(m.name,i) for i,m in enumerate(o.data.materials)]:
  vs=[o.data.vertices[v].co for f in o.data.polygons if f.material_index==i for v in f.vertices]
  print(key,mat, [(round(min(v[j] for v in vs),3),round(max(v[j] for v in vs),3)) for j in range(3)])
  a=[v for v in vs if v.y>.17 and abs(v.x)<.07]
  if a: print('faucet end',sorted(set(tuple(round(c,3) for c in v) for v in a),key=lambda v:-v[2])[:4])
