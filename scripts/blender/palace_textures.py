"""Bake Palace material maps from supplied pattern boards and a repeatable stone pattern.

python scripts/blender/palace_textures.py <reference-directory>
"""
from pathlib import Path
from random import Random
import sys
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[2]
out = root / "Assets/Art/Palace/Textures"
out.mkdir(parents=True, exist_ok=True)
source = Path(sys.argv[1])
rugs, tiles, walls = (Image.open(source / x).convert("RGB") for x in ("地毯.png", "地砖.png", "墙面.png"))


def crop(board, name, region, size=(512, 512)):
    w, h = board.size
    x0, y0, x1, y1 = region
    box = round(x0*w/1448), round(y0*h/1086), round(x1*w/1448), round(y1*h/1086)
    board.crop(box).resize(size, Image.Resampling.LANCZOS).save(out / (name + ".png"), optimize=True)


for name, bounds in {
    "HeraldicRug": (48,149,402,533), "FloralRug": (434,150,738,532),
    "BedRug": (770,149,1076,531), "DiningRug": (1110,149,1398,532),
    "Runner": (86,611,267,933), "SalonRug": (685,612,1099,934),
    "BathRug": (1136,622,1394,930),
}.items():
    crop(rugs, name, bounds)
crop(tiles, "EntryMedallion", (752,599,1048,895))
crop(walls, "RoseBrocade", (402,188,703,492))
crop(walls, "SageBrocade", (49,608,352,914))
crop(walls, "GardenPanel", (742,181,1060,499))
crop(walls, "CeilingFrieze", (1093,607,1403,755), (512, 256))

# These four maps use an exact repeating pixel grid. The supplied board
# establishes the stone/tile palettes and the layout of the joints.
palettes = {
    "Marble": ((228,209,177),(168,141,115)),
    "PorcelainTile": ((191,204,201),(88,126,142)),
    "ServantTile": ((188,160,132),(159,130,105)),
    "Parquet": ((141,100,67),(106,68,46)),
}
rng = Random(3481)
noise = Image.new("L", (20,20))
noise.putdata([rng.randrange(40,218) for _ in range(400)])
field = noise.resize((512,512),Image.Resampling.BICUBIC).load()
for name,(light,dark) in palettes.items():
    im = Image.new("RGB",(512,512))
    px = im.load()
    for y in range(512):
        for x in range(512):
            u,v = x%256,y%256
            alternating = ((x//256+y//256)%2)==0
            color = light if alternating else dark
            grout = u<2 or v<2 or u>253 or v>253
            grain = (field[x,y]-126)*.20+rng.uniform(-4,4)
            if name=="Marble":
                vein = (x-y+field[x,y]*.6)%109
                grain -= max(0,4-min(vein,109-vein))*5
            if name=="Parquet":
                grain += (u if alternating else v)%13-6
            px[x,y] = tuple(max(0,min(255,int(c+grain-(18 if grout else 0)))) for c in color)
    if name=="PorcelainTile":
        draw = ImageDraw.Draw(im)
        for x in (128,384):
            for y in (128,384):
                for dx,dy in ((0,-38),(38,0),(0,38),(-38,0)):
                    draw.ellipse((x+dx-19,y+dy-19,x+dx+19,y+dy+19),fill=(212,220,204),outline=(141,122,82),width=3)
                draw.ellipse((x-20,y-20,x+20,y+20),fill=(128,153,160),outline=(219,193,136),width=3)
    im.save(out / (name+".png"),optimize=True)
print("PALACE_TEXTURES_OK",len(list(out.glob("*.png"))))
