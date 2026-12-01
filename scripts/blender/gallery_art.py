"""Author Gallery props. Run Blender headless with --python and the project root after --."""

from math import cos, pi, sin
from pathlib import Path
import sys

import bpy
from mathutils import Vector


ROOT = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
EXPORT_ONLY = set(sys.argv[sys.argv.index('--') + 2:])
OUTPUT = ROOT / 'Assets' / 'Art' / 'Gallery'
SOURCE = ROOT / 'ArtSource' / 'Gallery.blend'
OUTPUT.mkdir(parents=True, exist_ok=True)
SOURCE.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = 'METRIC'
bpy.context.preferences.filepaths.save_version = 0

COLORS = {
    'Gold': (0.69, 0.40, 0.11), 'Rose': (0.64, 0.25, 0.32), 'Ivory': (0.93, 0.82, 0.65),
    'Porcelain': (0.90, 0.88, 0.79), 'Candle': (1.0, 0.72, 0.39), 'Crystal': (0.81, 0.89, 0.95),
    'Copper': (0.59, 0.24, 0.10), 'Walnut': (0.36, 0.18, 0.095), 'Sage': (0.28, 0.43, 0.24),
    'Leaf': (0.38, 0.55, 0.24), 'PaleLeaf': (0.67, 0.69, 0.31), 'Lilac': (0.65, 0.58, 0.77),
    'Slate': (0.12, 0.19, 0.31), 'Plum': (0.37, 0.14, 0.31), 'Vermilion': (0.87, 0.25, 0.11),
    'PopRed': (0.74, 0.14, 0.095), 'PopTeal': (0.32, 0.63, 0.64), 'Moss': (0.24, 0.36, 0.22),
    'Mirror': (0.65, 0.78, 0.76), 'Dark': (0.095, 0.074, 0.071), 'Water': (0.34, 0.16, 0.13),
}
materials = {}
for name, color in COLORS.items():
    mat = bpy.data.materials.new('Gallery_' + name)
    mat.diffuse_color = (*color, 1)
    materials[name] = mat

assets = []
current = []


def finish(name, material):
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(materials[material])
    current.append(obj)
    return obj


def box(name, position, dimensions, material, bevel=0.):
    bpy.ops.mesh.primitive_cube_add(size=1, location=position)
    obj = finish(name, material)
    obj.dimensions = dimensions
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = obj.modifiers.new('Soft edges', 'BEVEL')
        mod.width = bevel
        mod.segments = 3
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def bead(name, position, dimensions, material, segments=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=8, radius=1, location=position)
    obj = finish(name, material)
    obj.scale = dimensions
    for face in obj.data.polygons:
        face.use_smooth = True
    return obj


def cone(name, position, lower, upper, depth, material, sides=24):
    bpy.ops.mesh.primitive_cone_add(vertices=sides, radius1=lower, radius2=upper, depth=depth, location=position)
    return finish(name, material)


def tube(name, points, radius, material, closed=False, smooth=True):
    curve = bpy.data.curves.new(name, 'CURVE')
    curve.dimensions = '3D'
    curve.resolution_u = 12
    curve.bevel_depth = radius
    curve.bevel_resolution = 3
    spline = curve.splines.new('BEZIER' if smooth else 'POLY')
    if smooth:
        spline.bezier_points.add(len(points) - 1)
        for cp, xyz in zip(spline.bezier_points, points):
            cp.co = xyz
            cp.handle_left_type = cp.handle_right_type = 'AUTO'
    else:
        spline.points.add(len(points) - 1)
        for cp, xyz in zip(spline.points, points):
            cp.co = (*xyz, 1.)
    spline.use_cyclic_u = closed
    bpy.ops.object.select_all(action='DESELECT')
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target='MESH')
    return finish(name, material)


def mesh(name, verts, faces, material):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    data.update()
    data.materials.append(materials[material])
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    current.append(obj)
    return obj


def rounded_loop(rx, ry, z, count=48):
    def soft(value):
        return (1 if value >= 0 else -1) * abs(value) ** .62
    return [(rx * soft(cos(a)), ry * soft(sin(a)), z) for a in (2 * pi * i / count for i in range(count))]


def export(name):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in current:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = current[0]
    if not EXPORT_ONLY or name in EXPORT_ONLY:
        bpy.ops.export_scene.fbx(filepath=str(OUTPUT / f'{name}.fbx'), use_selection=True,
                                object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                                apply_unit_scale=True, bake_anim=False, path_mode='STRIP')
    assets.append((name, current.copy()))
    current.clear()


