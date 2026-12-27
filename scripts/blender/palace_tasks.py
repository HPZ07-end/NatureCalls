"""Blender 4.5 -b --factory-startup -P scripts/blender/palace_tasks.py
Build the task-only mesh library. The scene provides extents, never write scene YAML.
"""
from pathlib import Path
import math as m
import re
import bpy
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
models = root / "Assets/Art/Palace/Models"
output = root / "Assets/Resources/PalaceTaskModels.fbx"
scene = (root / "Assets/Scenes/Palace.unity").read_text(encoding="utf8")
bpy.ops.wm.read_factory_settings(use_empty=True)
parts, finished, palette = [], [], {}
pi = m.pi


def material(name):
    if name not in palette:
        palette[name] = bpy.data.materials.new("Duty_" + name)
        palette[name].diffuse_color = (*colors.get(name, (.76, .64, .43)), 1)
    return palette[name]


colors = dict(Walnut=(.21,.083,.033), Gilt=(.84,.54,.17), Porcelain=(.9,.87,.74),
              Copper=(.58,.24,.08), Dark=(.08,.065,.06), Linen=(.88,.81,.64),
              Blue=(.08,.19,.27), Rose=(.59,.12,.17), Leaf=(.09,.32,.13),
              Ivory=(.93,.83,.63), Steel=(.43,.49,.51), Water=(.14,.42,.57))


def finish(mat, smooth=False):
    ob = bpy.context.object
    ob.data.materials.append(material(mat))
    for face in ob.data.polygons:
        face.use_smooth = smooth and len(face.vertices) == 4
    parts.append(ob)
    return ob


def box(pos, dims, mat, bevel=.025, angle=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=pos)
    ob = finish(mat)
    for v in ob.data.vertices:
        v.co = Vector([v.co[i]*dims[i] for i in range(3)])
    ob.rotation_euler.z = angle
    mod = ob.modifiers.new("Rounded edges", "BEVEL")
    mod.width, mod.segments = min(bevel, min(dims)*.32), 3
    bpy.ops.object.modifier_apply(modifier=mod.name)


def rod(a, b, r, mat, top=None):
    vec = Vector(b)-Vector(a)
    bpy.ops.mesh.primitive_cone_add(vertices=24, radius1=r, radius2=r if top is None else top,
        depth=vec.length, location=(Vector(a)+Vector(b))*.5)
    finish(mat, True).rotation_euler = vec.to_track_quat("Z","Y").to_euler()


def disc(z, r, h, mat, rt=None, x=0, y=0):
    rod((x,y,z-h/2), (x,y,z+h/2), r, mat, rt)


def ring(pos, r, tube, mat, upright=False):
    bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=tube, major_segments=32,
        minor_segments=8, location=pos, rotation=(pi/2 if upright else 0,0,0))
    finish(mat, True)


def ball(pos, dims, mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, location=pos)
    finish(mat, True).scale = dims


def original(name):
    bpy.ops.import_scene.fbx(filepath=str(models / (name+".fbx")), use_anim=False)
    for ob in bpy.context.selected_objects:
        if ob.type != 'MESH':
            continue
        for slot in ob.material_slots:
            slot.material = material(slot.material.name.split('.')[0] if slot.material else 'Ivory')
        parts.append(ob)


def assemble(name, low=-.5, high=.5):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = bpy.context.object
    ob.data.transform(ob.matrix_world)
    ob.parent = None
    ob.matrix_world.identity()
    ob.name = ob.data.name = name
    pts = [v.co.copy() for v in ob.data.vertices]
    for i in range(3):
        a, b = min(p[i] for p in pts), max(p[i] for p in pts)
        assert b-a > .000001, name
        for v in ob.data.vertices:
            u = (v.co[i]-a)/(b-a)
            v.co[i] = low + (high-low)*u if i==2 else u-.5
    ob.data.update()
    finished.append(ob)
    parts.clear()


def stem(z=1):
    disc(.05,.35,.1,'Walnut',.26)
    disc(z/2,.085,z,'Copper')
    for level in (.12,z-.08):
        disc(level,.13,.06,'Gilt')


