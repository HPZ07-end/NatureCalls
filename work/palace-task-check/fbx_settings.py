from io_scene_fbx import parse_fbx
for name in ['Assets/Resources/PalaceTaskModels.fbx','Assets/Art/Palace/Models/Sink.fbx']:
 root,_=parse_fbx.parse(name)
 settings=next(x for x in root.elems if x.id==b'GlobalSettings')
 objs=next(x for x in root.elems if x.id==b'Objects')
 print(name,[(x.props[0],x.props[-1]) for x in settings.elems[-1].elems if x.props[0] in (b'UnitScaleFactor',b'UpAxis')])
 models=[x for x in objs.elems if x.id==b'Model']
 print('models',len(models))
 for m in models[:2]:print(m.props[1],[(x.props[0],x.props[4:]) for x in next(x for x in m.elems if x.id==b'Properties70').elems if b'Lcl' in x.props[0]])

