"""Blender 5.3: blender -b --python scripts/blender/prison_art.py -- PROJECT"""
import sys
from pathlib import Path
from math import sin, cos, tau
import bpy
import bmesh
from mathutils import Vector

root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
out = root / 'Assets/Art/Prison/Models'
out.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
groups = {}
collections = []


def part(mat, points, faces):
    verts, polys = groups.setdefault(mat, ([], []))
    start = len(verts)
    verts.extend((-x, -z, y) for x, y, z in points)
    polys.extend(tuple(i+start for i in face) for face in faces)


def box(x,y,z,w,h,d,m='Rust'):
    part(m, [(x+i*w/2,y+j*h/2,z+k*d/2) for i in (-1,1) for j in (-1,1) for k in (-1,1)],
         [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(1,5,7,3),(0,2,6,4)])


def rod(a,b,r,m='Rust',end=None,n=10):
    direction = (Vector(b)-Vector(a)).normalized()
    u = direction.orthogonal().normalized()
    v = direction.cross(u)
    points = [Vector(p)+s*(cos(t*tau/n)*u+sin(t*tau/n)*v)
              for p,s in ((a,r),(b,end or r)) for t in range(n)]
    part(m,points,[tuple(range(n)),tuple(range(n,2*n))]+
         [(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)])


def loop(x,y,z,a,b,r,m='Rust',axis='y',n=24):
    def point(i):
        u,v = a*cos(i*tau/n),b*sin(i*tau/n)
        return (x+u,y,z+v) if axis=='y' else (x+u,y+v,z)
    for i in range(n):
        rod(point(i),point(i+1),r,m,n=6)


def export(name):
    coll = bpy.data.collections.new(name)
    scene.collection.children.link(coll)
    collections.append(coll)
    bpy.ops.object.select_all(action='DESELECT')
    for key,(verts,faces) in groups.items():
        mesh = bpy.data.meshes.new(name+' '+key)
        mesh.from_pydata(verts,[],faces)
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        uv = mesh.uv_layers.new()
        for f in mesh.polygons:
            axis = max(range(3),key=lambda i:abs(f.normal[i]))
            for i in f.loop_indices:
                x,y,z = mesh.vertices[mesh.loops[i].vertex_index].co
                u,v = ((y,z), (x,z), (x,y))[axis]
                uv.data[i].uv = (u+.5,v+.5)
        mat = bpy.data.materials.get(key) or bpy.data.materials.new(key)
        mesh.materials.append(mat)
        obj = bpy.data.objects.new(mesh.name,mesh)
        coll.objects.link(obj)
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,
                             object_types={'MESH'},axis_forward='-Z',axis_up='Y',
                             apply_unit_scale=True,bake_anim=False,path_mode='STRIP')
    groups.clear()


for name,key in [('Wall','Paint'),('Floor','Concrete'),('Poster','Print')]:
    box(0,0,0,1,1,1,key)
    export(name)

# Hinged at x=0, swings about the vertical axis.
for i in range(10):
    rod((i*.12,.03,0),(i*.12,2.23,0),.021)
for h in (.06,.94,2.21):
    box(.54,h,0,1.12,.075,.07)
for h in (.29,1.88):
    rod((0,h,0),(0,h+.16,0),.05,'Steel')
box(.989,.99,0,.185,.245,.095)
rod((1,.98,-.065),(1,.98,.065),.027,'Dark')
export('Door')

for x in (-.345,.345):
    for z in (-.96,.96):
        rod((x,0,z),(x,1.81,z),.032)
    for y in (.35,1.35,1.76):
        box(x,y,0,.052,.055,1.96)
    for y in (.35,1.35):
        for i in range(12):
            box(0,y,i*.167-.92,.69,.022,.04)
for z in (-.96,.96):
    for h in (.35,.65,1.35,1.76):
        box(0,h,z,.7,.048,.042)
for z in (.41,.79):
    rod((.39,.04,z),(.39,1.76,z),.023)
for i in range(5):
    rod((.39,.22+i*.28,.41),(.39,.22+i*.28,.79),.021)
export('Bunk')
box(0,.067,0,.66,.134,1.84,'Canvas')
box(0,.175,-.67,.48,.087,.32,'Canvas')
box(0,.153,.55,.67,.042,.68,'Blanket')
for z in (.32,.36,.76):
    box(0,.176,z,.67,.007,.018,'Canvas')
export('Mattress')