# The chandelier is authored below its ceiling canopy (origin at the ceiling).
cone('Canopy', (0, 0, -.035), .14, .17, .07, 'Gold')
for i in range(6):
    z = -.115 - .075 * i
    coords = [(.035 * cos(a), 0, z + .052 * sin(a)) for a in (i * pi / 8 for i in range(16))]
    if i % 2:
        coords = [(y, x, z) for x, y, z in coords]
    tube('Chain link', coords, .007, 'Gold', True, False)
bead('Scrolled body', (0, 0, -.70), (.25, .25, .18), 'Gold')
for i in range(8):
    a = i * pi / 4
    radial = Vector((cos(a), sin(a), 0))
    arm = [(radial.x * r, radial.y * r, z) for r, z in [(0.12, -.64), (.35, -.84), (.63, -.78), (.70, -.55)]]
    tube('Gilt arm', arm, .023, 'Gold')
    x, y = radial.x * .70, radial.y * .70
    cone('Candle cup', (x, y, -.53), .072, .098, .09, 'Gold')
    bead('Frosted bulb', (x, y, -.42), (.081, .081, .108), 'Candle')
    for j in range(2):
        r = .27 + .12 * j
        bead('Cut crystal', (radial.x * r, radial.y * r, -.91 + .08 * j), (.034, .034, .078), 'Crystal', 10)
bead('Drop crystal', (0, 0, -.99), (.077, .077, .113), 'Crystal')
export('RococoChandelier')

for direction in (-1, 1):
    vertices = []
    for column in range(33):
        t = column / 32
        for row in range(13):
            f = row / 12
            x = direction * (0.25 + 1.55*t + .30 * f * (1-t))
            y = (.05 + .025 * f) * sin(t * pi * 15) + .13 * f * f
            z = 2.65 - f * (2.30 - .60 * (1-t)) - .12 * sin(pi*t) * (1-f)
            vertices.append((x, y, z))
    faces = [(c*13+r, c*13+r+1, (c+1)*13+r+1, (c+1)*13+r) for c in range(32) for r in range(12)]
    curtain = mesh('Pleated velvet', vertices, faces, 'Rose')
    solidify = curtain.modifiers.new('Two visible sides', 'SOLIDIFY')
    solidify.thickness = .012
    bpy.context.view_layer.objects.active = curtain
    bpy.ops.object.modifier_apply(modifier=solidify.name)
    tube('Tieback', [(direction*(1.46 + .26*cos(i*pi/8)), .10+.15*sin(i*pi/8), .95)
                    for i in range(16)], .02, 'Gold', True, False)
tube('Curtain rail', [(-1.98, 0, 2.68), (1.98, 0, 2.68)], .032, 'Gold')
export('RococoCurtain')

for direction in (-1, 1):
    for i in range(4):
        shift = i * .245
        points = [(direction*(.13+shift), -.014, .06+i*.015), (direction*(.25+shift), 0, .25),
                  (direction*(.42+shift), 0, .30), (direction*(.51+shift), 0, .17),
                  (direction*(.41+shift), 0, .13)]
        tube('Shell scroll', points, .019 if i else .023, 'Gold')
bead('Rosette', (0, 0, .21), (.09, .04, .09), 'Rose')
export('RococoFrieze')

box('Terracotta planter', (0, 0, .24), (1.40, .43, .48), 'Ivory', .05)
box('Earth', (0, 0, .47), (1.24, .34, .035), 'Walnut', .025)
for i, x in enumerate([-.53, -.31, -.12, .10, .31, .51]):
    height = .88 + .11 * sin(i * 3)
    y = .06 * sin(i * 4)
    tube('Plant stem', [(x, 0, .47), (x + .07, y, .70), (x+.02, y, height)], .012, 'Sage')
    for j in [-1, 1]:
        leaf = bead('Leaf', (x + j*.11, y, height-.13), (.13, .043, .037), 'Leaf' if i % 2 else 'PaleLeaf')
        leaf.rotation_euler.y = j * .53
    for j in range(5):
        a = j * 2*pi/5
        bead('Petal', (x + .02 + .047*cos(a), y + .047*sin(a), height), (.053, .043, .022), 'Lilac')
    bead('Flower heart', (x+.02, y, height+.012), (.026, .026, .021), 'Candle')
export('ImpressionistPlanter')

