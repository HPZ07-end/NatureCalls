from pathlib import Path
import sys
import bpy

root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
source = root / 'ArtSource/SpaceMapV2/Cabin/Carbin_Damaged.blend'
output = root / 'Assets/Art/SpaceMapV2/Models/Cabin_C_DamageParts.fbx'
if output.exists():
    raise RuntimeError('Refusing to overwrite existing damage model')
bpy.ops.wm.open_mainfile(filepath=str(source), load_ui=False)
bpy.ops.object.select_all(action='DESELECT')
names = {'Cabin_C_Placement', 'C_WallSide', 'C_WallSide.001', 'C_WallBelow', 'C_WallAbove',
         'C_Repair_Intact', 'C_Repair_Broken', 'C_SteelPlate_Target'}
for obj in bpy.context.scene.objects:
    if obj.name in names:
        obj.hide_set(False)
        obj.hide_viewport = False
        obj.hide_render = False
        obj.select_set(True)
if len(bpy.context.selected_objects) != len(names):
    raise RuntimeError('Missing C cabin damage components')
bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, object_types={'EMPTY', 'MESH'},
    axis_forward='-Z', axis_up='Y', apply_unit_scale=True, bake_anim=False,
    add_leaf_bones=False, use_metadata=False, path_mode='STRIP')
print('SPACE_V2_DAMAGE_PARTS_EXPORTED')