box(0,.43,-.22,.51,.86,.22,'Steel')
rod((0,.02,.09),(0,.395,.09),.147,'Steel',.244,16)
rod((0,.392,.09),(0,.4,.09),.185,'Dark',n=16)
loop(0,.405,.09,.212,.227,.03,'Steel')
rod((0,.64,-.10),(0,.65,-.085),.055,'Rust')
export('Toilet')
rod((0,-.13,0),(0,0,0),.13,'Steel',.208,16)
rod((0,0,0),(0,.004,0),.17,'Dark')
loop(0,.01,0,.19,.19,.022,'Steel')
rod((0,0,-.17),(0,.16,-.17),.019,'Steel')
rod((0,.16,-.17),(0,.16,-.035),.02,'Steel')
export('Sink')
box(0,.012,0,.6,.024,.77,'Steel')
box(0,.026,0,.21,.012,.59,'Dark')
loop(0,.041,0,.154,.33,.024,'Steel')
for x in (-.228,.228):
    for i in range(14):
        box(x,.04,i*.04-.26,.097,.025,.018,'Steel')
box(0,.09,-.334,.4,.133,.09,'Steel')
export('Squat')
rod((0,.4,0),(0,2.08,0),.029)
rod((0,2.08,0),(0,2.08,.33),.03)
rod((0,2.08,.33),(0,1.98,.33),.036,'Steel',.111)
loop(0,1,.071,.082,.082,.015,'Rust','z')
for i in range(4):
    rod((0,1.91-i*.19,.33),(0,1.88-i*.19,.33),.006,'Glass',.011)
export('Shower')
rod((0,0,0),(0,.006,0),.172,'Dark',n=24)
loop(0,.012,0,.165,.165,.015)
for i in range(-5,6):
    box(i*.026,.012,0,.013,.013,2*(.026-(i*.026)**2)**.5)
export('Drain')

def bucket():
    rod((0,0,0),(0,.34,0),.134,'Ochre',.186,16)
    rod((0,.34,0),(0,.344,0),.16,'Waste')
    loop(0,.345,0,.182,.182,.012)
    loop(0,.31,0,.185,.193,.008,'Steel','z')


bucket()
export('Bucket')
for x in (-.24,.24):
    for z in (-.35,.35):
        rod((x-.032,.08,z),(x+.032,.08,z),.08,'Dark')
    rod((x,.15,-.37),(x,.98,-.37),.021)
rod((-.24,.98,-.37),(.24,.98,-.37),.022)
box(0,.175,0,.56,.07,.85)
box(0,.43,0,.52,.48,.65,'Ochre')
box(0,.674,0,.46,.01,.59,'Waste')
rod((0,.56,0),(.19,1.56,.33),.022,'Canvas')
for i in range(13):
    rod((.19,1.56,.33),(.07+i*.02,1.35,.36),.012,'Canvas')
export('MopCart')
box(0,0,0,.61,.046,.144)
for i,m in enumerate(['Steel','Ochre','Blanket','Canvas']):
    x=i*.135-.2
    rod((x,-.09,0),(x,.16,0),.011,m)
    box(x,.147,.012,.026,.05,.02,'Canvas')
export('ToothbrushRack')

box(0,.77,0,1.43,.07,.64,'Canvas')
for x in (-.64,.64):
    for z in (-.26,.26):
        box(x,.39,z,.055,.78,.055)
box(.37,.9,0,.28,.19,.29,'Dark')
for i in range(7):
    box(.37,.84+i*.02,.15,.22,.009,.02,'Steel')
export('Desk')
rod((0,0,-.15),(0,0,.2),.104,'Rust',.175,16)
rod((0,0,.201),(0,0,.21),.154,'Glow',n=16)
for x in (-.18,.18):
    box(x,-.12,0,.041,.3,.06)
box(0,-.25,0,.4,.06,.06)
export('Searchlight')
rod((0,0,0),(0,0,.27),.055,'Steel',.17)
rod((0,0,.27),(0,0,.28),.145,'Dark')
export('Speaker')
box(0,0,0,1.19,.049,.22)
for z in (-.058,.058):
    rod((-.55,-.061,z),(.55,-.061,z),.026,'Glow')
    for x in (-.56,.56):
        box(x,-.046,z,.055,.089,.079,'Steel')
export('Fluorescent')
for y in (0,.145):
    rod((0,y,-.5),(0,y,.5),.049)
    for z in (-.46,.46):
        rod((0,y,z-.03),(0,y,z+.03),.065,'Steel')
export('Pipes')
for x in (-.5,.5):
    rod((x,0,0),(x,3,0),.036)
for y in (.05,2.72,2.96):
    rod((-.5,y,0),(.5,y,0),.019)
for i in range(-6,17):
    a,b=max(0,-i/6),min(1,2.72-i/6)
    if b>a:
        for s in (-1,1):
            rod((s*(a-.5),i/6+a,0),(s*(b-.5),i/6+b,0),.006,'Steel',n=4)
export('Fence')

