"""Generate the Palace modular source and one Unity-ready FBX per module.

blender -b --python scripts/blender/palace_art.py -- <project-root>
"""
from math import cos, sin, pi
from pathlib import Path
import sys
import os

import bpy

root = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
out = root / "Assets/Art/Palace/Models"
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = "METRIC"
bpy.context.preferences.filepaths.save_version = 0
colors = {
    "Ivory": (.83,.73,.57), "Gilt": (.63,.37,.105), "Walnut": (.22,.095,.048),
    "Rose": (.45,.13,.19), "Linen": (.83,.67,.49), "Blue": (.16,.30,.35),
    "Sage": (.35,.49,.31), "Dark": (.039,.031,.035), "Copper": (.54,.23,.10),
    "Glass": (.29,.54,.65), "Flame": (1,.63,.20), "Leaf": (.21,.36,.16),
    "Stone": (.65,.57,.46), "Porcelain": (.61,.72,.54), "Water": (.16,.34,.31),
    "Panel": (.72,.57,.47), "Cloth": (.54,.29,.23)
}
mats = {}
for name, color in colors.items():
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mats[name] = mat
parts = []
assets = []


def finish(obj, name, material, smooth=False):
    obj.name = name
    obj.data.materials.append(mats[material])
    if smooth:
        for face in obj.data.polygons:
            face.use_smooth = True
    parts.append(obj)
    return obj


def box(name, x, y, z, w, d, h, material, bevel=.018):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x,y,z))
    obj = finish(bpy.context.object,name,material)
    obj.dimensions = (w,d,h)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = obj.modifiers.new("Rounded edges", "BEVEL")
        mod.width = bevel
        mod.segments = 3
        bpy.ops.object.modifier_apply(modifier=mod.name)
        mod = obj.modifiers.new("Face normals", "WEIGHTED_NORMAL")
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def sphere(name, x, y, z, w, d, h, material):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, location=(x,y,z))
    obj = finish(bpy.context.object,name,material,True)
    obj.scale = (w,d,h)
    return obj


def cone(name, x, y, z, lo, hi, height, material):
    bpy.ops.mesh.primitive_cone_add(vertices=24, radius1=lo, radius2=hi, depth=height, location=(x,y,z))
    return finish(bpy.context.object,name,material)


def line(name, points, radius, material, loop=False, smooth=True):
    curve = bpy.data.curves.new(name,"CURVE")
    curve.dimensions = "3D"
    curve.resolution_u = 8
    curve.bevel_depth = radius
    curve.bevel_resolution = 2
    kind = "BEZIER" if smooth else "POLY"
    spline = curve.splines.new(kind)
    control = spline.bezier_points if smooth else spline.points
    control.add(len(points)-1)
    for p, point in zip(control, points):
        if smooth:
            p.co = point
            p.handle_left_type = p.handle_right_type = "AUTO"
        else:
            p.co = (*point,1)
    spline.use_cyclic_u = loop
    obj = bpy.data.objects.new(name,curve)
    bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target="MESH")
    return finish(bpy.context.object,name,material,True)


def ring(name, x, y, z, rx, ry, radius, material, vertical=False):
    points = []
    for i in range(40):
        a = i*pi/20
        points.append((x+rx*cos(a), y if vertical else y+ry*sin(a), z+ry*sin(a) if vertical else z))
    line(name, points, radius, material, True, False)


def scroll(x,y,z,scale,sign=1,mat="Gilt"):
    points = []
    for i in range(29):
        a = i*.19
        r = (1-i/34)*scale
        points.append((x+sign*r*cos(a),y,z+r*sin(a)))
    line("Carved scroll",points,.027*scale+.005,mat,False,False)


def shell(x,y,z,size):
    sphere("Shell boss",x,y,z,size*.55,.026,size*.38,"Gilt")
    for i in range(-3,4):
        a=i*.28
        line("Shell flute",[(x,y-.024,z-size*.19),(x+sin(a)*size*.33,y-.041,z+size*.22),
                           (x+sin(a)*size*.58,y-.022,z+cos(a)*size*.50)],.009,"Gilt")


def frame(x,y,z,w,h,material="Gilt"):
    line("Raised frame",[(x-w/2,y,z-h/2),(x+w/2,y,z-h/2),(x+w/2,y,z+h/2),(x-w/2,y,z+h/2)],.018,material,True,False)