pipe = [(-.88, 0, .14), (-.73, 0, .59), (-.79, -.12, 1.18), (-.36, -.10, 1.48), (.10, -.03, 1.39), (.42, 0, 1.73), (.84, 0, 1.78)]
tube('Winding supply pipe', pipe, .054, 'Copper')
for x, y, z in (pipe[1], pipe[4], pipe[-1]):
    box('Pipe bracket', (x, y+.025, z), (.18, .11, .075), 'Gold', .01)
export('ExpressionistPipe')

outline = [(-.46, 0, .14), (-.41, 0, .43), (-.49, 0, .80), (-.37, 0, 1.13), (-.32, 0, 1.69),
           (.59, 0, 1.81), (.40, 0, 1.44), (.41, 0, 1.12), (.31, 0, .69), (.39, 0, .18)]
panel = mesh('Bent stall leaf', outline, [tuple(range(len(outline)))], 'Plum')
solidify = panel.modifiers.new('Leaf thickness', 'SOLIDIFY')
solidify.thickness = .075
bpy.context.view_layer.objects.active = panel
bpy.ops.object.modifier_apply(modifier=solidify.name)
tube('Bent timber edge', outline, .036, 'Vermilion', True, False)
box('Latch plate', (.26, -.065, .94), (.20, .03, .09), 'Gold', .015)
tube('Crooked latch', [(.20,-.10,.92), (.31,-.13,.97), (.39,-.11,.99)], .022, 'Gold')
export('ExpressionistDoor')

for mat, scale, y in [('Vermilion', 1.07, 0), ('Gold', 1.02, -.025)]:
    coords = [(scale*x, y, scale*z) for x, z in [(-.31,.05),(-.39,.37),(-.25,.77),(-.34,1.03),
                 (-.09,1.17),(.32,.97),(.39,.65),(.27,.33),(.33,.08),(.02,-.02)]]
    tube('Wavering frame', coords, .037, mat, True)
mesh('Recessed mirror', [(x, .002, z) for x, z in [(-.29,.05),(-.37,.37),(-.23,.77),(-.32,1.02),(-.09,1.13),
     (.29,.96),(.36,.65),(.25,.33),(.30,.08),(.02,.005)]], [tuple(range(10))], 'Mirror')
export('ExpressionistMirror')

# A lined tub with actual rim, inner walls and water surface.
rings = [rounded_loop(.99,.59,.10), rounded_loop(1.10,.65,.57), rounded_loop(1.03,.57,.57),
         rounded_loop(.88,.46,.17)]
verts = sum(rings, [])
for ring, color in [(0, 'PopTeal'), (1, 'Walnut'), (2, 'PopRed')]:
    mesh('Tub shell', verts, [tuple(j+48*ring for j in (i,(i+1)%48,(i+1)%48+48,i+48))
         for i in range(48)], color)
# The water is visual dressing. The room builder keeps this volume outside the walk route.
water = rounded_loop(.978,.54,.43)
mesh('Water', water, [tuple(range(len(water)))], 'Water')
for i in range(-7,8):
    x = i * .117
    span = .46 * (1-.19*(abs(x)/.9)**4)
    tube('Mosaic grout in water', [(x,-span,.432),(x,span,.432)], .003, 'PopRed')
for j in range(-4,5):
    y = j*.108
    tube('Mosaic grout in water', [(-.83,y,.432),(.83,y,.432)], .003, 'PopRed')
for i in range(8):
    box('Wooden bath tray slat', (-.47 + i*.045, 0, .60), (.033, 1.22, .025), 'Walnut', .006)
for j, (x, y) in enumerate([(-.70,.13),(-.10,-.27),(.15,.24),(.25,-.08),(.53,.15),(.65,-.23),(.73,.04)]):
    tube('Reflected highlight', [(x-.099,y-.02,.443),(x-.07,y+.012,.443),
         (x-.03,y-.011,.443),(x+.025,y+.012,.443)], .007 if j%2 else .011, 'Ivory')
export('PopMosaicBathtub')

box('Walnut vanity shelf', (0, 0, .35), (1.54, .53, .16), 'Walnut', .04)
box('Basin front', (0, -.27, .77), (1.56, .11, .23), 'Moss', .028)
box('Basin rear', (0, .27, .77), (1.56, .11, .23), 'Moss', .028)
for x in [-.72,.72]:
    box('Basin return', (x, 0, .77), (.14,.51,.23), 'Moss', .025)
