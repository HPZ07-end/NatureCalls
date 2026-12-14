from pathlib import Path
import sys
import bpy

root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
source = root / 'ArtSource/SpaceMapV2/Components/ToiletCapsule.blend'
output = root / 'Assets/Art/SpaceMapV2/Models/ToiletCapsule.fbx'
if output.exists():
    raise RuntimeError('Refusing to overwrite existing capsule FBX')
bpy.ops.wm.open_mainfile(filepath=str(source), load_ui=False)
bpy.ops.object.select_all(action='DESELECT')
for obj in bpy.context.scene.objects:
    if obj.type in {'EMPTY', 'MESH'} and not obj.name.startswith('Reference_Person'):
        obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, object_types={'EMPTY', 'MESH'},
    axis_forward='-Z', axis_up='Y', apply_unit_scale=True, bake_anim=False,
    add_leaf_bones=False, use_metadata=False, path_mode='STRIP')
print('SPACE_V2_CAPSULE_EXPORT_OK')
