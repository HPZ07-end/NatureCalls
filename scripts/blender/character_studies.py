"""Build the three reference-based character studies in Blender 4.5."""
import argparse
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def material(name, color, roughness=.64):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    return m


def finish(obj, name, mat, parent, smooth=False):
    obj.name = name
    obj.data.materials.append(mat)
    for face in obj.data.polygons:
        face.use_smooth = smooth
    if parent:
        for collection in list(obj.users_collection):
            collection.objects.unlink(obj)
        parent.users_collection[0].objects.link(obj)
        obj.parent = parent
    return obj


def block(name, center, size, radius, mat, parent, segments=1):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    obj = bpy.context.object
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bevel = obj.modifiers.new("Rounded edges", "BEVEL")
    bevel.width = radius
    bevel.segments = segments
    bevel.limit_method = "ANGLE"
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    finish(obj, name, mat, parent, True)
    normals = obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    normals.keep_sharp = True
    bpy.ops.object.modifier_apply(modifier=normals.name)
    return obj


def oval(name, center, size, mat, parent, segments=10, rings=6):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=1, location=center)
    obj = bpy.context.object
    obj.scale = tuple(v / 2 for v in size)
    return finish(obj, name, mat, parent, True)


def profile(name, rings, mat, parent, sides=12):
    verts = []
    for z, width, depth in rings:
        for i in range(sides):
            angle = 2 * math.pi * (i + .5) / sides
            x, y = math.cos(angle), math.sin(angle)
            verts.append((width * math.copysign(abs(x)**.76, x),
                          depth * math.copysign(abs(y)**.76, y), z))
    faces = [tuple(reversed(range(sides)))]
    for ring in range(len(rings)-1):
        for i in range(sides):
            a, b = ring*sides+i, ring*sides+(i+1)%sides
            faces.append((a,b,b+sides,a+sides))
    faces.append(tuple(range(len(verts)-sides,len(verts))))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    finish(obj, name, mat, parent, True)
    mesh.polygons[0].use_smooth = mesh.polygons[-1].use_smooth = False
    return obj


def limb(name, bottom, top, r0, r1, mat, parent):
    start, end = Vector(bottom), Vector(top)
    length = (end-start).length
    bevel = min(.033, length*.22, r0*.31)
    obj = profile(name, [(0,r0*.78,r0*.72),
                         (bevel,r0,r0*.9),
                         (length-bevel,r1,r1*.9),
                         (length,r1*.76,r1*.69)], mat, parent, 10)
    obj.rotation_euler = (end-start).to_track_quat("Z","Y").to_euler()
    obj.location = start
    return obj


def body_part(name, rings, mat, parent, side):
    """Connect shaped horizontal sections from sole or fingertips upwards."""
    sides = 10
    vertices = []
    for x, y, z, width, depth in rings:
        for i in range(sides):
            angle = math.tau * (i + .5) / sides
            u, v = math.cos(angle), math.sin(angle)
            px = x + width * math.copysign(abs(u)**.74, u)
            py = y + depth * math.copysign(abs(v)**.74, v)
            vertices.append((side*px, py, z))
    faces = [tuple(reversed(range(sides)))]
    for ring_index in range(len(rings)-1):
        offset = ring_index*sides
        for i in range(sides):
            a, b = offset+i, offset+(i+1)%sides
            faces.append((a,b,b+sides,a+sides))
    faces.append(tuple(range(len(vertices)-sides,len(vertices))))
    if side == -1:
        faces = [tuple(reversed(face)) for face in faces]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    finish(obj, name, mat, parent, True)
    mesh.polygons[0].use_smooth = mesh.polygons[-1].use_smooth = False
    return obj


def hand_details(side, label, wrist, skin, parent):
    # Four adjacent rounded tips sit against a shared palm. Shorter outer
    # fingers give the hand an arched silhouette from the front.
    for index, (finger, length) in enumerate([
        ("Index", .082), ("Middle", .094), ("Ring", .089), ("Little", .072)
    ]):
        x = side * (.380 + index*.028)
        finger_mesh = block(f"{label} · {finger}", (x,-.073,wrist-.095),
                            (.033,.068-index*.004,length), .015, skin, parent, 2)
        finger_mesh.rotation_euler.y = side * math.radians(-7)
    thumb = oval(f"{label} · Thumb", (side*.361,-.089,wrist-.066),
                 (.056,.068,.104), skin, parent, 12, 7)
    thumb.rotation_euler.y = side * math.radians(29)


def mouth_line(head_bottom, ink, parent):
    curve = bpy.data.curves.new("Mouth curve", "CURVE")
    curve.dimensions = "3D"
    curve.resolution_u = 4
    curve.bevel_depth = .006
    curve.bevel_resolution = 1
    curve.use_fill_caps = True
    spline = curve.splines.new("BEZIER")
    spline.bezier_points.add(2)
    for point, (x,z) in zip(spline.bezier_points,[(-.039,.129),(0,.119),(.039,.130)]):
        point.co=(x,-.193,head_bottom+z)
        point.handle_left_type=point.handle_right_type="AUTO"
    obj=bpy.data.objects.new("Mouth · expression",curve)
    bpy.context.collection.objects.link(obj)
    finish_curve_collection = parent.users_collection[0]
    bpy.context.collection.objects.unlink(obj)
    finish_curve_collection.objects.link(obj)
    obj.parent=parent
    curve.materials.append(ink)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active=obj
    bpy.ops.object.convert(target="MESH")


