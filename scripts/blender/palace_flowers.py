"""Blender 4.5 -b --factory-startup -P scripts/blender/palace_flowers.py"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from palace_tasks import assemble, ball, bpy, finished, m, pi, ring, rod, root, tool

tool("water_can")
# Perforated rose at the tip of the brass spout.
rod((-.76, 0, .67), (-.84, 0, .76), .06, "Gilt", .15)
assemble("WateringCan", 0, 1)
for wilted in (False, True):
    for i in range(9):
        a = i * 2.4
        x, y = .23*m.cos(a), .23*m.sin(a)
        z = .48 + (i % 4)*.07
        tip = z - .16 if wilted else z + .11
        leaf = "Walnut" if wilted else "Leaf"
        rod((0, 0, 0), (x*.77, y*.77, z), .012, leaf)
        rod((x*.77, y*.77, z), (x, y, tip), .013, leaf)
        ball((x*.61, y*.61, z*.8), (.097, .038, .017), leaf)
        for j in range(5):
            b = j*2*pi/5
            ball((x+.05*m.cos(b), y+.05*m.sin(b), tip), (.048, .044, .028),
                 "Copper" if wilted else "Rose" if i % 2 else "Linen")
        ball((x, y, tip+.025), (.032, .032, .02), "Gilt")
    ring((0, 0, .12), .067, .013, "Gilt")
    assemble("Wilted" if wilted else "Bouquet", 0, 1)
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=str(root / "Assets/Art/Palace/Models/Floristry.fbx"),
    use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
    bake_space_transform=True, apply_scale_options="FBX_SCALE_UNITS", bake_anim=False)
print("FLORISTRY", [(ob.name, len(ob.data.vertices)) for ob in finished])