def slab(name, material, face):
    obj = box(name,0,0,0,1,1,1,material,0)
    layer = obj.data.uv_layers.active
    for poly in obj.data.polygons:
        # Both broad sides share the same full texture region.
        for index in poly.loop_indices:
            v = obj.data.vertices[obj.data.loops[index].vertex_index].co
            layer.data[index].uv = (v.x+.5,(v.y if face=="floor" else v.z)+.5)


def export(name):
    # Combine by surface for a small renderer count while retaining editable asset collections.
    collection = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(collection)
    for obj in parts:
        for old in list(obj.users_collection):
            old.objects.unlink(obj)
        collection.objects.link(obj)
    meshes = []
    groups = {}
    for obj in parts:
        groups.setdefault(obj.data.materials[0].name, []).append(obj)
    for material, group in groups.items():
        bpy.ops.object.select_all(action="DESELECT")
        for obj in group:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = group[0]
        if len(group)>1:
            bpy.ops.object.join()
        obj = bpy.context.object
        obj.name = material
        meshes.append(obj)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    # Keep the whole editable collection, but avoid touching unrelated FBXs during a single-module pass.
    if not wing or not os.environ.get("PALACE_MODULE") or name == os.environ["PALACE_MODULE"]:
        bpy.ops.export_scene.fbx(filepath=str(out / (name+".fbx")),use_selection=True,
                                 object_types={"MESH"}, axis_forward="-Z",axis_up="Y",
                                 apply_unit_scale=True,bake_anim=False,path_mode="STRIP")
    parts.clear()
    assets.append(collection)


wing = "--wing" in sys.argv
if wing:
    sys.path.insert(0, str(Path(__file__).parent))
    import palace_wing
    import palace_detail
    import palace_vault
    palace_vault.build(finish, box, sphere, cone, line, ring, shell, export)
    palace_wing.build(box, sphere, cone, line, ring, scroll, shell, export)
    palace_detail.build(box, sphere, cone, line, ring, scroll, shell, export)
