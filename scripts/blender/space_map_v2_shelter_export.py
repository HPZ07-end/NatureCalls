from pathlib import Path
import sys
import bpy

root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
source = root / 'ArtSource/SpaceMapV2/Components/EmergencyShelter.blend'
output = root / 'Assets/Art/SpaceMapV2/Models/EmergencyShelter.fbx'
if output.exists():
    raise RuntimeError('Refusing to overwrite existing shelter FBX')
bpy.ops.wm.open_mainfile(filepath=str(source), load_ui=False)
bpy.ops.object.select_all(action='DESELECT')
for obj in bpy.context.scene.objects:
    if obj.type in {'MESH', 'EMPTY'} and not obj.name.startswith('Person_Proxy'):
        obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, object_types={'MESH', 'EMPTY'},
    axis_forward='-Z', axis_up='Y', apply_unit_scale=True, bake_anim=False,
    add_leaf_bones=False, use_metadata=False, path_mode='STRIP')
print('SPACE_V2_SHELTER_EXPORT_OK')