# A one metre open sleeve with a continuous inward-facing bore.
n=32
part('Rust', [(r*cos(tau*i/n),r*sin(tau*i/n),z)
              for r in (.45,.505) for z in (-.5,.5) for i in range(n)],
     [(a*n+i,a*n+(i+1)%n,b*n+(i+1)%n,b*n+i)
      for a,b in ((0,1),(1,3),(3,2),(2,0)) for i in range(n)])
loop(0,0,.438,.511,.511,.032,'Steel','z')
export('Sewer')
rod((0,0,-.055),(0,0,.055),.451,'Steel',n=32)
for i in range(-2,3):
    box(i*.15,0,.06,.036,2*(.195-(i*.15)**2)**.5,.034)
export('Seal')
loop(0,0,0,.437,.437,.015,'Steel','z')
for i in range(8):
    a=i*tau/8
    rod((.44*cos(a),.44*sin(a),0),(.41*cos(a),.41*sin(a),.07),.025,'Steel',.004)
export('Rupture')
loop(0,0,0,.443,.443,.033,'Steel','z')
for i in range(-4,5):
    h=(.2-(i*.09)**2)**.5
    rod((i*.09,-h,0),(i*.09,h,0),.016)
export('Grate')
box(0,0,0,1,1,1,'Paint')
export('Plug')
for s in (-1,1):
    for i in range(13):
        box(s*(.48+.008*sin(i*4)),.05+i*.1,0,.055+.04*cos(i*7),.1,.24,'Concrete')
for i in range(10):
    box(i*.1-.45,1.286,0,.1,.045+.04*sin(i*8),.24,'Concrete')
export('Breach')