else:
    slab("Wall section","Panel","wall")
    export("Wall")
    slab("Floor slab","Stone","floor")
    export("Floor")
    slab("Rug backing","Cloth","floor")
    export("Rug")

    # Architectural modules face -Y in Blender, with floor-height origins.
    panel = box("Panel field",0,0,1.46,1.50,.040,2.82,"Panel",0)
    for loop in panel.data.loops:
        v = panel.data.vertices[loop.vertex_index].co
        panel.data.uv_layers.active.data[loop.index].uv = (v.x/1.50+.5,v.z/2.82+.5)
    for z,w,h in ((.47,1.24,.54),(1.73,1.24,1.77)):
        frame(0,-.036,z,w,h)
        frame(0,-.029,z,w+.088,h+.092,"Ivory")
    for z in (.10,.81,2.81):
        box("Moulding",0,-.025,z,1.52,.082,.062,"Ivory")
        box("Fillet",0,-.061,z+.030,1.52,.028,.016,"Gilt",.005)
    for side in (-1,1):
        scroll(side*.29,-.052,2.50,.17,side)
    shell(0,-.054,2.61,.20)
    export("Boiserie")

    for x in (-.49,.49):
        box("Jamb",x,0,.50,.105,.15,1,"Ivory")
        box("Gold bead",x,-.086,.50,.028,.028,1,"Gilt",.006)
        box("Capital",x,-.005,.98,.15,.18,.045,"Gilt")
    box("Lintel",0,0,1,1.08,.20,.078,"Ivory")
    box("Gold fascia",0,-.103,1.008,1.04,.029,.022,"Gilt",.005)
    shell(0,-.129,1.045,.10)
    export("DoorFrame")

    box("Door leaf",0,0,1.23,.93,.085,2.46,"Walnut")
    for direction in (-1,1):
        for z,h in ((.52,.62),(1.67,1.11)):
            box("Raised panel",0,direction*.049,z,.69,.034,h,"Blue")
            frame(0,direction*.076,z,.72,h+.03)
        sphere("Brass handle",.32,direction*.104,1.02,.043,.044,.045,"Gilt")
        shell(0,direction*.079,2.10,.14)
    export("Door")

    box("Glazing",0,0,1.54,1.43,.026,2.61,"Glass")
    for x in (-.73,-.245,.245,.73):
        box("Mullion",x,-.035,1.54,.048,.073,2.68,"Ivory")
    for z in (.20,.85,1.52,2.18,2.88):
        box("Transom",0,-.038,z,1.53,.075,.050,"Ivory")
    frame(0,-.092,1.54,1.57,2.75)
    box("Sill",0,-.075,.19,1.80,.22,.084,"Ivory")
    for side in (-1,1):
        for i in range(7):
            x=side*(.63+i*.034)
            line("Silk fold",[(x,-.15,2.89),(x-side*.11,-.23,2.40),(x+side*.05,-.18,1.48),
                              (x-side*.10,-.18,.15)],.037,"Blue")
        line("Curtain tie",[(side*.60,-.27,1.48),(side*.77,-.29,1.44),(side*.91,-.25,1.50)],.021,"Gilt")
        scroll(side*.34,-.17,2.94,.18,side)
    shell(0,-.18,3.0,.27)
    export("Window")

    for z,w,h in ((.09,.45,.18),(.24,.36,.13),(2.86,.39,.20),(3.02,.47,.13)):
        box("Pilaster capital",0,0,z,w,.23,h,"Ivory")
        box("Gilt cap",0,-.128,z+h*.3,w,.034,.025,"Gilt")
    for i in range(7):
        box("Flute",(i-3)*.037,-.088,1.55,.035,.09,2.47,"Ivory",.012)
    shell(0,-.16,2.82,.20)
    export("Pilaster")


    def legs(w,d,height,material="Walnut"):
        for sx in (-1,1):
            for sy in (-1,1):
                x,y=sx*w,sy*d
                line("Cabriole leg",[(x+sx*.06,y+sy*.04,.06),(x-sx*.025,y,.16),(x,y,height*.75),
                                   (x+sx*.035,y,height)],.041,material)
                sphere("Gilt foot",x+sx*.057,y+sy*.037,.058,.052,.043,.038,"Gilt")


    def upholstered(width, depth):
        legs(width*.41,depth*.35,.38,"Gilt")
        box("Carved seat frame",0,0,.39,width,depth,.18,"Walnut",.07)
        box("Fabric seat",0,-.032,.52,width*.90,depth*.78,.18,"Rose",.075)
        box("Upholstered back",0,depth*.37,.85,width*.93,.17,.68,"Rose",.082)
        for side in (-1,1):
            x=side*width*.46
            line("Rolled arm",[(x,-depth*.38,.71),(x,-depth*.24,.77),(x,depth*.30,.77),
                              (x,depth*.39,1.02)],.055,"Gilt")
            scroll(x,-depth*.39,.67,.108,side)
        line("Crest", [(-width*.48,depth*.29,.86),(-width*.43,depth*.29,1.12),
                       (-width*.20,depth*.28,1.20),(0,depth*.27,1.26),(width*.20,depth*.28,1.20),
                       (width*.43,depth*.29,1.12),(width*.48,depth*.29,.86)],.026,"Gilt")
        shell(0,depth*.25,1.23,.12)
        for i in range(max(1,int(width/.30))):
            x=(i-(max(1,int(width/.30))-1)/2)*.28
            for z in (.78,.96):
                sphere("Tuft",x,.31*depth,z,.016,.021,.015,"Gilt")


    upholstered(2.58,.95)
    for x in (-.78,.78):
        box("Loose pillow",x,.22,.70,.37,.19,.38,"Linen",.085)
    export("Sofa")
    upholstered(.83,.79)
    export("Armchair")
    legs(.24,.25,.40,"Gilt")
    box("Dining seat",0,0,.46,.60,.64,.15,"Rose",.065)
    sphere("Medallion back",0,.25,.87,.29,.094,.41,"Rose")
    ring("Gilt chair frame",0,.18,.87,.29,.39,.028,"Gilt",True)
    line("Back supports",[(-.23,.25,.49),(-.29,.27,.83),(-.22,.27,1.12),(0,.27,1.24),
                          (.22,.27,1.12),(.29,.27,.83),(.23,.25,.49)],.036,"Walnut")
    shell(0,.16,1.22,.12)
    export("Chair")
    legs(.69,.23,.39,"Gilt")
    box("Bench upholstery",0,0,.47,1.65,.60,.21,"Rose",.085)
    export("Bench")

    for name,w,d,h in (("CoffeeTable",1.68,.85,.53),("DiningTable",1.48,3.45,.84),("Desk",1.66,.71,.83),("Worktable",1.71,.86,.92)):
        legs(w*.40,d*.39,h-.13,"Walnut")
        box("Apron",0,0,h-.105,w*.93,d*.91,.19,"Walnut")
        box("Tabletop",0,0,h,w,d,.075,"Stone" if name=="CoffeeTable" else "Walnut")
        if name!="Worktable":
            box("Gilt border",0,0,h-.045,w*.99,d*.99,.027,"Gilt")
            for x in (-w*.27,0,w*.27):
                scroll(x,-d*.47,h-.13,.09)
        if name=="DiningTable":
            box("Linen tablecloth",0,0,h+.04,w+.05,d+.10,.018,"Linen")
            for side in (-1,1):
                for i in range(22):
                    box("Linen fold",side*w*.502,(i-10.5)*.160,h-.10,.041,.164,.30,"Linen")
            box("Runner",0,0,h+.054,.39,d+.04,.013,"Rose")
        if name=="Desk":
            for x in (-.52,.52):
                box("Drawer",x,-d/2-.025,.64,.44,.078,.19,"Walnut")
                frame(x,-d/2-.07,.64,.37,.13)
                sphere("Pull",x,-d/2-.10,.64,.045,.026,.027,"Gilt")
        export(name)

    legs(.94,1.24,.32,"Gilt")
    box("Bed frame",0,0,.34,2.14,2.73,.43,"Walnut",.07)
    box("Mattress",0,0,.61,2.06,2.59,.29,"Linen",.08)
    box("Coverlet",0,-.19,.77,2.14,2.22,.09,"Rose",.06)
    for x in (-.50,.50):
        box("Pillow",x,.91,.84,.79,.57,.20,"Ivory",.085)
    box("Carved headboard",0,1.32,1.21,2.17,.19,1.36,"Rose",.085)
    frame(0,1.21,1.22,1.93,1.18)
    for x in (-1.03,1.03):
        cone("Canopy post",x,1.29,1.52,.053,.033,2.91,"Walnut")
        sphere("Finial",x,1.29,2.98,.075,.075,.10,"Gilt")
        for i in range(6):
            dx=(i-2.5)*.045
            line("Canopy silk",[(x+dx,1.22,2.94),(x+dx*.7,.99,2.49),
                                (x+dx,1.22,1.64),(x+dx*1.6,1.29,.57)],.041,"Linen")
    box("Canopy crest",0,1.22,2.94,2.22,.36,.16,"Gilt")
    shell(0,.998,3.08,.29)
    export("Bed")

    for name,w,d,h,material in (("Cabinet",1.43,.58,1.12,"Ivory"),("Wardrobe",1.89,.63,2.46,"Sage"),
                                ("Bookcase",1.82,.47,2.62,"Walnut"),("StorageRack",1.68,.50,2.08,"Walnut")):
        for x in (-w*.46,w*.46):
            box("Upright",x,0,(h+.08)/2,.10,d,h-.08,material)
        box("Back",0,d*.41,h/2,w,.075,h,material)
        for z in (.12,h-.06):
            box("Moulded shelf",0,0,z,w+.11,d+.10,.12,material)
            box("Edge trim",0,-d/2-.055,z,w+.10,.026,.040,"Gilt" if name!="StorageRack" else "Copper")
        if name in ("Cabinet","Wardrobe"):
            for x in (-w*.24,w*.24):
                box("Door panel",x,-d*.41,h*.48,w*.44,.09,h*.71,material)
                frame(x,-d*.41-.065,h*.48,w*.37,h*.62)
                shell(x,-d*.41-.09,h*.64,.15)
                sphere("Handle",x*.35,-d*.51,h*.47,.029,.027,.041,"Gilt")
        else:
            for row in range(3):
                z=.32+row*(h-.43)/3
                box("Shelf",0,0,z,w-.10,d,.065,material)
                for i in range(10 if name=="Bookcase" else 5):
                    count=10 if name=="Bookcase" else 5
                    x=-w*.41+(i+.5)*w*.82/count
                    c=("Rose","Sage","Gilt","Blue","Cloth")[i%5]
                    if name=="Bookcase":
                        hh=.22+.047*((i+2*row)%5)
                        box("Leather spine",x,-.04,z+.034+hh/2,.084,.24,hh,c,.006)
                        box("Spine foil",x,-.165,z+.09,.080,.012,.019,"Gilt",.002)
                    else:
                        cone("Preserve jar",x,-.03,z+.117,.085,.07,.17,c)
                        sphere("Pottery lid",x,-.03,z+.20,.076,.076,.032,"Ivory")
        if name!="StorageRack":
            for side in (-1,1):
                scroll(side*w*.24,-d*.49,h-.11,.12,side)
            shell(0,-d*.51,h+.02,.18)
        export(name)


    def vessel(name, x, y, z, profile, material, stretch=1):
        vertices = [(x+r*cos(i*pi/24),y+r*stretch*sin(i*pi/24),z+h)
                    for r,h in profile for i in range(48)]
        faces = [(48*j+i,48*j+(i+1)%48,48*(j+1)+(i+1)%48,48*(j+1)+i)
                 for j in range(len(profile)-1) for i in range(48)]
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(vertices,[],faces)
        mesh.update()
        obj=bpy.data.objects.new(name,mesh)
        bpy.context.collection.objects.link(obj)
        finish(obj,name,material,True)


    vessel("Pedestal",0,0,0,[(.20,0),(.21,.05),(.13,.16),(.13,.40),(.24,.51)],"Porcelain",1.20)
    vessel("Toilet bowl",0,-.08,0,[(.18,.39),(.28,.47),(.30,.60),(.28,.64),(.245,.64),(.22,.56),
                                 (.13,.49),(.008,.48)],"Porcelain",1.25)
    ring("Porcelain rim",0,-.08,.625,.286,.357,.018,"Ivory")
    sphere("Water surface",0,-.08,.497,.135,.17,.008,"Water")
    export("Toilet")

    box("Cistern",0,0,1.26,.59,.26,.45,"Porcelain",.067)
    box("Lid",0,0,1.48,.62,.29,.071,"Ivory")
    frame(0,-.148,1.26,.43,.29)
    shell(0,-.157,1.25,.12)
    line("Brass supply",[(0,.025,.41),(0,.025,1.06)],.030,"Copper",False,False)
    line("Pull chain",[(.26,-.14,1.41),(.31,-.16,.90)],.008,"Gilt",False,False)
    sphere("Pull end",.31,-.16,.88,.023,.022,.040,"Ivory")
    export("Cistern")

    vessel("Pedestal",0,0,0,[(.23,0),(.24,.06),(.14,.18),(.12,.48),(.19,.76),(.27,.82)],"Porcelain",.80)
    vessel("Basin",0,-.05,0,[(.24,.73),(.38,.82),(.44,.94),(.43,.99),(.39,.99),(.33,.89),
                             (.17,.83),(.01,.82)],"Porcelain",.73)
    ring("Basin lip",0,-.05,.98,.429,.311,.020,"Ivory")
    line("Swan tap",[(0,.17,.96),(0,.17,1.19),(0,.05,1.20),(0,-.03,1.12)],.025,"Gilt")
    for x in (-.19,.19):
        sphere("Tap head",x,.13,1.01,.056,.028,.038,"Gilt")
    export("Sink")

    vessel("Bathtub",0,0,0,[(.38,.15),(.48,.26),(.53,.63),(.55,.72),(.50,.74),(.46,.62),(.39,.28),(.01,.23)],"Blue",1.81)
    ring("Enamel lip",0,0,.72,.53,.96,.034,"Ivory")
    for x in (-.33,.33):
        for y in (-.56,.56):
            sphere("Claw foot",x,y,.10,.12,.13,.12,"Gilt")
    line("Tub tap",[(0,.82,.65),(0,.82,1.05),(0,.65,1.09),(0,.58,.96)],.035,"Gilt")
    export("Bath")

    box("Mirror back",0,0,.72,.71,.064,1.39,"Ivory",.045)
    box("Silver glass",0,-.045,.72,.62,.035,1.23,"Glass",.037)
    frame(0,-.075,.72,.68,1.32)
    shell(0,-.09,1.43,.22)
    for side in (-1,1):
        scroll(side*.21,-.092,1.36,.14,side)
    export("Mirror")

    for z,w in ((.10,1.94),(1.43,1.94)):
        box("Mantel cornice",0,0,z,w,.62,.16,"Ivory")
    for x in (-.71,.71):
        box("Carved jamb",x,0,.76,.34,.56,1.20,"Stone")
        shell(x,-.30,1.17,.18)
    box("Firebox",0,.14,.68,1.14,.15,1.14,"Dark")
    box("Hearth frieze",0,-.07,1.29,1.68,.48,.24,"Ivory")
    shell(0,-.322,1.29,.23)
    for x in (-.25,-.08,.10,.27):
        sphere("Ember",x,.018,.31,.12,.15,.13,"Copper")
        sphere("Amber glow",x,-.01,.36+abs(x)*.37,.064,.09,.14,"Flame")
    export("Fireplace")

    for name,count,radius in (("Chandelier",8,.75),("Sconce",3,.25),("Candelabrum",5,.24)):
        if name=="Chandelier":
            cone("Ceiling rose",0,0,-.036,.21,.30,.073,"Gilt")
            line("Stem",[(0,0,0),(0,0,-1.03)],.043,"Gilt",False,False)
        elif name=="Sconce":
            sphere("Wall plate",0,0,.12,.14,.060,.22,"Gilt")
        else:
            cone("Foot",0,0,.042,.17,.13,.084,"Gilt")
            line("Stem",[(0,0,0),(0,0,.49)],.036,"Gilt",False,False)
        for i in range(count):
            a=(pi+(i+1)*pi/(count+1)) if name=="Sconce" else i*2*pi/count
            x,y=radius*cos(a),radius*sin(a)
            z=-.75 if name=="Chandelier" else .38
            line("Curved arm",[(0,0,z-.19),(x*.55,y*.55,z-.22),(x,y,z)],.024,"Gilt")
            cone("Drip cup",x,y,z,.084,.071,.04,"Gilt")
            cone("Candle",x,y,z+.10,.025,.022,.18,"Ivory")
            sphere("Flame",x,y,z+.208,.024,.024,.045,"Flame")
        export(name)

    vessel("Vase",0,0,0,[(.105,0),(.13,.07),(.18,.22),(.13,.36),(.075,.43),(.102,.49),(.08,.5),(.058,.43)],"Blue")
    for i in range(9):
        a=i*2.4
        x,y=.24*cos(a),.24*sin(a)
        z=.62+(i%4)*.084
        line("Stem",[(0,0,.40),(x*.60,y*.60,z-.12),(x,y,z)],.010,"Leaf")
        sphere("Leaf",x*.73,y*.73,z-.10,.095,.045,.016,"Leaf")
        for j in range(5):
            b=j*2*pi/5
            sphere("Petal",x+.04*cos(b),y+.04*sin(b),z,.042,.039,.027,"Rose" if i%2 else "Linen")
        sphere("Centre",x,y,z+.021,.025,.025,.019,"Gilt")
    export("Flowers")

    vessel("Staves",0,0,0,[(.29,0),(.31,.10),(.36,.45),(.31,.81),(.29,.87)],"Walnut")
    for z,r in ((.09,.31),(.31,.35),(.58,.35),(.79,.32)):
        ring("Copper hoop",0,0,z,r,r,.019,"Copper")
    cone("Lid",0,0,.87,.29,.29,.045,"Walnut")
    export("Barrel")
    box("Crate",0,0,.23,.70,.49,.46,"Walnut")
    for z in (.055,.18,.30,.42):
        box("Crate plank",0,0,z,.72,.51,.093,"Cloth",.006)
    export("Crate")

if wing and os.environ.get("PALACE_MODULE") and not any(c.name == os.environ["PALACE_MODULE"] for c in assets):
    raise ValueError("Unknown PALACE_MODULE")

# Lay the editable collections out side by side only in the source file.
for index, collection in enumerate(assets):
    for obj in collection.objects:
        obj.location.x+=(index%7)*5.0
        obj.location.y+=(index//7)*5.0
bpy.ops.wm.save_as_mainfile(filepath=str(root / ("ArtSource/Buckingham.blend" if wing else "ArtSource/Palace.blend")),compress=True)
print(f"PALACE_BLENDER_OK {len(assets)} modules")