def fixture(key):
    kind = key[5:]
    source = dict(toilet='Toilet', sink='Sink', tub='Bath', wardrobe='Wardrobe',
        bed='Bed', cabinet='Cabinet', table='DiningTable', fireplace='Fireplace',
        chair_a='Chair', chair_b='Chair', candle='Candelabrum', carpet='Rug',
        chandelier='Chandelier', window='Window', mirror='Mirror', painting='ClayCameo')
    if kind in source:
        original(source[kind])
        if kind == 'sink':
            # Bridge the two tap heads to the sloped basin of Palace/Sink.
            for x in (-.19, .19):
                rod((x,.13,.84),(x,.13,1.01),.022,'Gilt')
                disc(.965,.036,.026,'Gilt',x=x,y=.13)
    elif kind == 'valve':
        stem(3)
        rod((0,.16,3),(0,-.18,3),.095,'Copper')
        ring((0,-.2,3),.33,.046,'Gilt',True)
        for i in range(5):
            a=i*2*pi/5
            rod((0,-.2,3),(.33*m.cos(a),-.2,3+.33*m.sin(a)),.028,'Gilt')
        rod((0,-.2,3),(0,-.26,3),.076,'Rose')
    elif kind in ('tap','faucet'):
        stem()
        rod((0,0,1),(0,-.45,1),.064,'Gilt')
        rod((0,-.45,1),(0,-.45,.84),.07,'Gilt')
        rod((-.23,0,1.13),(.23,0,1.13),.04,'Porcelain')
        disc(1.06,.06,.16,'Gilt')
    elif kind in ('floor','drain'):
        disc(.02,.5,.04,'Stone' if kind=='floor' else 'Copper')
        ring((0,0,.04),.46,.017,'Gilt')
        if kind=='drain':
            for i in range(-3,4):
                box((i*.105,0,.045),(.052,.73-abs(i)*.075,.02),'Dark')
    elif kind in ('bin','bucket','disposal','waste'):
        disc(.5,.37,1,'Walnut' if kind!='bucket' else 'Copper',.48)
        disc(1.005,.44,.01,'Dark')
        for z in (.08,.85,1):
            ring((0,0,z),.37+z*.11,.024,'Gilt')
        for i in (-1,1):
            ring((i*.44,0,.8),.078,.02,'Gilt',True)
    elif kind in ('stove','cart','dishes','tea'):
        for x in (-.4,.4):
            for y in (-.31,.31):
                rod((x,y,.04),(x,y,.94),.035,'Walnut',.052)
                ball((x,y,.04),(.05,.05,.05),'Dark' if kind=='cart' else 'Gilt')
        for z in (.19,.88):
            box((0,0,z),(1,.8,.065),'Walnut')
            box((0,0,z+.035),(.96,.77,.018),'Gilt')
        if kind=='stove':
            box((0,0,1),(1,.8,.16),'Dark')
            for x in (-.23,.23):
                ring((x,0,1.1),.16,.028,'Copper')
                for i in range(4):
                    a=i*pi/2
                    box((x+.16*m.cos(a),.16*m.sin(a),1.13),(.12,.03,.035),'Dark',angle=a)
                rod((x,-.4,1),(x,-.46,1),.06,'Gilt')
        elif kind=='tea':
            ball((0,0,1.09),(.2,.2,.17),'Porcelain')
            disc(1.26,.14,.045,'Gilt')
            ring((.21,0,1.1),.1,.027,'Porcelain',True)
            rod((-.14,0,1.08),(-.38,0,1.23),.075,'Porcelain',.034)
            for x in (-.27,.27):
                disc(1,.084,.13,'Porcelain',.11,x,-.23)
        else:
            for i in range(5):
                disc(.95+i*.045,.26,.04,'Porcelain',.32)
                ring((0,0,.97+i*.045),.31,.009,'Gilt')
    elif kind=='curtain':
        rod((-.65,0,1),(.65,0,1),.04,'Gilt')
        for i in range(-5,6):
            rod((i*.085,0,0),(i*.098,0,.99),.07,'Rose' if i%2 else 'Garnet velvet')
        box((0,0,.46),(1,.2,.055),'Gilt')
    elif kind in ('vase','bottle','holder','switch'):
        z=0
        if key!='ha06_vase':
            stem()
            z=1
            disc(z,.46,.07,'Walnut')
        if kind=='vase':
            ball((0,0,z+.33),(.31,.31,.33),'Blue')
            disc(z+.63,.14,.3,'Porcelain',.19)
            for level,r in ((.065,.19),(.5,.27),(.78,.19)):
                ring((0,0,z+level),r,.024,'Gilt')
        if kind=='holder':
            for x in (-.35,.35):
                disc(1.16,.04,.32,'Gilt',x=x)
            rod((-.38,0,1.32),(.38,0,1.32),.05,'Gilt')
        if kind=='bottle':
            disc(1.24,.24,.48,'Porcelain',.21)
            disc(1.54,.06,.14,'Gilt')
            rod((0,0,1.61),(.22,0,1.61),.04,'Gilt')
        if kind=='switch':
            box((0,0,1.35),(.52,.16,.68),'Gilt')
            box((0,-.1,1.35),(.36,.11,.52),'Ivory')
            rod((0,-.14,1.35),(0,-.3,1.5),.05,'Dark')
    else:
        raise ValueError(key)