def character(name, height, knee, hips, shoulder, elbow_drop, wrist_drop, m):
    collection = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(collection)
    root = bpy.data.objects.new(name, None)
    collection.objects.link(root)
    root.empty_display_size = .06
    root["Design height (m)"] = height
    skin, hair, shirt, shorts, ink, blush, white, inner = m
    head_bottom = height - .59
    neck_top = head_bottom + .026
    profile("Neck", [(shoulder-.026,.12,.099),(shoulder+.022,.104,.092),
                     (neck_top,.10,.091)], skin, root, 10)
    profile("Sleeveless shirt", [(hips+.053,.225,.140),(hips+.081,.224,.149),
              (shoulder-.14,.222,.154),(shoulder-.048,.234,.146),
              (shoulder-.018,.2,.121),(shoulder+.012,.123,.101)], shirt, root)
    profile("Shorts waistband and seat", [(hips-.102,.157,.113),(hips-.043,.221,.143),
              (hips+.039,.228,.149),(hips+.066,.222,.142)], shorts, root)
    block("Face", (0,0,head_bottom+.226),(.464,.383,.464),.057,skin,root,2)
    block("Hair · crown", (0,.009,height-.094),(.513,.443,.188),.062,hair,root,2)
    block("Hair · fringe", (0,-.139,height-.112),(.496,.205,.151),.046,hair,root,2)
    block("Hair · back", (0,.132,head_bottom+.251),(.461,.150,.365),.045,hair,root)
    for side, label in [(-1,"L"),(1,"R")]:
        block("Sideburn "+label,(side*.205,.073,head_bottom+.301),(.085,.214,.224),.032,hair,root)
        oval("Ear "+label,(side*.236,-.004,head_bottom+.214),(.113,.117,.132),skin,root)
        oval("Inner ear "+label,(side*.261,-.048,head_bottom+.215),(.049,.030,.073),inner,root,8,5)
        oval("Ear fold "+label,(side*.250,-.064,head_bottom+.201),(.030,.022,.041),skin,root,8,4)
        x = side*.105
        oval("Eye socket "+label,(x,-.190,head_bottom+.257),(.067,.017,.093),inner,root,10,5)
        block("Eye "+label,(x,-.198,head_bottom+.259),(.052,.026,.076),.012,ink,root,2)
        oval("Catchlight "+label,(x+.008,-.212,head_bottom+.280),(.017,.007,.018),white,root,8,4)
        oval("Eye reflection "+label,(x-.010,-.211,head_bottom+.244),(.008,.004,.008),white,root,6,3)
        brow=block("Brow "+label,(x,-.194,head_bottom+.343),(.078,.030,.027),.011,ink,root,2)
        brow.rotation_euler.y=side*math.radians(-8)
        oval("Cheek "+label,(side*.148,-.191,head_bottom+.176),(.069,.019,.032),blush,root,10,5)
        elbow=shoulder-elbow_drop
        wrist=shoulder-wrist_drop
        body_part("Arm and palm "+label, [
            (.424,-.044,wrist-.108,.045,.039),
            (.424,-.043,wrist-.090,.057,.051),
            (.421,-.040,wrist-.061,.057,.059),
            (.407,-.032,wrist-.028,.054,.052),
            (.396,-.027,wrist+.004,.047,.044),
            (.383,-.019,wrist+.043,.055,.052),
            (.343,-.008,elbow-.036,.068,.066),
            (.328,-.003,elbow,.065,.064),
            (.313,.003,elbow+.038,.078,.073),
            (.263,.008,shoulder-.108,.085,.089),
            (.222,.012,shoulder-.060,.091,.092),
            (.196,.012,shoulder-.030,.070,.069),
            (.176,.012,shoulder-.022,.035,.036),
        ],skin,root,side)
        hand_details(side,label,wrist,skin,root)
        leg_x=side*.122
        cuff=hips-.216 if name!="Swift" else hips-.194
        limb("Shorts cuff "+label,(leg_x,0,cuff),(leg_x,0,hips+.018),.101,.102,shorts,root)
        body_part("Leg and bare foot "+label, [
            (.132,-.081,0,.079,.113),
            (.135,-.084,.023,.098,.135),
            (.136,-.081,.056,.098,.130),
            (.134,-.064,.084,.093,.114),
            (.126,-.031,.114,.084,.084),
            (.122,.002,.154,.075,.068),
            (.122,.012,(.154+knee)*.5,.084,.077),
            (.122,.003,knee-.032,.086,.075),
            (.122,-.009,knee,.085,.077),
            (.122,.002,knee+.026,.091,.081),
            (.122,.012,cuff+.022,.094,.089),
        ],skin,root,side)
    oval("Nose",(0,-.204,head_bottom+.205),(.071,.074,.076),skin,root)
    mouth_line(head_bottom,ink,root)
    meshes=[o for o in collection.objects if o.type=="MESH"]
    for obj in meshes:
        obj.data.calc_loop_triangles()
    count=sum(len(o.data.loop_triangles) for o in meshes)
    root["Triangle count"] = count
    return collection,root,count