for i,c in enumerate(collections):
    for obj in c.objects:
        obj.location = (i%6*3,i//6*4,0)

# Only the source .blend needs image nodes. FBX uses the same material keys in Unity.
colors = {'Dark':(.022,.018,.016), 'Blanket':(.08,.14,.15), 'Ochre':(.89,.53,.045),
          'Glow':(1,.89,.53), 'Glass':(.18,.35,.39)}
for key in ['Marks','Graffiti','Gravel']:
    bpy.data.materials.new(key)
for mat in bpy.data.materials:
    if mat.name not in colors and not (out.parent/'Textures'/(mat.name+'.png')).exists():
        continue
    mat.use_nodes = True
    tree = mat.node_tree
    bs = tree.nodes.get('Principled BSDF')
    if mat.name in colors:
        col = (*colors[mat.name],1)
        bs.inputs['Base Color'].default_value = col
        mat.diffuse_color = col
        if mat.name=='Glow':
            bs.inputs['Emission Color'].default_value = col
            bs.inputs['Emission Strength'].default_value = 4
    else:
        tex = tree.nodes.new('ShaderNodeTexImage')
        tex.location = (-510,300)
        tex.image = bpy.data.images.load(str(out.parent/'Textures'/(mat.name+'.png')))
        tree.links.new(tex.outputs[0],bs.inputs['Base Color'])
        if mat.name in ('Steel','Rust'):
            bs.inputs['Metallic'].default_value = .47
            bs.inputs['Roughness'].default_value = .42
    mat.use_fake_user = True
bpy.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/Prison.blend'),compress=True,relative_remap=True)

if '--preview' not in sys.argv:
    sys.exit(0)

# Kit review only. The authoritative assembly and physics live in PrisonBuilder.
from math import radians
for coll in collections:
    coll.hide_render = True


def put(name,x,y,z,yaw=0,size=(1,1,1),surface=None):
    for src in bpy.data.collections[name].objects:
        obj = bpy.data.objects.new(name,src.data)
        scene.collection.objects.link(obj)
        obj.location = (-x,-z,y)
        obj.rotation_euler.z = -radians(yaw)
        obj.scale = (size[0],size[2],size[1])
        if surface:
            obj.material_slots[0].link = 'OBJECT'
            obj.material_slots[0].material = bpy.data.materials[surface]


def wall(x,z,w,d,key='Paint',y=1.2,h=2.4):
    put('Wall',x,y,z,0,(w,h,d),key)


def floor(x,z,w,d,m='Concrete'):
    put('Floor',x,-.06,z,0,(w,.12,d),m)


def light(x,y,z,power,color=(.57,.87,1)):
    bulb = bpy.data.lights.new('Fill','POINT')
    bulb.energy = power
    bulb.color = color
    bulb.shadow_soft_size = .46
    obj = bpy.data.objects.new('Fill',bulb)
    scene.collection.objects.link(obj)
    obj.location = (-x,-z,y)


for i in range(6):
    floor(0,1+i*2,1.8,2)
floor(0,13.5,4,3)
floor(0,-1.12,2.6,2)
floor(-2.54,2,3,2.5)
floor(4.04,.5,6,6,'Gravel')
for s in (-1,1):
    for z,d in ((.65,1.3),(3.3,1.4),(10.32,3.36)):
        wall(s*.92,z,.24,d)
    for z in (3.88,6.32,8.76):
        wall(s*2.54,z,3.24,.24,'Marks')
    for z in (5.1,7.54):
        floor(s*2.54,z,3.24,2.2)
        wall(s*4.16,z,.24,2.2,'Graffiti')
        put('Poster',s*4.031,1.03,z-.47,-90*s,(.91,1.42,.008))
        put('Door',s*.92,0,z+.10,0 if s==1 else 180)
        for i in range(9):
            wall(s*.92,z+.18+i*.11,.038,.038,'Rust')
        for h in (.06,1,2.22):
            wall(s*.92,z+.61,.062,.99,'Rust',h,.064)
        wall(s*.92,z-.44,.24,1.12,'Paint',2.34,.12)
        put('Bunk',s*2.2,0,z+.64,90)
        for h in (.38,1.38):
            put('Mattress',s*2.2,h,z+.64,90)
        put('Toilet',s*3.68,0,z+.69,-90*s)
        put('Sink',s*3.83,.87,z+.69,-90*s)
        wall(s*1.22,z-.44,.095,1.03,'Ochre',.004,.008)
        light(s*2.34,2.03,z-.25,60)
    wall(s*2.12,13.5,.24,3)
    wall(s*1.52,11.99,1.2,.24)
    floor(s*4.68,10,.8,12)
    wall(s*5.2,10,.24,12,'Concrete',.65,1.3)
    wall(s*4.16,12.07,.24,6.62,'Concrete',.65,1.3)
wall(0,15.12,4.24,.24)
floor(0,15.64,8.56,.8)
wall(0,16.16,10.4,.24,'Concrete',.65,1.3)
for z in (.63,3.37):
    wall(-2.54,z,3,.24)
wall(-4.16,2,.24,2.74)
put('MopCart',-3,0,2.4)
put('Desk',0,0,-.62)
wall(0,-2.24,2.84,.24)
for s in (-1,1):
    wall(s*1.42,-1.12,.24,2.24)
    for i in range(6):
        put('Fence',1.54+i,0,.5+3*s)
for i in range(6):
    put('Fence',7.04,0,i-2,90)
for i in range(3):
    put('Squat',i-1.5,0,14.42,180)
put('Shower',1.47,0,14.9,180)
put('Drain',0,0,6)
for i in range(12):
    put('Pipes',-.69,2.09,.5+i)
for i in range(25):
    put('Sewer',-5.58-i,.45,10.5,90)
for i in range(5):
    light(0,2.08,1.1+i*2.47,66,(1,.84,.44) if i%2 else (.41,.82,1))
light(0,2,13.35,100)
light(-2.51,2,2,75)
light(4.04,4,1,292)

scene.render.engine='CYCLES'
scene.cycles.samples=6
scene.cycles.max_bounces=3
scene.cycles.use_denoising=True
scene.world=bpy.data.worlds.new('Night')
scene.world.color=(.38,.48,.59)
cam = bpy.data.cameras.new('Review')
scene.camera=bpy.data.objects.new('Review',cam)
scene.collection.objects.link(scene.camera)
scene.render.resolution_x=960
scene.render.resolution_y=640
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
dest = root/'Artifacts/PrisonPreview'
dest.mkdir(parents=True,exist_ok=True)


def shot(name,p,q,mm):
    def coord(a):
        return Vector((-a[0],-a[2],a[1]))
    scene.camera.location=coord(p)
    scene.camera.rotation_euler=(coord(q)-coord(p)).to_track_quat('-Z','Y').to_euler()
    cam.type='PERSP' if mm else 'ORTHO'
    cam.ortho_scale=29
    cam.lens=mm or 30
    scene.render.filepath=str(dest/('blender-'+name+'.png'))
    bpy.ops.render.render(write_still=True)


shot('layout',(1,26,6.72),(1,0,6.73),0)
for x,z,w,d in ((0,6,2,12),(0,13.5,4,3),(0,-1.12,3,2.24),(-2.54,2,3,2.5)):
    wall(x,z,w,d,'Concrete',2.49,.18)
for s in (-1,1):
    wall(s*2.58,6.32,3.26,4.88,'Concrete',2.49,.18)
for i in range(5):
    put('Fluorescent',0,2.36,1.1+i*2.47)
scene.view_settings.exposure=-.65
scene.world.color=(.018,.043,.068)
shot('corridor',(.21,1.52,3.16),(-.14,1.32,8),17)
shot('cell',(1.69,1.54,4.37),(3.59,1.04,5.23),15)
