from pathlib import Path
import sys
import bpy

root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
source = root / 'ArtSource/SpaceMapV2/Components'
output = root / 'Assets/Art/SpaceMapV2/Models'
for name in ('ToolCabinet', 'Tools'):
    destination = output / (name + '.fbx')
    if destination.exists():
        raise RuntimeError('Refusing to overwrite existing model: ' + str(destination))
    bpy.ops.wm.open_mainfile(filepath=str(source / (name + '.blend')), load_ui=False)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in bpy.context.scene.objects:
        if obj.type in {'EMPTY', 'MESH'}:
            obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(destination), use_selection=True, object_types={'EMPTY', 'MESH'},
        axis_forward='-Z', axis_up='Y', apply_unit_scale=True, bake_anim=False,
        add_leaf_bones=False, use_metadata=False, path_mode='STRIP')
    print('SPACE_V2_TOOL_EXPORT_OK|' + name)