def look(obj, target):
    obj.rotation_euler=(Vector(target)-obj.location).to_track_quat("-Z","Y").to_euler()


def camera(name, pos, target, size):
    bpy.ops.object.camera_add(location=pos)
    cam=bpy.context.object
    cam.name=name
    cam.data.type="ORTHO"
    cam.data.ortho_scale=size
    look(cam,target)
    return cam


def studio(models):
    scene=bpy.context.scene
    scene.unit_settings.system="METRIC"
    backdrop=material("Studio · warm ivory",(.81,.71,.62))
    block("Studio floor",(0,0,-.065),(200,200,.13),.001,backdrop,None)
    scene.world=bpy.data.worlds.new("Studio sky")
    scene.world.use_nodes=True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value=(.60,.69,.84,1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value=.33
    for name,pos,power,size,color in [
        ("Key",(-3,-4,7),680,4,(1,.86,.73)),
        ("Fill",(3,-4,4),280,5,(.83,.91,1)),
        ("Rim",(1,4,6),520,3,(1,.82,.66)),
    ]:
        bpy.ops.object.light_add(type="AREA",location=pos)
        light=bpy.context.object
        light.name=name
        light.data.energy=power
        light.data.shape="DISK"
        light.data.size=size
        light.data.color=color
        look(light,(0,0,1))
    front=camera("Front lineup",(0,-8,2.06),(0,0,1.17),4.2)
    for i,(_,root,_) in enumerate(models):
        root.location.x=(i-1)*1.28
    scene.camera=front
    scene.render.engine="CYCLES"
    scene.cycles.samples=24
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1200
    scene.render.resolution_y=880
    scene.render.resolution_percentage=100
    scene.view_settings.view_transform="AgX"
    scene.view_settings.look="AgX - Medium High Contrast"
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=="VIEW_3D":
                area.spaces.active.region_3d.view_perspective="CAMERA"
    return front


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("output",type=Path)
    parser.add_argument("previews",type=Path)
    args=parser.parse_args(sys.argv[sys.argv.index("--")+1:])
    output=args.output.resolve()
    output.mkdir(parents=True,exist_ok=True)
    previews=args.previews.resolve()
    previews.mkdir(parents=True,exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    palette=[material(*args) for args in [
        ("Skin · peach",(.81,.365,.165)),("Hair · chestnut",(.35,.139,.073)),
        ("Tank top · warm cotton",(.78,.63,.55)),("Shorts · taupe",(.282,.227,.203)),
        ("Features · dark plum",(.027,.015,.029),.38),("Cheeks · coral",(.80,.211,.134)),
        ("Eye glints",(.97,.95,.86),.25),("Skin · creases",(.48,.18,.076)),
    ]]
    models=[character(*values,palette) for values in [
        ("Swift",1.64,.277,.595,1.008,.244,.389),
        ("Balanced",2.00,.464,.834,1.366,.321,.535),
        ("Tall",2.30,.556,.996,1.655,.369,.626),
    ]]
    front=studio(models)
    scene=bpy.context.scene
    details=camera("Side and high three-quarter",(0,-6,3.45),(0,0,1.18),3.87)
    scene.camera=front
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(output/"NatureCalls-Characters.blend"),compress=True)
    scene.render.filepath=str(previews/"Front.png")
    bpy.ops.render.render(write_still=True)
    models[0][0].hide_render=True
    models[1][1].location.x=-.64
    models[1][1].rotation_euler.z=-math.pi/2
    models[2][1].location.x=.64
    models[2][1].rotation_euler.z=math.radians(144)
    scene.camera=details
    scene.render.filepath=str(previews/"Details.png")
    bpy.ops.render.render(write_still=True)
    models[2][0].hide_render=True
    balanced=models[1][1]
    balanced.location.x=0
    balanced.rotation_euler.z=0
    scene.render.resolution_x=720
    scene.render.resolution_y=720
    for label, eye, target, size in [
        ("Face",(.42,-2,1.95),(0,0,1.71),.79),
        ("Hand",(.41,-1,.85),(.394,-.047,.756),.29),
    ]:
        scene.camera=camera(label+" close-up",eye,target,size)
        scene.render.filepath=str(previews/(label+".png"))
        bpy.ops.render.render(write_still=True)
    report=[dict(name=c.name,height_m=r["Design height (m)"],triangles=n) for c,r,n in models]
    assert all(0<n<4600 for _,_,n in models), report
    (previews/"MeshStats.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf8")
    print("Character mesh report", report)


if __name__=="__main__":
    main()