box('Basin inside', (0, 0, .70), (1.35,.48,.095), 'Moss', .025)
tube('Brass tap', [(0,.22,.85),(0,.22,1.01),(0,.10,1.05),(0,-.01,.99)], .022, 'Gold')
for x in [-.20,.20]:
    cone('Tap knob', (x,.22,.91), .054,.04,.06,'Gold')
export('PopMosaicVanity')

shape=[(-.42,0,.03),(-.44,0,.87),(-.41,0,1.05),(.23,0,1.06),(.43,0,.88),(.44,0,.12),(.36,0,.01)]
tube('Red rounded mirror frame', shape, .052, 'PopRed', True)
mesh('Mirror glass', [(x,.011,z) for x,_,z in shape], [tuple(range(len(shape)))], 'Mirror')
export('PopMosaicMirror')

tube('Pendant cord', [(0,0,0),(0,0,-.63)], .01, 'Dark')
for i in range(12):
    a,b=2*pi*i/12,2*pi*(i+1)/12
    mesh('Glass segment', [(.09*cos(a),.09*sin(a),-.60),(.09*cos(b),.09*sin(b),-.60),
         (.25*cos(b),.25*sin(b),-.91),(.25*cos(a),.25*sin(a),-.91)], [(0,1,2,3)], 'Candle' if i%2 else 'PopRed')
    tube('Leading', [(r*cos(a),r*sin(a),z) for r,z in [(.09,-.60),(.25,-.91)]], .009, 'Gold')
bead('Warm light', (0,0,-.82), (.10,.10,.095), 'Candle')
export('PopMosaicPendant')

tube('Supply below rim', [(-.27,.04,0),(-.24,-.03,0),(.03,-.06,0),(.25,-.05,0),(.26,.04,0)], .027, 'Copper')
tube('Valve spindle', [(0,-.05,0),(0,-.16,0)], .025, 'Gold')
tube('Single brass handwheel', [(.073*cos(a),-.165,.073*sin(a)) for a in (2*pi*i/24 for i in range(24))], .012, 'Gold', True, False)
for i in range(3):
    a = 2*pi*i/3
    tube('Valve spoke', [(0,-.165,0),(.073*cos(a),-.165,.073*sin(a))], .009, 'Gold')
export('PopMosaicShutoff')

# Gallery room study: fixtures and small objects exported with individual origins.
for i, (x, y, angle) in enumerate([(-.53, .04, -.22), (0, -.06, .26), (.53, .04, -.22)]):
    for label, z, size, mat in [('Frame', .88, (.62, .065, 1.64), 'Gold'),
                                ('Fabric', .90, (.55, .078, 1.51), 'Ivory'),
                                ('Foot', .095, (.64, .25, .09), 'Walnut')]:
        box(label, (x, y, z), size, mat, .024).rotation_euler.z = angle
    for z in [.48, .90, 1.30]:
        for j in range(6):
            a = j * pi / 3
            bead('Embroidered petal', (x + .055*cos(a), y-.055, z + .071*sin(a)), (.027,.009,.042), 'Rose', 10)
        bead('Embroidered centre', (x, y-.06, z), (.022,.011,.025), 'Gold', 10)
    cone('Crown finial', (x, y, 1.75), .055, .011, .12, 'Gold')
export('RococoScreen')

cone('Medallion foot', (0, 0, .035), .13,.10,.07,'Gold')
for y in [-.02,.02]:
    tube('Cast frame', [(.105*cos(a),y,.22+.14*sin(a)) for a in (i*pi/12 for i in range(24))], .021,'Gold',True)
bead('Relief', (0,0,.22), (.090,.028,.123),'Walnut')
for i in range(7):
    a = i * 2*pi/7
    bead('Gilded leaf', (.047*cos(a),-.03,.22+.064*sin(a)), (.025,.015,.041),'Gold',10)
export('RococoOrnament')

cone('Lamp wall mount', (0,.015,.13), .065,.065,.025,'Gold').rotation_euler.x = pi/2
tube('Lamp curve', [(0,0,.12),(0,-.13,.08),(0,-.20,.17),(0,-.20,.25)], .019,'Gold')
cone('Fluted glass shade', (0,-.20,.34), .065,.100,.16,'Candle',12)
bead('Lit glass', (0,-.20,.33), (.067,.067,.072),'Candle')
export('RococoSconce')

