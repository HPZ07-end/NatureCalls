"""Repaint the Prison kit. Run with Python, Pillow and numpy."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[2] / 'Assets/Art/Prison'
for folder in ('Textures', 'Uniform'):
    (root / folder).mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(714)
N = 512
y, x = np.indices((N, N)) / N


def noise(w, h=None):
    grid = rng.standard_normal((h or w, w)).astype('f')
    return np.asarray(Image.fromarray(grid).resize((N, N), Image.Resampling.BICUBIC))


def paint(base, gain=1):
    shade = .95 + .09*noise(7) + .06*noise(38) + .05*noise(190) + .045*noise(N)
    return Image.fromarray(np.clip(base * (shade*gain)[:, :, None], 0, 255).astype('uint8'))


def save(im, name):
    im.save(root / 'Textures' / (name + '.png'))


def mix(mask, a, b):
    return np.where(mask[:, :, None], a, b)


for i in range(3):
    edge = np.minimum(x, 1-x)
    dirt = noise(8) + .56*noise(29) + .35*noise(130)
    peel = dirt + 2*np.exp(-edge*20) + 2.6*y**10 + .18*noise(N)
    stain = np.maximum(0, noise(76, 5)+noise(13, 4)-1.3)
    base = mix(y > .47 + noise(38)*.002, [86, 128, 110], [218, 207, 169])
    base = mix(peel > 1.83, [178, 166, 135], base)
    base = mix(peel > 2.06, [120, 116, 104], base)
    im = paint(base, np.clip(1-.52*y**7-.31*np.exp(-edge*18)-.16*stain-.25*(dirt < -2), .24, 1))
    d = ImageDraw.Draw(im, 'RGBA')
    if i:
        for j in range(8+i*4):
            a, b = 70+j%5*43, 165+j//5*32
            for k in range(4):
                d.line((a+k*8,b,a+k*8-3,b+rng.integers(18,28)),(42,35,26,180),2)
            d.line((a-6,b+20,a+31,b+4),(56,41,28,173),2)
        d.line([(330,256),(348,222),(372,263),(324,239),(376,236),(330,256)],(34,38,32,170),3)
        for j in range(260):
            a,b = rng.normal(408,11),rng.normal(311,10)
            d.ellipse((a,b,a+4,b+4),(43,32,18,52))
        for j in range(5):
            for k in range(7):
                a=390+j*8+rng.normal()
                d.line((a,302,a+j*3-6,268+abs(j-2)*6),(41,29,22,28),3)
    save(im, ['Paint','Marks','Graffiti'][i])

joints = (np.minimum(x% .5,y% .5)<.007)
tide = noise(6)+.15*noise(33)
save(paint([145,141,125], 1-.58*joints-.23*(tide<-.6)-.2*(abs(tide+.6)<.07)), 'Concrete')
save(paint(mix(noise(15)+.6*noise(73)>.45,[154,69,35],[77,84,78]), .84+.14*noise(80,6)), 'Rust')
save(paint(mix(noise(15,5)+noise(72,7)>.98,[176,144,73],[173,180,172])), 'Steel')
save(paint([155,144,101],1-.2*(noise(15)>.6)), 'Canvas')
save(paint([101,82,31],1+.18*noise(9,132)), 'Waste')
im = paint([90,81,69])
d = ImageDraw.Draw(im)
for _ in range(6500):
    a,b = rng.integers(0,N,2)
    r = rng.integers(2,9)
    c = int(rng.integers(52,178))
    d.polygon([(a-r,b),(a,b-r),(a+r,b-2),(a+r//2,b+r)], (c,c-5,c-14), (47,44,43))
    d.line((a-r,b,a,b-r,a+r,b-2),(c+31,c+20,c+14))
save(im, 'Gravel')
# Faded travel print with a torn lower corner and tape.
im = paint([227,212,156])
d = ImageDraw.Draw(im)
d.rectangle((23,26,489,421),'#457579')
d.ellipse((260,52,439,231),'#eca553')
for k,c in enumerate(['#a05339','#754235','#263b38']):
    d.polygon([(24,420),(24,114+k*75),(90,66+k*89),(262,238+k*55),
               (404,154+k*60),(489,262+k*39),(489,420)],c)
d.polygon([(75,420),(279,358),(230,335),(333,317),(253,336),(337,360),(224,420)],'#ddb567')
d.text((67,428),'F A R   A W A Y',font=ImageFont.load_default(size=48),fill='#583c28')
d.polygon([(444,512),(512,453),(512,512)],'#947456')
save(Image.blend(im,paint([114,95,63]),.29),'Print')
for i,name in enumerate(('Swift','Balanced','Tall')):
    wear = np.exp(-((y-.73)/.052)**2) + (abs(x%.5-.25)>.14)*np.exp(-((y-.55)/.065)**2)
    cloth = paint([225-6*i,91-4*i,29],1+.27*wear-.17*(noise(28)>1)-.24*y**6)
    d = ImageDraw.Draw(cloth)
    for u in (0,256):
        for a in (u+45,u+210):
            d.line((a,0,a,511),'#89401d',2)
        d.line((u,276,u+255,276),'#723519',6)
    d.line((128,0,128,272),'#512f24',4)
    d.line((131,0,131,272),'#e89c55',2)
    d.rectangle((141,178,188,198),'#ebd6a2','#613923',2)
    cloth.save(root / 'Uniform' / (name+'.png'))
