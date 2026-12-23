"""Blender 4.5 or 5: blender --background --factory-startup --python scripts/palace_items.py"""
from pathlib import Path
import bpy
from math import pi, sin, cos

out = Path(__file__).resolve().parents[1] / "Assets/Resources/PalaceItems"
out.mkdir(exist_ok=True)
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete()
parts = []


def material(name, color):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    # Blender 5 always gives materials nodes, and the exporter then reads the shader, not diffuse_color.
    shader = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
    if shader:
        shader.inputs["Base Color"].default_value = (*color, 1)
    return mat


gold = material("Ormolu", (.92, .52, .09))
ivory = material("Ivory", (.95, .85, .64))


def part(op, mat=gold, **kwargs):
    op(**kwargs)
    obj = bpy.context.object
    obj.data.materials.append(mat)
    parts.append(obj)
    return obj


def ring(x, z, r, wire=.006, upright=False):
    part(bpy.ops.mesh.primitive_torus_add, major_radius=r, minor_radius=wire,
         major_segments=32, minor_segments=8, location=(x, 0, z),
         rotation=(pi/2 if upright else 0, 0, 0))


def stem(x, z, r, h, mat=gold, tilt=0):
    part(bpy.ops.mesh.primitive_cylinder_add, mat, vertices=24, radius=r,
         depth=h, location=(x, 0, z), rotation=(0, tilt, 0))


def jewel(x, y, z, size, mat):
    part(bpy.ops.mesh.primitive_uv_sphere_add, mat, segments=24, ring_count=12,
         location=(x, y, z)).scale = size


def finish(name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.origin_set(type="ORIGIN_GEOMETRY", center="BOUNDS")
    obj.location = (0, 0, 0)
    parts.clear()


for name, color, radius in [
    ("Coffee", (.12, .035, .012), .073), ("Calm", (.42, .48, .57), .055),
    ("Laxative", (.78, .19, .025), .061), ("Relief", (.03, .45, .35), .065)
]:
    enamel = material(name + "Enamel", color)
    stem(0, .01, radius*.83, .02)
    jewel(0, 0, .086, (radius, radius, .089), enamel)
    stem(0, .17, .025, .065, ivory)
    for z, r in [(.023, radius*.72), (.153, radius*.66), (.193, .026)]:
        ring(0, z, r)
    stem(0, .206, .024, .02)
    jewel(0, 0, .225, (.019, .019, .017), enamel)
    for i in range(8):
        a = pi*i/4
        jewel(radius*cos(a), radius*sin(a), .085, (.008, .008, .024), gold)
    if name == "Coffee":
        ring(-.078, .104, .045, .01, True)
        stem(.086, .128, .016, .12, gold, .55)
        stem(.12, .18, .02, .012, ivory, .55)
    finish(name)

stem(0, 0, .009, .164)
for z in (-.052, .052):
    ring(0, z, .011)
for x in (-.026, .026):
    ring(x, .106, .027, .007, True)
ring(0, .139, .021, .006, True)
for z in (-.075, -.049):
    part(bpy.ops.mesh.primitive_cube_add, location=(.018, 0, z)).scale = (.018, .008, .008)
finish("Key")

stem(0, .012, .082, .024)
stem(0, .034, .074, .02, ivory)
ring(0, .045, .07)
for i in range(10):
    a = pi*i/5
    jewel(.037*cos(a), .037*sin(a), .06, (.019, .019, .029), gold)
jewel(0, 0, .084, (.035, .035, .043), gold)
ring(0, .117, .024)
finish("Weight")
# Scraper: a broad ivory blade on a gilt shaft, with an enamel grip.
grip = bpy.data.materials["ReliefEnamel"]
part(bpy.ops.mesh.primitive_cube_add, ivory, location=(0, 0, -.1)).scale = (.055, .005, .04)
part(bpy.ops.mesh.primitive_cube_add, location=(0, 0, -.057)).scale = (.04, .009, .009)
part(bpy.ops.mesh.primitive_cube_add, location=(0, 0, -.137)).scale = (.056, .006, .005)
stem(0, -.012, .009, .085)
jewel(0, 0, .072, (.019, .019, .055), grip)
for z, r in [(.024, .014), (.118, .014)]:
    ring(0, z, r)
jewel(0, 0, .134, (.014, .014, .014), gold)
finish("Scraper")
# The four other clean-up rewards. Red marks what touches the floor or the deposit.
silver = material("Silver", (.62, .66, .7))
rose = material("RoseEnamel", (.86, .2, .36))
velvet = material("Velvet", (.5, .04, .09))


def block(x, y, z, size, mat=gold, tilt=0):
    part(bpy.ops.mesh.primitive_cube_add, mat, location=(x, y, z), rotation=(tilt, 0, 0)).scale = size


# Wide mop: a tall gilt shaft on a head almost as wide as the handle is long.
stem(0, 0, .013, .8)
jewel(0, 0, .41, (.024, .024, .03), rose)
for z in (-.3, .28):
    ring(0, z, .018)
block(0, 0, -.41, (.3, .035, .018))
for i in range(15):
    block(-.28 + i*.04, 0, -.46, (.017, .045 + .008*(i % 2), .038), ivory)
finish("WideMop")

# Rose-water bottle with a squeeze bulb and a nozzle.
jewel(0, 0, .06, (.058, .058, .062), rose)
stem(0, .005, .04, .012)
stem(0, .125, .02, .035)
ring(0, .11, .03)
stem(0, .15, .028, .014)
stem(-.045, .15, .008, .07, gold, pi/2)
stem(-.085, .15, .015, .012, gold, pi/2)
stem(.04, .15, .006, .05, gold, pi/2)
jewel(.09, 0, .15, (.036, .028, .028), velvet)
for i in range(6):
    a = pi*i/3
    jewel(.052*cos(a), .052*sin(a), .075, (.01, .01, .016), gold)
finish("Sprayer")

# Clockwork turtle, facing +Y in Blender, which the exporter turns into Unity's forward.
jewel(0, 0, .05, (.085, .1, .055), silver)
ring(0, .038, .092, .009)
for i in range(6):
    a = pi*i/3
    jewel(.05*cos(a), .058*sin(a), .083, (.02, .02, .012), gold)
jewel(0, 0, .101, (.022, .022, .012), gold)
jewel(0, .125, .05, (.027, .034, .025), silver)
for x in (-.014, .014):
    jewel(x, .148, .06, (.006, .006, .006), velvet)
for x in (-.075, .075):
    for y in (-.065, .065):
        jewel(x, y, .017, (.026, .03, .016), gold)
stem(0, .125, .006, .045)
for x in (-.018, .018):
    ring(x, .155, .015, .005, True)
finish("Turtle")

# Royal seal: a fat grip, a crown and a red die.
stem(0, .008, .062, .016, velvet)
stem(0, .026, .068, .02)
stem(0, .06, .02, .06)
jewel(0, 0, .115, (.036, .036, .042), ivory)
ring(0, .15, .024)
for i in range(5):
    a = 2*pi*i/5
    jewel(.024*cos(a), .024*sin(a), .165, (.007, .007, .015), gold)
jewel(0, 0, .175, (.01, .01, .01), rose)
finish("Stamp")
bpy.ops.export_scene.fbx(filepath=str(out / "PalaceItems.fbx"), object_types={"MESH"},
                         bake_space_transform=True, bake_anim=False)