def tool(k):
    if k=='wrench':
        # Flat forged shank, open jaw and box end.
        box((0,0,0),(.145,.78,.075),'Steel')
        box((0,-.015,.038),(.08,.58,.008),'Dark')
        ring((0,-.43,0),.11,.04,'Steel')
        box((0,.37,0),(.31,.11,.095),'Steel')
        for s in (-1,1):
            box((s*.135,.47,0),(.082,.2,.095),'Steel',angle=-s*.16)
    elif k in ('mop','plunger','broom','toilet_brush','bathtub_brush','drain_auger'):
        disc(.59,.02,.82,'Walnut')
        for z in (.26,.94):
            disc(z,.033,.05,'Gilt')
        if k=='plunger':
            disc(.1,.18,.18,'Rose',.048)
            ring((0,0,.02),.165,.02,'Dark')
        elif k=='drain_auger':
            disc(-.016,.073,.028,'Dark')
            for i in range(9):
                ring((0,0,.026*i),.05,.012,'Steel')
            rod((0,0,1),(.13,0,1),.025,'Copper')
        elif 'brush' in k:
            for i in range(7):
                disc(.026+i*.034,.095+.024*m.sin(i*.5),.028,'Linen')
        else:
            for i in range(-5,6):
                rod((i*.032,0,0),(i*.009,0,.24),.019,'Linen' if k=='mop' else 'Ivory')
            disc(.22,.077,.05,'Copper')
    elif k in ('plate','dirty_plate','crockery','tableware_set','cup','glass'):
        if k=='cup':
            original('Teacup')
        elif k=='glass':
            disc(.02,.21,.04,'Gilt')
            disc(.29,.035,.55,'Glass')
            disc(.72,.08,.43,'Glass',.25)
            ring((0,0,.94),.245,.016,'Gilt')
        else:
            for i in range(3 if k in ('crockery','tableware_set') else 1):
                disc(i*.1,.31,.1,'Porcelain',.48)
                ring((0,0,.05+i*.1),.47,.016,'Gilt')
            if k=='dirty_plate':
                ball((.09,.1,.05),(.16,.09,.02),'Walnut')
    elif k in ('cutlery','dirty_cutlery','fire_tongs','drain_tool'):
        mat='Copper' if k in ('dirty_cutlery','fire_tongs') else 'Steel'
        for s in (-1,1):
            box((s*.09,0,0),(.07,.82,.04),mat,angle=s*.12 if k=='fire_tongs' else 0)
            if k=='fire_tongs':
                ring((s*.14,-.47,0),.065,.023,'Gilt')
            elif s==1:
                box((.09,.4,0),(.125,.26,.04),mat)
            else:
                for x in (-.05,0,.05):
                    box((-.09+x,.46,0),(.023,.21,.03),mat)
                box((-.09,.36,0),(.135,.09,.034),mat)
    elif k in ('cloth','napkin','new_tablecloth','folded_clothes','sponge','hanging_clothes'):
        if k=='hanging_clothes':
            ring((0,0,.98),.075,.018,'Gilt',True)
            for s in (-1,1):
                rod((0,0,.91),(s*.45,0,.66),.055,'Walnut')
                rod((s*.25,0,.75),(s*.42,0,.36),.1,'Blue')
        for i in range(3):
            box((.015*i,0,.13+i*.26),(.72,.53,.27),'Ivory' if k=='sponge' else 'Blue' if 'clothes' in k else 'Linen',.075)
        box((.21,0,.79),(.038,.5,.018),'Gilt')
    elif k in ('new_bag','paper_roll','seal_ring','tieback','drain_plug'):
        if k in ('new_bag','paper_roll'):
            disc(.5,.47,.99,'Dark' if k=='new_bag' else 'Linen')
            disc(1,.2,.012,'Walnut')
            ring((0,0,1),.2,.02,'Ivory')
        elif k=='drain_plug':
            disc(.18,.39,.3,'Dark',.47)
            ring((0,0,.46),.14,.04,'Gilt',True)
        else:
            ring((0,0,0),.4,.068,'Dark' if k=='seal_ring' else 'Gilt')
    elif k in ('water_can','kettle','pot'):
        mat='Copper' if k!='water_can' else 'Blue'
        disc(.31,.4,.61,mat,.44)
        ring((0,0,.62),.43,.025,'Gilt')
        disc(.63,.405,.04,'Dark' if k=='pot' else 'Copper')
        if k=='pot':
            rod((.36,0,.48),(.95,0,.48),.06,'Walnut')
        else:
            rod((-.32,0,.21),(-.77,0,.68),.14,mat,.055)
            ring((0,0,.65),.34,.042,'Walnut',True)
    elif k in ('new_bulb','bottle','spray_bottle','dish_soap','detergent','soap_refill'):
        if k=='new_bulb':
            ball((0,0,.65),(.35,.35,.36),'Ivory')
            for i in range(6):
                disc(i*.06,.17,.052,'Gilt')
        else:
            mat='Blue' if k in ('detergent','bottle') else 'Ivory'
            disc(.32,.27,.64,mat)
            disc(.7,.27,.12,mat,.108)
            disc(.88,.108,.25,mat)
            disc(1,.125,.072,'Gilt')
            disc(.36,.275,.22,'Linen' if mat=='Blue' else 'Blue')
            if k=='spray_bottle':
                box((.11,0,1.06),(.47,.14,.13),'Copper')
                rod((.16,0,1.05),(.25,0,.83),.035,'Dark')
    elif k=='fresh_bouquet':
        original('Flowers')
    elif k in ('ingredient_sugar','ingredient_flour','bag_full','tea_leaves'):
        mat={'ingredient_sugar':'Ivory','ingredient_flour':'Linen','tea_leaves':'Leaf','bag_full':'Dark'}[k]
        ball((0,0,.41),(.44,.38,.43),mat)
        disc(.85,.072,.22,mat,.23)
        ring((0,0,.79),.125,.028,'Gilt')
        if k!='bag_full':
            box((0,-.365,.43),(.39,.055,.24),'Walnut')
            disc(.55,.022,.26,'Gilt',y=-.405)
    else:
        raise ValueError(k)