oval=[(.40*cos(a),0,.59+.53*sin(a)) for a in (i*2*pi/48 for i in range(48))]
tube('Gilt oval frame', oval, .046,'Gold',True)
tube('Inset beaded edge', [(x*.94,-.017,.59+(z-.59)*.955) for x,_,z in oval], .016,'Ivory',True)
mesh('Mirror glass', [(x*.91,.002,.59+(z-.59)*.93) for x,_,z in oval], [tuple(range(48))], 'Mirror')
for s in [-1,1]:
    tube('Top cartouche scroll', [(s*.27,0,.99),(s*.20,0,1.12),(s*.10,-.02,1.17),(s*.055,-.02,1.24)], .026,'Gold')
bead('Crest', (0,-.016,1.20), (.065,.03,.09),'Rose')
export('RococoMirror')

for i in range(5):
    box('Folded linen', (0,i*.034,.012+i*.007), (.24-i*.011,.032,.030), 'Ivory', .011)
box('Red weave stripe', (.075,.065,.030), (.018,.142,.031),'Rose',.003)
export('FoldedLinen')

for x, z, mat in [(-.090,.10,'Ivory'), (.005,.11,'Moss'), (.09,.065,'Copper')]:
    cone('Stoppered bottle', (x,0,z*.55), .034,.030,z*1.10,mat)
    cone('Bottle top', (x,0,z*1.12), .018,.018,.027,'Dark')
export('Toiletries')

cone('Plant pot', (0,0,.09), .085,.12,.18,'Walnut')
cone('Soil', (0,0,.185), .105,.110,.016,'Dark')
for i in range(6):
    a=i*pi/3; r=.16 if i%2 else .21
    tube('Plant stem', [(0,0,.18),(.45*r*cos(a),.45*r*sin(a),.31),(r*cos(a),r*sin(a),.37)], .008,'Moss')
    leaf=bead('Plant leaf', (r*cos(a),r*sin(a),.37), (.083,.035,.016),'Leaf' if i%2 else 'PaleLeaf')
    leaf.rotation_euler.z=a
export('PottedPlant')

box('Dispenser housing', (0,0,.13), (.16,.11,.24),'Walnut',.02)
box('Level window', (0,-.058,.14), (.027,.008,.12),'Dark',.006)
box('Pump', (0,-.073,.026), (.074,.069,.029),'Gold',.01)
export('SoapDispenser')

for x in [-.17,.17]:
    tube('Rail return', [(x,.02,.17),(x,-.05,.17),(x,-.10,.17)], .015,'Copper')
tube('Rail', [(-.20,-.1,.17),(.20,-.1,.17)], .014,'Copper')
for i in range(5):
    box('Hanging folds', ((i-2)*.048,-.10+(i%2)*.011,-.015), (.049,.04,.34), 'Ivory', .014)
box('Linen hem', (0,-.126,-.13), (.25,.010,.030),'Rose',.004)
export('TowelRail')

def warped_ring(width, depth, y, z, phase=0):
    return [(width*cos(a)*(1+.12*sin(3*a+phase)), y+depth*sin(a), z+.035*sin(3*a+phase))
            for a in (i*2*pi/40 for i in range(40))]

def join_rings(name, rings, material):
    count=len(rings[0])
    faces=[(r*count+i, r*count+(i+1)%count, (r+1)*count+(i+1)%count, (r+1)*count+i)
           for r in range(len(rings)-1) for i in range(count)]
    return mesh(name, sum(rings, []), faces, material)

join_rings('Porcelain', [warped_ring(.16,.19,.11,.05),warped_ring(.12,.16,.1,.22),
    warped_ring(.23,.31,.13,.42),warped_ring(.19,.26,.13,.46),warped_ring(.14,.17,.13,.24)], 'Porcelain')
water = warped_ring(.155,.195,.13,.30)
mesh('Water Surface', water, [tuple(range(40))], 'Water')
join_rings('Tank', [warped_ring(.21,.11,-.23,.39,.45),warped_ring(.26,.12,-.25,.71,.55),
                    warped_ring(.28,.13,-.25,.76,.65),warped_ring(.025,.015,-.25,.77,.70)], 'Porcelain')
bead('Flush lever', (.21,-.33,.73), (.06,.026,.028), 'Gold')
export('ExpressionistToilet')

join_rings('Bent basin', [warped_ring(.26,.17,.05,.65),warped_ring(.44,.28,0,.83),
          warped_ring(.39,.23,0,.85),warped_ring(.09,.06,0,.70)], 'Porcelain')
