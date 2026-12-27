"""Normalised architectural shells and low reliefs for the Palace kit.
The spring line is 3 m below the crown. Inward normals face the occupied space.
"""
from math import cos, sin, pi
import bpy


def build(finish, box, sphere, cone, line, ring, shell, export):
    gold, plaster, honey = "Gilt", "Ivory", "Linen"

    def surface(name, vertices, faces, mat):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(vertices, [], faces)
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        finish(obj, name, mat, True)
        layer = mesh.uv_layers.new()
        for loop in mesh.loops:
            v = mesh.vertices[loop.vertex_index].co
            layer.data[loop.index].uv = (v.x*.35 + v.z*.14, v.y*.35 + v.z*.14)

    # Each strip follows the same surface as the plaster, including at the corners.
    def vault(dome):
        def point(t, a, drop=0):
            x, y = cos(a), sin(a)
            k = 1/max(abs(x), abs(y))
            if dome:
                r = 5*cos(t*pi/2)*(1+(k-1)*(1-t)**3)
                z = 3*(sin(t*pi/2)-1)
            else:
                r = (5-1.65*(1-cos(min(1,t/.56)*pi/2))-3.35*max(0,(t-.56)/.44))*k
                z = 3*(sin(min(1,t/.56)*pi/2)-1)
            return (x*r,y*r,z-drop)

        def strip(name, ts, angles, mat, drop, twist=0):
            n = len(angles)
            vs = [point(t,a+twist*t,drop) for t in ts for a in angles]
            fs = [(i,i+n,i+n+1,i+1) for j in range(len(ts)-1)
                  for i in range(j*n,j*n+n-1)]
            surface(name,vs,fs,mat)

        circle = [i*pi/64 for i in range(129)]
        curve = [i/50 for i in range(50)]+[.9999]
        strip("Vault",curve,circle,plaster,.02)
        for t,w,mat in [(.024,.018,gold),(.073,.012,honey),(.104,.007,gold),
                        (.466,.008,gold),(.508,.023,honey),(.54,.009,gold),(.59,.006,gold)]:
            strip("Moulding",[t-w,t,t+w],circle,mat,.072)
        count=32 if dome else 16
        for j in range(count):
            a=j*2*pi/count
            cap=.85 if dome else .55
            ts=[.01+(cap-.01)*i/28 for i in range(29)]
            strip("Arch rib",ts,[a-.018,a+.018],honey,.09)
            strip("Beading",ts,[a-.005,a+.005],gold,.108)
            if not dome:
                for sign in (-1,1):
                    strip("Lattice",[.112+i*.014 for i in range(26)],
                          [a-.005,a+.005],gold,.048,sign*.56)
            else:
                strip("Fan tracery",ts,[a+.088,a+.096],gold,.052,.123)
        for r,thick,mat in [(1.46,.056,gold),(1.31,.083,honey),(.62,.073,gold),(.37,.05,gold)]:
            ring("Rose moulding",0,0,-(.212 if dome else .095),r,r,thick,mat)
        for i in range(24):
            a=i*pi/12
            petal=sphere("Pressed leaf",.935*cos(a),.935*sin(a),-.175 if dome else -.087,.325,.092,.077,gold if i%2 else honey)
            petal.rotation_euler.z=a
        sphere("Rose boss",0,0,-.095,.58,.58,.16,honey)
        export("FanDome" if dome else "CovedVault")

    vault(True)
    vault(False)

    # A framed clay cameo, not a photographic reproduction.
    box("Frame",0,0,0,1.58,.125,2.18,gold,.06)
    box("Inset",0,-.063,0,1.45,.068,2.05,"Walnut",.032)
    box("Ground",0,-.096,0,1.36,.044,1.96,"Blue",.021)
    ring("Oval",0,-.13,0,.59,.87,.032,gold,True)
    shell(0,-.12,1.09,.41)
    sphere("Shoulders",0,-.132,-.46,.451,.064,.24,"Rose")
    sphere("Collar",0,-.175,-.29,.30,.053,.083,honey)
    sphere("Bust",-.045,-.137,.113,.236,.083,.322,honey)
    sphere("Profile",-.24,-.15,.085,.087,.067,.055,honey)
    for x,z,r in [(.01,.39,.205),(.18,.29,.156),(.26,.12,.112),(.25,-.034,.091),(.27,-.176,.086)]:
        sphere("Curl",x,-.175,z,r,.081,r,"Dark")
    sphere("Pearl",.11,-.214,.015,.042,.041,.05,gold)
    for s in (-1,1):
        for z in (-.99,.99):
            sphere("Corner",s*.69,-.11,z,.057,.035,.057,gold)
    export("ClayCameo")

    for i in range(16):
        a=i*pi/8
        x,y=cos(a),sin(a)
        line("Swag",[(.16*x,.16*y,-.13),(.37*x,.37*y,-.56),(.61*x,.61*y,-.93)],.017,gold)
        for j in range(3):
            r=.61-.116*j
            sphere("Drop",r*x,r*y,-1.04-.106*j,.045,.045,.135,"Glass" if i%2 else plaster)
    for r,z in [(.18,-.13),(.42,-.68),(.62,-.915),(.62,-.99),(.36,-1.21)]:
        ring("Chased band",0,0,z,r,r,.032,gold)
    sphere("Pendant",0,0,-1.32,.20,.20,.21,honey)
    export("CrystalBasket")


    # Clay landscape in a recessed frame. Each colour is an independent layer.
    box("Outer",0,0,0,1.74,.16,1.52,gold,.075)
    box("Inner",0,-.074,0,1.64,.09,1.42,"Walnut",.04)
    box("Sky",0,-.113,0,1.52,.055,1.30,"Blue",.025)
    sphere("Sun",.31,-.147,.31,.174,.043,.174,"Linen")
    for i,(x,h) in enumerate([(-.39,.1),(.34,-.055)]):
        sphere("Hill",x,-.158-.016*i,-.28,.364,.058,.313+h,"Sage")
    box("Lake",0,-.185,-.438,1.49,.055,.39,"Glass",.026)
    for i in range(3):
        box("Reflection",.27-.06*i,-.223,-.31-i*.083,.26-.042*i,.028,.025,honey,.01)
    for i,x in enumerate([-.54,-.38,-.16,.63]):
        box("Tree",x,-.213,-.13,.033,.032,.38,"Walnut",.012)
        sphere("Crown",x,-.227,.069,.092,.043,.16+.064*(i%2),"Leaf")
    shell(0,-.14,.76,.3)
    export("ClayLandscape")

    for side in (-1,1):
        for i in range(4):
            y=-.06-i*.042
            line("Velvet swag",[(0,y,0),(.43*side,y,-.24+i*.045),(.94*side,y,0)],.065,"Rose")
        line("Piping",[(0,-.105,-.067),(.43*side,-.105,-.307),(.94*side,-.105,-.067)],.024,gold)
        sphere("Knot",side*.925,-.13,-.044,.078,.088,.112,gold)
    shell(0,-.19,-.03,.23)
    export("Valance")


    # Overdoor ornament in royal blue enamel with a small clay crown and curling leaves.
    sphere("Enamel",0,-.024,0,.36,.075,.419,"Blue")
    ring("Raised bead",0,-.065,0,.362,.42,.036,gold,True)
    for s in (-1,1):
        line("Acanthus",[(s*.18,-.06,-.355),(s*.44,-.08,-.235),
                         (s*.69,-.064,.075),(s*.924,-.046,.13)],.029,gold)
        for j in range(4):
            x=.41+j*.127
            leaf=sphere("Leaf",s*x,-.081,-.15+.087*j,.062,.033,.137,gold)
            leaf.rotation_euler.y=s*(.45+j*.19)
        sphere("Pearl",s*.946,-.064,.142,.051,.042,.051,honey)
    box("Circlet",0,-.129,-.11,.357,.046,.061,gold,.022)
    for j in (-1,0,1):
        line("Crown",[(j*.106,-.126,-.09),(j*.156,-.13,.059),(j*.187,-.124,.118)],.04,gold)
        sphere("Finial",j*.19,-.126,.15 if j else .19,.048,.041,.05,honey)
    export("RoyalCrest")
