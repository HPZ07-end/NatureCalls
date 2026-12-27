from pathlib import Path
import sys
import bpy

root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
source = root / 'ArtSource/SpaceMapV2/Components/CabinDoor.blend'
output = root / 'Assets/Art/SpaceMapV2/Models/CabinDoor.fbx'
if output.exists():
    raise RuntimeError('Refusing to overwrite existing V2 door model')
bpy.ops.wm.open_mainfile(filepath=str(source), load_ui=False)
for obj in list(bpy.context.scene.objects):
    if obj.type == 'CURVE':
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.convert(target='MESH')
bpy.ops.object.select_all(action='DESELECT')
for obj in bpy.context.scene.objects:
    if obj.type in {'MESH', 'EMPTY'}:
        obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, object_types={'MESH', 'EMPTY'},
    axis_forward='-Z', axis_up='Y', apply_unit_scale=True, bake_anim=False,
    add_leaf_bones=False, use_metadata=False, path_mode='STRIP')
print('SPACE_V2_DOOR_EXPORT_OK')
