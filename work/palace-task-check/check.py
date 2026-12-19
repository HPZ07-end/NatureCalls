import bpy, numpy as np
from io_scene_fbx import parse_fbx
root,_=parse_fbx.parse("Assets/Resources/PalaceTaskModels.fbx")
objs=next(x for x in root.elems if x.id==b'Objects')
meshes={}
for obj in objs.elems:
 if obj.id!=b'Geometry':continue
 name=obj.props[1].split(b'\x00')[0].decode()
 points=np.array(next(x.props[0] for x in obj.elems if x.id==b'Vertices')).reshape((-1,3))
 meshes[name]=[points.min(axis=0).round(4).tolist(),points.max(axis=0).round(4).tolist()]
import json
open("work/palace-task-check/mesh.json","w").write(json.dumps(meshes))
print(len(meshes),[(k,meshes.get(k)) for k in ['ki04_sink','ki04_valve','be01_bed','wrench','mop','ba01_toilet','di01_table','ki01_dishes']])
print([k for k in meshes if k.endswith('_state')])
print([x.props[1].split(b'\0')[0] for x in objs.elems if x.id==b'Material'][:40])
