"""Hand-modelled reliefs and fittings. Dimensions in metres, front -Y, up Z."""
from math import cos, sin, pi


def build(box, sphere, cone, line, ring, scroll, shell, export):
    gold, milk, red, wood = "Gilt", "Ivory", "Rose", "Walnut"
    blue, brass, leaf = "Blue", "Copper", "Sage"

    def bead(name, x, y, z, w, d, h, mat, seed):
        # Deform the surface in object space before batching. Keep the rim and contact patch stable.
        blob = sphere(name, x, y, z, w, d, h, mat)
        for vertex in blob.data.vertices:
            u, v, t = vertex.co
            amount = .019 * (1 - t*t) * (sin(5*u + 2*v + seed)*cos(3*t + v) + .55*sin(7*v + seed))
            vertex.co *= 1 + amount
        return blob

    def flower(x, y, z, size, mat, phase):
        for j in range(7):
            a = j*2*pi/7 + phase
            petal = bead("Pressed petal", x+size*.57*cos(a), y-.02, z+size*.57*sin(a),
                         size*.55, size*.22, size*.29, mat, a)
            petal.rotation_euler.y = -a
        bead("Pollen", x, y-.06, z, size*.29, size*.23, size*.29, gold, phase)

    def fringe(x, y, z, scale):
        cone("Twisted cord", x, y, z-.09*scale, .016*scale, .014*scale, .18*scale, gold)
        sphere("Knot", x, y, z-.20*scale, .047*scale, .047*scale, .055*scale, gold)
        cone("Fringe", x, y, z-.31*scale, .077*scale, .035*scale, .17*scale, gold)

    # Triumphal arch with a set-back inset, maroon pelmet, returns and sculpted crest.
    for side in (-1, 1):
        x=side*2.19
        for z,r,h,mat in ((.12,.27,.24,gold),(.34,.24,.2,milk),(2.18,.157,3.5,milk),
                          (3.89,.21,.22,gold),(4.09,.28,.18,milk)):
            cone("Arch pier",x,0,z,r,r*.94,h,mat)
        for dx in (-.09,0,.09):
            line("Flute",[(x+dx,-.131,.51),(x+dx,-.131,3.79)],.017,gold,False,False)
        scroll(side*1.37,-.17,4.45,.38,side)
        fringe(side*1.91,-.26,3.77,1.5)
    for i,(r,t,mat) in enumerate(((2.25,.16,milk),(2.40,.043,gold),(2.08,.06,gold),(1.99,.075,red))):
        line("Arched order",[(r*cos(j*pi/32),-.05-i*.023,4.12+r*.64*sin(j*pi/32)) for j in range(33)],t,mat,False,False)
    for i in range(17):
        a=pi*(i+1)/18
        sphere("Rosette",2.25*cos(a),-.226,4.12+1.44*sin(a),.064,.033,.073,gold)
    shell(0,-.24,5.59,.74)
    box("Silk hanging",0,.17,2.08,3.93,.085,4.08,red,.04)
    for i in range(-7,8):
        bead("Fold",i*.246,.072,2.09,.141,.086,2.08,red,1+i)
    export("StateArch")

    # A shallow clock overmantel or end-wall relief. Raised hands, rosettes and applied enamel.
    box("Plinth",0,0,.09,1.62,.25,.18,wood,.065)
    box("Bead",0,-.022,.18,1.58,.28,.057,gold,.026)
    for s in (-1,1):
        scroll(.55*s,-.09,.39,.245,s)
        flower(.57*s,-.19,.35,.117,milk,s)
        line("Stem",[(.41*s,-.1,.32),(.58*s,-.082,.69),(.43*s,-.09,.88)],.022,gold)
        for j in range(4):
            sprig=bead("Leaf",(.585-.035*j)*s,-.11,.53+.088*j,.064,.038,.126,leaf,j)
            sprig.rotation_euler.y=s*(.92 if j%2 else -.44)
    sphere("Case",0,0,.59,.47,.195,.485,wood)
    sphere("Enamel",0,-.132,.59,.40,.094,.40,milk)
    ring("Dial",0,-.175,.59,.411,.411,.04,gold,True)
    for j in range(12):
        a=pi*j/6
        tick=box("Dial mark",.326*sin(a),-.202,.59+.326*cos(a),.019,.028,.061,wood,.006)
        tick.rotation_euler.y=a
    line("Hands",[(-.146,-.244,.704),(0,-.245,.59),(.203,-.245,.785)],.018,wood,False,False)
    sphere("Pin",0,-.25,.59,.039,.023,.039,gold)
    shell(0,-.065,1.075,.35)
    export("MantelClock")

    # Bed crown, paired tiebacks and gathered cloth. Pivot at the bed centre.
    for s in (-1,1):
        for j in range(6):
            u=j/5
            x=s*(.85+.33*u)
            line("Pleated silk",[(x,1.12,.43+.06*sin(j)),(x*.98,1.03,1.51),
                                 (x*.91,.87,2.22),(x*.46,.87,3.25)],.083,"Sage" if j<5 else gold)
        line("Tieback",[(.78*s,.97,1.61),(1.02*s,.89,1.53),(1.23*s,1.04,1.64)],.04,gold)
        fringe(.91*s,.907,1.56,1)
        for j in range(4):
            line("Scallop",[(0,.802-j*.059,3.16+j*.071),(.52*s,.801-j*.05,2.78+j*.078),
                            (1.16*s,.97,2.95+j*.051)],.066,red if j else gold)
    sphere("Coronet",0,.95,3.45,.66,.41,.28,red)
    for z,r in ((3.23,.71),(3.34,.72),(3.53,.63)):
        ring("Coronet band",0,.95,z,r,r*.68,.052,gold)
    for i in range(9):
        a=pi*i/8
        sphere("Pearl",.64*cos(a),.95-.435*sin(a),3.59,.055,.055,.082,milk)
    shell(0,.42,3.24,.49)
    export("SilkCrown")

    # Upholstery with piping, deep buttoning and a turned edge.
    box("Eiderdown",0,-.88,.836,2.21,.79,.076,blue,.063)
    for x in (-1.055,1.055):
        box("Turned end",x,-.88,.663,.11,.795,.435,blue,.054)
        box("Hem",x,-.88,.464,.122,.798,.048,gold,.021)
    for i in range(-3,4):
        for j in (-1,1):
            x=i*.291
            bead("Quilt",x,-.88+j*.17,.865,.169,.195,.036,blue,i+j)
        sphere("Button",x,-.88,.887,.029,.029,.014,gold)
    for z in (-1.21,-.54):
        line("Piping",[(-1.065,z,.863),(0,z,.878),(1.065,z,.863)],.019,gold)
    for s in (-1,1):
        pillow=bead("Cushion",s*.723,.875,1.057,.289,.153,.193,"Linen",s)
        pillow.rotation_euler.x=-.34
        sphere("Tuft",s*.723,.737,1.028,.039,.025,.037,blue)
    export("Quilt")

    # Small place setting. The existing usable teacup sits just above the charger.
    cone("Charger",0,0,.02,.156,.205,.04,milk)
    ring("Porcelain rim",0,0,.04,.195,.195,.009,gold)
    cone("Plate",0,0,.055,.129,.165,.03,"Porcelain")
    ring("Lip",0,0,.07,.155,.155,.009,milk)
    napkin=box("Napkin",0,0,.094,.125,.22,.05,red,.025)
    napkin.rotation_euler.z=.38
    ring("Napkin ring",0,0,.095,.081,.041,.013,gold,True)
    for s in (-1,1):
        box("Cutlery",s*.245,-.021,.016,.021,.277,.023,gold,.01)
        sphere("Spoon",s*.245,.125,.028,.036,.054,.014,gold)
    cone("Stem",.246,.228,.10,.015,.011,.18,gold)
    cone("Base",.246,.228,.011,.058,.048,.022,gold)
    cone("Goblet",.246,.228,.194,.042,.063,.109,"Porcelain")
    ring("Gold rim",.246,.228,.25,.061,.061,.008,gold)
    export("Service")

    # Leather-bound journal and a quill, with separate, slightly bent page blocks.
    box("Leather",0,0,.023,.55,.35,.046,wood,.021)
    for side in (-1,1):
        block=box("Vellum",side*.134,.003,.058,.254,.323,.065,milk,.021)
        block.rotation_euler.y=side*.10
        for j in range(5):
            line("Ink",[(side*.04,.117-j*.048,.104),(side*.12,.119-j*.048,.096),
                        (side*(.191+.023*sin(j)),.117-j*.048,.088)],.0038,brass)
    line("Ribbon",[(0,.14,.115),(0,-.169,.106),(.018,-.212,.02)],.012,red)
    cone("Inkwell",.375,.056,.063,.065,.051,.126,blue)
    ring("Brass neck",.375,.056,.129,.05,.05,.012,gold)
    line("Quill",[(.375,.056,.123),(.423,.057,.32),(.58,.072,.514)],.008,gold)
    feather=bead("Feather",.499,.07,.414,.062,.022,.174,"Linen",1)
    feather.rotation_euler.y=.64
    export("Journal")

    # Kitchen and service wing.
    for i in range(4):
        x=(i-1.5)*.31
        h=.092+(i%3)*.024
        cone("Pan",x,0,h,.122,.137,2*h,brass)
        ring("Rolled edge",x,0,2*h,.132,.132,.012,gold)
        sphere("Lid",x,0,2*h,.131,.131,.031,brass)
        sphere("Grip",x,0,2*h+.054,.036,.036,.034,wood)
        line("Handle",[(x,-.10,h),(x,-.21,h+.024),(x+.078,-.30,h+.06)],.019,wood)
    export("Cookware")

    box("Plate ledge",0,0,.048,1.95,.35,.098,wood,.034)
    for i in range(-2,3):
        x=i*.367
        radius=.164 if i%2 else .182
        sphere("China",x,0,.10+radius,radius,.056,radius,milk)
        ring("Blue edge",x,-.035,.10+radius,radius*.863,radius*.863,.012,blue,True)
        flower(x,-.048,.1+radius,.078,blue,i)
    for x in (-.726,.726):
        box("Bracket",x,.064,-.089,.104,.18,.25,wood,.021)
        scroll(x,-.062,-.096,.111)
    export("PlateRail")

    # Always wall-mounted, separate from the usable sink controls.
    box("Hook rail",0,0,.76,1.22,.126,.16,wood,.043)
    for i in range(-1,2):
        x=i*.374
        sphere("Peg",x,-.09,.754,.051,.073,.054,gold)
        h=.58+.075*(i+1)
        box("Towel",x,-.117,.705-h/2,.301,.099,h,milk if i!=0 else "Porcelain",.048)
        for j in range(2):
            box("Stripe",x,-.165,.772-h+j*.046,.281,.019,.023,blue,.009)
    export("LinenRail")

    for j in range(3):
        z=.076+j*.148
        box("Leather case",0,0,z,1.01-.09*j,.397,.144,wood if j!=1 else leaf,.046)
        for s in (-1,1):
            box("Buckle",s*.29,-.193,z,.067,.04,.147,brass,.019)
        line("Handle",[(-.12,-.195,z),(-.095,-.25,z),(0,-.261,z),(.12,-.195,z)],.018,gold)
    export("Luggage")

    # Roman column with fluted shaft and Ionic volutes. Spring line at 4m.
    for z,r,h,mat in ((.08,.31,.16,milk),(.232,.27,.152,gold),(2,.172,3.4,"Dark"),
                      (3.68,.243,.13,gold),(3.835,.279,.21,milk),(3.96,.317,.09,gold)):
        cone("Column",0,0,z,r,r*.94,h,mat)
    for i in range(10):
        a=2*pi*i/10
        line("Fluting",[(.169*cos(a),.169*sin(a),.34),(.162*cos(a),.162*sin(a),3.64)],.018,blue,False,False)
    for s in (-1,1):
        scroll(s*.194,-.232,3.816,.12,s)
    shell(0,-.255,3.81,.19)
    export("FlutedColumn")

    # Frieze for galleries and ballroom. Swags are hung from a line of floret bosses.
    for s in (-1,1):
        for j in range(2):
            line("Swag",[(s*.98,0,.014),(s*.56,-.034,-.238-j*.064),(0,-.034,-.05)],.021,gold)
        for i in range(7):
            x=.13+i*.121
            y=-.27*sin(x*pi)-.05
            b=bead("Laurel",x*s,-.045,y,.083,.024,.036,gold,i)
            b.rotation_euler.y=s*(.37+1.3*cos(x*pi))
    flower(0,-.073,0,.141,milk,1)
    fringe(0,-.07,-.054,.78)
    export("Festoon")

    # Slim turned spindle sleeve with curved openwork, aligned to each existing handrail post.
    for h,r in ((-.389,.078),(-.292,.059),(.261,.051),(.36,.064)):
        cone("Turned ring",0,0,h,r,r*.96,.055,gold)
    for s in (-1,1):
        line("Lyre",[(0,0,-.29),(.134*s,0,-.012),(.092*s,0,.17),(0,0,.25)],.018,gold)
        scroll(.071*s,0,.07,.059,s)
    sphere("Knop",0,0,-.196,.063,.061,.101,brass)
    export("Baluster")

    # Broad fronds with a rib and paired lanceolate leaves, rooted inside an existing pot.
    for i in range(9):
        a=2.4*i
        h=1.7+.12*(i%4)
        r=.92-.08*(i%3)
        def stem(t):
            return (cos(a)*r*t*t,sin(a)*r*t*t,h*t+.73*sin(t*pi))
        line("Rib",[stem(k/8) for k in range(9)],.022,leaf)
        for j in range(5):
            t=.58+j*.095
            x,y,z=stem(t)
            for s in (-1,1):
                tip=bead("Frond",x-.124*sin(a)*s,y+.124*cos(a)*s,z-.04,.061,.177,.026,
                         "Leaf" if i%2 else leaf,i+j)
                tip.rotation_euler=(-s*.39,.13,a+s*.32)
    export("Fern")