def overlay(field):
    if field=='Flatness':
        original('Quilt')
    elif field=='NewFlowerInstalled':
        original('Flowers')
    elif field in ('LightsNormal','Flames','FireIntensity','HeaterOn'):
        for i in range(-2,3):
            ball((i*.16,0,0),(.096,.11,.22-.04*abs(i)),'Flame')
    elif field=='OldRemoved':
        disc(0,.45,.96,'Walnut')
        disc(.49,.29,.02,'Dark')
    elif field=='LeakRate':
        rod((0,0,-.48),(0,0,.5),.025,'Water')
        ball((0,0,-.48),(.05,.05,.055),'Water')
    elif field=='WindowOpen':
        for s in (-1,1):
            box((s*.37,0,0),(.38,.08,1),'Walnut',angle=s*.68)
    else:
        mat='Water' if field in ('LeakRate','PuddleCount','WaterLevel') else 'Walnut'
        for x,y,r in [(-.21,-.07,.24),(.28,.14,.15),(.08,-.12,.11)]:
            ball((x,y,0),(r,r*.76,.035),mat)


def vector(text, label):
    raw = re.search(label+r': \{x: ([^,]+), y: ([^,]+), z: ([^}]+)',text)
    return tuple(map(float,raw.groups()))


def build():
    # Keep original pickup envelopes including Unity cylinders (height two).
    components = {}
    for block in scene.split('--- !u!')[1:]:
        ref = re.search(r'm_GameObject: \{fileID: (\d+)\}',block)
        if ref:
            components.setdefault(ref[1],{})[block.split(' ',1)[0]] = block
    seen = set()
    for item in components.values():
        text = item.get('114','')
        if '  OwnerTaskIds:' not in text:
            continue
        key = re.search(r'^  (?:ToolId|ObjectId): ([a-z][a-z0-9_]+)$',text,re.M)[1]
        if key in seen:
            continue
        seen.add(key)
        cylinder = 'm_Mesh: {fileID: 10206,' in item['33']
        lo,hi = (-1,1) if cylinder else (-.5,.5)
        if '  ToolId:' in text:
            tool(key)
        else:
            fixture(key)
            if '  InteractionDistance:' in text and '  TargetPosition:' not in text:
                y = vector(item['4'],'m_LocalPosition')[1]
                height = vector(item['4'],'m_LocalScale')[1]
                if key.endswith(('_mirror','_painting','_switch','_window','_curtain','_chandelier')):
                    pass  # separate stand
                else:
                    lo = -y/height
        if key=='wrench':
            hi=-.12  # 27 mm forged steel, resting on the bottom face of the pickup volume
        assemble(key,lo,hi)
        for match in re.finditer(r'- Target: \{fileID: (\d+)\}\s+Field: (\w+)',text):
            overlay(match[2])
            visual = components[match[1]]
            h=1 if 'm_Mesh: {fileID: 10206,' in visual['33'] else .5
            assemble(key+'_state',-h,h)
            # The authored state objects are independent siblings. Seat the
            # overlay on the new surface without moving the trigger or its pivot.
            pivot = vector(item['4'], 'm_LocalPosition')
            size = vector(item['4'], 'm_LocalScale')
            origin = vector(visual['4'], 'm_LocalPosition')
            scale = vector(visual['4'], 'm_LocalScale')
            patch = finished[-1].data
            for v in patch.vertices:
                if key.endswith(('_mirror', '_painting', '_window')):
                    v.co.y = (origin[2]-pivot[2]+size[2]/2+.001)/scale[2] + v.co.y*.3
                    if not key.endswith('_window'):
                        v.co.x *= .65
                        v.co.z *= .5
                elif match[2] == 'LeakRate':
                    # Measured nozzle coordinates on the two fitted faucets.
                    top, depth, length = (.325,-.035,.113) if key=='ki04_sink' else (-.27,.42,.22)
                    v.co.x *= .28
                    v.co.y = v.co.y*.28 - size[2]*depth/scale[2]
                    v.co.z = (pivot[1]+size[1]*top-origin[1]+(v.co.z/h-1)*length*.5)/scale[1]
                elif key=='ha03_chandelier':
                    v.co.z -= .20/scale[1]
                elif key.endswith(('_table','_floor','_stove','_dishes')) and match[2]!='Flames':
                    v.co.z = (pivot[1]+size[1]/2-origin[1]+.001)/scale[1] + v.co.z*.16
                    v.co.x *= .78
                    v.co.y *= .78
            patch.update()
    stem()
    assemble('stand')
    bpy.ops.object.select_all(action='DESELECT')
    for ob in finished:
        ob.select_set(True)
    assert len(seen)==91, len(seen)
    bpy.ops.export_scene.fbx(filepath=str(output),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',
        apply_unit_scale=True,bake_anim=False,path_mode='STRIP',use_custom_props=False)
    print('PALACE_TASK_MESHES',len(finished),sum(len(o.data.vertices) for o in finished))


if __name__ == "__main__":
    build()
