"""Buckingham Palace. Metres, Z up, front -Y. Shared clay surfaces."""
from math import cos, sin, pi


def build(box, sphere, cone, line, ring, scroll, shell, export):
    gold, cream, red, wood = "Gilt", "Ivory", "Rose", "Walnut"
    box("Seat", 0, 0, .54, 1.24, .96, .23, red, .11)
    box("Crest back", 0, .37, 1.32, 1.15, .23, 1.78, gold, .11)
    box("Velvet", 0, .23, 1.34, 1, .17, 1.58, red, .08)
    for i in range(5):
        for j in range(3):
            sphere("Tuft", (j-1)*.31+.056*(-1)**i, .14, .85+i*.25, .034,.025,.034,gold)
    for side in (-1,1):
        x = side*.56
        for y in (-.36,.36):
            cone("Finial",x,y,.48,.064,.09,.96,gold)
            sphere("Foot",x,y,.082,.092,.092,.082,wood)
        box("Armrest",x,0,1,.2,.99,.16,gold,.075)
        sphere("Scroll",x,-.46,1,.116,.12,.116,gold)
        scroll(0,.18,2.17,.8,side)
    shell(0,.17,2.26,.45)
    export("Throne")

    # Assembled wings of a fabric canopy.
    for side in (-1,1):
        for j in range(6):
            x = side*(1.23+j*.137)
            line("Fold",[(x,-.05,.14),(x*.96,-.12,1.3),(x*.76,-.05,3.5)],.114,red)
        sphere("Tie",side*1.57,-.09,1.28,.52,.18,.092,gold)
        sphere("Swag",side*.81,-.16,3.38,1.23,.25,.38,red)
    box("Rail",0,0,3.71,4.3,.34,.15,gold,.065)
    shell(0,-.37,3.51,.46)
    export("Baldachin")

    for x in (-.63,.63):
        for y in (-.42,.42):
            cone("Leg",x,y,.36,.044,.066,.72,wood)
            sphere("Foot",x,y,.06,.07,.07,.06,gold)
    box("Piano",0,0,.89,1.66,1.14,.44,"Dark",.105)
    box("Lid",0,0,1.13,1.72,1.19,.074,wood,.036)
    box("Keybed",0,-.68,.75,1.65,.37,.1,wood,.034)
    for i in range(22):
        x = (i-10.5)*.068
        box("Ivories",x,-.72,.815,.065,.24,.048,cream,.009)
        if i%7 not in (2,6) and i<21:
            box("Ebony",x+.034,-.65,.863,.04,.15,.065,"Dark",.01)
    export("Pianoforte")

    cone("Terracotta",0,0,.33,.27,.39,.66,"Copper")
    ring("Lip",0,0,.62,.39,.39,.053,cream)
    for i in range(15):
        a=i*2.4
        h=.94+.075*i
        r=.72-.025*i
        x,y=r*cos(a),r*sin(a)
        line("Stem",[(0,0,.62),(x*.4,y*.4,h-.12),(x,y,h)],.015,"Leaf")
        leaf=sphere("Leaf",x*.83,y*.83,h,.16,.084,.32,"Sage" if i%2 else "Leaf")
        leaf.rotation_euler=(0,.9,a)
        if i%3==0:
            for j in range(5):
                b=j*2*pi/5
                sphere("Blossom",x+.066*cos(b),y+.066*sin(b),h+.13,.061,.058,.07,red)
            sphere("Pollen",x,y,h+.15,.046,.046,.065,gold)
    export("OrangeryPot")

    for i in range(9):
        x=(i-4)*.43
        line("Glazing bar",[(x,-2,0),(x,-1.5,.41),(x,0,.68),(x,1.5,.41),(x,2,0)],.033,gold)
    for y,h in [(-2,0),(-1.5,.41),(0,.68),(1.5,.41),(2,0)]:
        box("Purlin",0,y,h,3.58,.072,.08,cream)
    for i in range(16):
        y=(i-7.5)*.25
        panel=box("Sky",0,y,.68*(1-y*y/4),3.44,.265,.023,"Glass",.01)
        panel.rotation_euler.x=-.31*y
    export("Skylight")

    cone("Saucer",0,0,.014,.13,.17,.028,cream)
    ring("Rim",0,0,.032,.16,.16,.009,gold)
    cone("Cup",0,0,.09,.065,.109,.128,"Blue")
    cone("Tea",0,0,.155,.102,.102,.004,wood)
    ring("Lip",0,0,.158,.107,.107,.009,gold)
    ring("Handle",.115,0,.094,.055,.044,.014,cream,True)
    export("Teacup")

    box("Shelf",0,0,-.045,1.48,.46,.09,wood,.03)
    box("Bead",0,-.22,-.045,1.49,.029,.033,gold,.012)
    for x in (-.58,.58):
        line("Bracket",[(x,.18,-.38),(x,.12,-.2),(x,-.16,-.086)],.035,gold)
    export("Ledge")
    box("Tread",0,0,.145,.82,.72,.07,wood,.03)
    for x in (-.31,.31):
        for y in (-.26,.26):
            cone("Foot",x,y,.061,.062,.05,.122,gold)
    export("Footstool")

    sphere("Push",0,0,0,.074,.049,.075,gold)
    sphere("Enamel",0,-.032,0,.052,.026,.052,"Blue")
    export("PorcelainButton")
    box("Moulded slab",0,0,0,1,1,1,cream,.055)
    export("SoftBlock")