tube('Bent faucet', [(.06,.20,.84),(.03,.21,1.02),(-.13,.12,1.09),(-.16,.03,1.00)], .024,'Gold')
tube('Sink trap', [(0,0,.73),(0,0,.45),(.1,.09,.43),(.1,.27,.47)], .026,'Copper')
export('ExpressionistSink')

join_rings('Warped bin', [warped_ring(.19,.14,0,.04), warped_ring(.13,.13,0,.24,1),
    warped_ring(.20,.16,0,.47,2),warped_ring(.16,.135,0,.46,2),warped_ring(.14,.11,0,.26,1)], 'Copper')
export('ExpressionistBin')

strip=[(0,.065),(.16,.45),(-.1,.86),(.08,1.22),(.24,1.60),(.13,1.92)]
verts=[(x+s*.15,.10*sin(z*3),z) for x,z in strip for s in (-1,1)]
panel=mesh('Bent privacy board', verts, [(i,i+1,i+3,i+2) for i in range(0,len(verts)-2,2)], 'Plum')
bpy.context.view_layer.objects.active=panel
bpy.ops.object.modifier_apply(modifier=panel.modifiers.new('Board thickness','SOLIDIFY').name)
for s in [-1,1]:
    tube('Bent edge', [(x+s*.15,.10*sin(z*3)-.013,z) for x,z in strip], .026, 'Vermilion')
cone('Bolted foot', (0,0,.031), .23,.20,.062,'Gold')
export('ExpressionistDivider')

for i in range(3):
    tube('Cuprous wall strap', [(.10*cos(a), .10*sin(a), .52+i*.58) for a in (j*pi/8 for j in range(16))], .016, 'Gold', True)
tube('Bent riser', [(0,0,0),(-.11,0,.44),(.12,0,.87),(-.09,0,1.30),(.06,0,1.97),(0,0,2.65)], .068,'Copper')
export('ExpressionistRiser')

def clean_oval(rx, ry, y, z):
    return [(x,q+y,h) for x,q,h in rounded_loop(rx,ry,z,40)]

join_rings('Porcelain', [clean_oval(.205,.32,.011,.02), clean_oval(.186,.31,.016,.10),
    clean_oval(.225,.373,.037,.37), clean_oval(.224,.396,.037,.44), clean_oval(.196,.331,.064,.45),
    clean_oval(.143,.192,.115,.25)], 'Porcelain')
water = clean_oval(.154,.201,.120,.30)
mesh('Water Surface', water, [tuple(range(40))], 'Water')
join_rings('Tank', [clean_oval(.217,.13,-.24,.39),clean_oval(.216,.133,-.26,.48),
                    clean_oval(.192,.107,-.27,.525),clean_oval(.012,.012,-.27,.541)], 'Porcelain')
bead('Flush button', (0,-.261,.538), (.044,.026,.009),'Gold')
export('PopMosaicToilet')

for x in [-.125,.125]:
    bead('Mustard sole', (x,0,.022), (.077,.14,.025), 'Gold')
    tube('Slipper strap', [(x-.065,.03,.027),(x-.04,.03,.072),(x+.040,.03,.072),(x+.065,.03,.027)], .021, 'Gold')
export('PopSlippers')

box('Botanical wood frame', (0,0,.25), (.38,.035,.50), 'Walnut', .013)
box('Botanical paper', (0,-.021,.25), (.326,.013,.44), 'Ivory', .006)
tube('Drawn stem', [(0,-.030,.09),(.011,-.03,.25),(-.02,-.030,.39)], .007,'Moss')
for y,x in [(.20,.055),(.26,-.054),(.32,.044),(.37,-.038)]:
    leaf=bead('Botanical leaf', (x,-.030,y), (.060,.006,.024),'Leaf',10)
    leaf.rotation_euler.y = -.54 if x>0 else .62
export('PopBotanicalFrame')

if EXPORT_ONLY - {name for name, _ in assets}:
    raise ValueError('Unknown Gallery model export: ' + ', '.join(sorted(EXPORT_ONLY - {name for name, _ in assets})))

for index, (name, objects) in enumerate(assets):
    collection = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(collection)
    for obj in objects:
        for old in list(obj.users_collection):
            old.objects.unlink(obj)
        collection.objects.link(obj)
        obj.location.x += (index % 4)*4
        obj.location.y += (index // 4)*4

bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
print(f'GALLERY_BLENDER_OK | {len(assets)} FBX | {SOURCE.name}')
