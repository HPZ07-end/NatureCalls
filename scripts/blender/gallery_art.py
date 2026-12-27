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


def palace_rings(name, rings, material):
    obj = join_rings(name, rings, material)
    uv = obj.data.uv_layers.new()
    count = len(rings[0])
    for face in obj.data.polygons:
        column = face.index % count
        for loop in face.loop_indices:
            index = obj.data.loops[loop].vertex_index
            u = index % count
            if u == 0 and column == count - 1:
                u = count
            uv.data[loop].uv = (u / count, (index // count) / (len(rings) - 1))
    return obj


def faceted_ring(width, depth, z):
    return [(x*width, y*depth, z) for x, y in
            [(-.68,-1),(.68,-1),(1,-.65),(1,.65),(.68,1),(-.68,1),(-1,.65),(-1,-.65)]]


# The sink reference has an octagonal plinth, fluted green column, and a wide bevelled basin.
palace_rings('Jade pedestal', [faceted_ring(w, d, z) for w,d,z in [
    (.216,.17,.015),(.216,.17,.052),(.196,.158,.075),(.177,.147,.112),(.164,.127,.159),
    (.114,.104,.595),(.133,.122,.648),(.172,.143,.687),(.178,.149,.715)]], 'Sage')
for x in (-1, 1):
    tube('Glazed moulding',[(x*.104,-.158,.135),(x*.071,-.106,.59),(x*.084,-.13,.655)],.012,'Leaf')
palace_rings('Jade basin apron', [rounded_loop(w,d,z) for w,d,z in [
    (.29,.175,.657),(.40,.209,.683),(.507,.253,.749),(.554,.280,.825),(.558,.281,.854)]], 'Sage')
palace_rings('Jade basin lip', [rounded_loop(w,d,z) for w,d,z in [
    (.558,.281,.854),(.552,.278,.873),(.524,.259,.882),(.453,.205,.881),(.430,.186,.865)]], 'Leaf')
palace_rings('Jade basin bowl', [rounded_loop(w,d,z) for w,d,z in [
    (.430,.186,.865),(.403,.170,.824),(.354,.150,.770),(.275,.118,.722),
    (.168,.084,.697),(.040,.036,.687),(.023,.021,.684)]], 'Moss')
cone('Brass drain flange', (0,0,.687), .034,.034,.009,'Gold')
cone('Recessed waste aperture', (0,0,.694), .016,.016,.004,'Dark')
for i in range(6):
    a=i*pi/3
    cone('Drain perforation', (.023*cos(a), .023*sin(a), .693), .003,.003,.003,'Dark',8)
for x in (-.302,.302):
    cone('Brass escutcheon',(x,-.213,.882),.051,.039,.024,'Gold')
    cone('Tap stem',(x,-.213,.924),.028,.018,.067,'Gold')
    tube('Cross handle',[(x-.043,-.213,.961),(x+.043,-.213,.961)],.012,'Gold')
    tube('Cross handle',[(x,-.177,.961),(x,-.249,.961)],.012,'Gold')
tube('Arched brass spout',[(0,-.217,.884),(0,-.218,.975),(0,-.148,1.020),(0,-.052,.989),(0,-.029,.935)],.021,'Gold')
export('RococoPedestalSink')


for name, tint, width, depth, height in [
    ('RococoAmberPerfume','Copper',.055,.036,.129),
    ('RococoRosePerfume','Rose',.043,.032,.173),
    ('RococoJadeJar','Sage',.057,.049,.064),
    ('RococoIvoryCream','Ivory',.047,.042,.089),
    ('RococoVioletSerum','Lilac',.026,.025,.114)]:
    is_jar = name.endswith(('Jar','Cream'))
    if is_jar:
        cone('Glazed jar',(0,0,height*.39),width,width*.97,height*.77,tint,24)
        cone('Gold lid',(0,0,height*.90),width*1.04,width*.91,height*.23,'Gold',24)
    else:
        box('Rounded bottle',(0,0,height*.41),(2*width,2*depth,height*.82),tint,.011)
        cone('Collar',(0,0,height*.85),width*.38,width*.36,height*.13,'Gold',16)
        bead('Bottle stopper',(0,0,height*.96),(width*.45,depth*.64,height*.124),'Crystal',12)
    box('Unlettered label',(0,-depth-.001,height*.48),(width*.92,.004,height*.29),'Ivory',.002)
    export(name)

palace_rings('Bath porcelain', [rounded_loop(w,d,z) for w,d,z in [
    (1.23,.58,.15),(1.31,.63,.28),(1.37,.70,.48),(1.41,.723,.64),(1.39,.721,.702),
    (1.30,.63,.700),(1.24,.568,.57),(1.15,.51,.31),(.05,.03,.25)]], 'Porcelain')
tube('Gilt rolled rim',rounded_loop(1.39,.721,.692),.017,'Gold',True)
for x in (-1.05,1.05):
    for y in (-.46,.46):
        bead('Cast claw foot',(x,y,.09),(.115,.108,.097),'Gold',16)
tube('Swan neck mixer',[(-.50,.648,.70),(-.50,.647,.915),(-.50,.55,.955),(-.50,.456,.871)],.024,'Gold')
for x in (-.68,-.32):
    cone('Bath tap',(x,.642,.742),.048,.036,.075,'Gold')
    tube('Tap handle',[(x-.04,.642,.791),(x+.04,.642,.791)],.011,'Gold')
for x in (-.91,0,.91):
    for side in (-1,1):
        tube('Scrolled bath garnish',[(x+side*u,-.625- .065*sin((z-.21)*4.2),z)
             for u,z in [(0,.245),(.095,.269),(.148,.358),(.093,.413),(.047,.377)]],.012,'Gold')
export('RococoBathtub')

for name, color in [('RococoBathStool','Rose'),('RococoDressingStool','Walnut')]:
    box('Upholstered seat',(0,0,.386),(.52,.40,.109),color,.068)
    for sx in (-1,1):
        for sy in (-1,1):
            tube('Carved cabriole leg',[(sx*.21,sy*.153,.025),(sx*.166,sy*.120,.138),
                 (sx*.223,sy*.175,.256),(sx*.204,sy*.15,.347)],.033,'Walnut')
            bead('Foot gilding',(sx*.212,sy*.155,.038),(.045,.041,.033),'Gold',12)
    tube('Gilt seat welt',rounded_loop(.244,.186,.357),.013,'Gold',True)
    export(name)

for y in (-.083,.083):
    box('Screen gilded border',(.355,y*.16,.99),(.689,.048,1.84),'Gold',.016)
    box('Painted screen silk',(.355,y*.26,1.00),(.626,.048,1.74),'Ivory',.016)
    for height in (.48,1.01,1.50):
        tube('Embroidered stem',[(.35,y*.59,height-.15),(.33,y*.59,height),(.37,y*.59,height+.15)],.008,'Gold')
        for side in (-1,1):
            bead('Silk leaf',(.355+side*.062,y*.61,height-.035*side),(.056,.007,.024),'Sage',12)
    box('Lower crimson panel',(.355,y*.43,.25),(.574,.015,.25),'Rose',.011)
for x in (.036,.67):
    cone('Screen finial',(x,0,1.96),.037,.013,.12,'Gold')
export('RococoBathScreenLeaf')

for x in (-.55,.55):
    tube('Clothes rail footing',[(x,-.23,.047),(x,0,.049),(x,.23,.047)],.030,'Walnut')
    tube('Clothes rail post',[(x,0,.055),(x,0,1.74)],.029,'Walnut')
    bead('Rail finial',(x,0,1.76),(.056,.056,.069),'Gold',12)
tube('Clothes rail',[( -.55,0,1.71),(.55,0,1.71)],.021,'Gold')
for x in (-.31,.01,.32):
    tube('Clothes hanger hook',[(x+.024,0,1.68),(x-.013,0,1.747),(x-.048,0,1.695),(x,0,1.625)],.006,'Copper')
    tube('Walnut clothes hanger',[(x,0,1.625),(x-.154,0,1.527),(x+.154,0,1.527),(x,0,1.625)],.011,'Walnut')
export('RococoClothesRail')

# Raised gold leafwork for the mirror crest and the boiserie.
for side in (-1,1):
    for seed, z, length in [(0,.02,.83),(1,.13,.61),(2,.25,.38)]:
        stroke = [(side*(.035+length*u), -.031-.035*sin(pi*u),
                   z + .24*sin(u*pi) - .12*u) for u in [i/12 for i in range(13)]]
        tube('Acanthus scroll rib',stroke,.020,'Gold')
        for i in range(2,11,2):
            x,y,h = stroke[i]
            leaf = bead('Carved gilt acanthus leaf',(x,y-.008,h+.063),(.091,.021,.043),'Gold',12)
            leaf.rotation_euler.y = side*(.51-i*.086)
        x,y,h = stroke[-1]
        curl = [(x+side*(.096-a*.009)*cos(a),y-.011,h+( .096-a*.009)*sin(a))
                for a in [i*pi/14 for i in range(28)]]
        tube('Rocaille curled end',curl,.013,'Gold')
for i in range(9):
    a = .29*pi + i*.055*pi
    x,z = .236*cos(a), .08+.31*sin(a)
    tube('Fan shell ridge',[(0,-.086,.002),(x*.46,-.14,z*.53),(x,-.092,z)],.015,'Gold')
    bead('Pearled shell edge',(x,-.094,z),(.024,.013,.019),'Ivory',10)
bead('Shell base', (0,-.105,.056),(.080,.033,.046),'Copper',14)
export('RococoRocaille')

box('Painted door slab', (0,0,1.048), (1.015,.087,2.04), 'Ivory',.020)
for side in (-1,1):
    for x in (-.484,.484):
        box('Fluted vertical stile', (x,side*.062,1.051), (.046,.033,2.03),'Walnut',.009)
        tube('Gilt stile bead', [(x,side*.083,.055),(x,side*.083,2.052)],.008,'Gold')
    for z in (.052,1.047,2.055):
        box('Gilt cross rail',(0,side*.061,z),(1.00,.027,.048),'Gold',.008)
    for z in (.37,1.40):
        xy = rounded_loop(.389,.317,z)
        outline = [(x,side*.077,z+y) for x,y,_ in xy]
        tube('Swept panel gold moulding',outline,.015,'Gold',True)
        tube('Ivory inner moulding',[(x*.914,side*.075,z+(h-z)*.89) for x,_,h in outline],.011,'Ivory',True)
export('RococoWcDoor')

box('Scalloped lock backplate',(0,0,0),(.109,.028,.219),'Gold',.021)
for z in (-.08,.08):
    bead('Ornamental lock stud',(0,-.018,z),(.016,.009,.016),'Copper',12)
tube('Gilt curved pull',[(-.050,-.024,.06),(-.067,-.087,.039),(0,-.103,.013),
     (.071,-.086,.035),(.085,-.027,.068)],.016,'Gold')
bead('Lock keyhole',(0,-.017,-.041),(.012,.007,.022),'Dark',12)
export('RococoWcPull')

box('Ivory paper rest',(0,-.087,.017),(.26,.235,.036),'Ivory',.016)
box('Gilt half gallery',(0,-.196,.039),(.27,.022,.024),'Gold',.006)
for x in (-.094,.094):
    tube('Carved paper rest bracket',[(x,.01,-.101),(x,-.048,-.088),(x,-.115,-.042),(x,-.147,-.017)],.017,'Gold')
export('RococoPaperRest')

bead('Supply wall escutcheon',(0,-.040,.28),(.068,.032,.074),'Gold',16)
tube('Cistern supply pipe',[(0,-.04,.28),(0,.035,.28),(0,.068,.36),(0,.068,.60),
     (.090,.097,.68),(.24,.19,.68)],.018,'Copper')
tube('Cistern connector nut',[(.208,.168,.68),(.245,.192,.68)],.028,'Gold')
tube('Stop valve cross',[(-.049,.100,.48),(.049,.100,.48)],.012,'Gold')
bead('Stop valve nut',(0,.081,.471),(.034,.023,.036),'Gold',12)
export('RococoWcSupply')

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
