# Optional regeneration of bundled illustrations and icon. Requires Pillow.
from PIL import Image,ImageDraw,ImageFilter,ImageOps
from math import sin,cos,pi
from pathlib import Path
base=Path(__file__).resolve().parent
def color(a,b,x):
    x=max(0,min(1,x))
    return tuple(round(i+(j-i)*x) for i,j in zip(bytes.fromhex(a),bytes.fromhex(b)))
def gradient(w,h,a,b,vertical=True):
    im=Image.new("RGB",(1,h) if vertical else (w,1))
    im.putdata([color(a,b,i/((h if vertical else w)-1)) for i in range(h if vertical else w)])
    return im.resize((w,h)).convert("RGBA")
n=512
mask=Image.new('L',(n,n))
ImageDraw.Draw(mask).rounded_rectangle([0,0,n-1,n-1],126,255)
im=gradient(n,n,'45a8ff','1954ed');im.putalpha(mask)
d=ImageDraw.Draw(im)
d.polygon([(238,85),(72,326),(238,298)],'#b4ebff')
d.polygon([(273,83),(273,293),(429,267)],'white')
d.polygon([(72,357),(434,300),(353,392),(139,421)],'white')
im.resize((144,144),Image.Resampling.LANCZOS).save(base/'logo.png')
im.save(base/'app.ico',sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
S=4
w,h=660*S,224*S
im=gradient(w,h,'c4ddff','e6f7ff')
def pts(l):return [(round(x*S),round(y*S)) for x,y in l]
def polygon(p,a,b=None,vert=True):
    global im
    m=Image.new("L",im.size)
    ImageDraw.Draw(m).polygon(pts(p),255)
    if b:
        box=m.getbbox()
        fill=gradient(box[2]-box[0],box[3]-box[1],a,b,vert)
        im.paste(fill,box,m.crop(box))
    else:ImageDraw.Draw(im).polygon(pts(p),'#'+a)
def oval(x,y,rx,ry,co):
    ImageDraw.Draw(im).ellipse(pts([(x-rx,y-ry),(x+rx,y+ry)]),co)
def wave(y,amp,period,phase,a,b,ramp=0):
    polygon([(x,y+sin(x/period+phase)*amp+ramp*x) for x in range(0,663)]+[(662,250),(0,250)],a,b)
def star(x,y,r):
    polygon([(x-r,y),(x-0.22*r,y-0.22*r),(x,y-r*1.3),(x+0.22*r,y-0.22*r),(x+r,y),(x+0.22*r,y+0.22*r),(x,y+r*1.3),(x-0.22*r,y+0.22*r)],'ffffff')
oval(466,120,92,92,'#eff9ff')
oval(466,120,80,80,'#ffffff')
for x,y,r in [(266,85,0.8),(582,51,0.56),(542,82,0.84),(176,114,0.45)]:
    for ox,oy,rad in [(0,5,10),(14,1,16),(34,6,11),(45,10,6)]:
        oval(x+ox*r,y+oy*r,rad*r,rad*r,'#f4faff')
    polygon([(x-8*r,y+10*r),(x+50*r,y+10*r),(x+50*r,y+15*r),(x-8*r,y+15*r)],'f4faff')
for x,y,r in [(351,43,6),(306,124,5),(546,27,4),(602,109,7),(253,57,4),(390,81,3)]:star(x,y,r)
polygon([(0,143),(170,140),(236,115),(272,133),(340,110),(395,135),(500,143),(570,120),(605,137),(660,99),(660,240),(0,240)],'b8d9ff','e5f7ff')
wave(146,9,47,0.8,'9bcfff','def6ff')
wave(171,15,76,-2,'74b3ff','d4efff',-0.012)
wave(185,9,47,0.4,'5998fd','a1eaff')
oval(443,191,108,5,'#72b2ff')
for x,y,r in [(341,168,12),(537,182,20),(579,158,9),(495,197,25),(290,188,17)]:oval(x,y,r,1,'#c8e9ff')
# Folded sailboat
polygon([(440,38),(440,143),(339,156)],'73baff','2264f6',False)
polygon([(440,38),(407,147),(440,143)],'184dcd','1a75ff')
polygon([(451,29),(451,141),(549,127)],'84cfff','206afc')
polygon([(451,29),(484,136),(549,127)],'45a7ff','195bea')
polygon([(451,29),(451,141),(484,136)],'ccedff','5bbcff')
polygon([(330,168),(566,136),(503,182),(396,193)],'ffffff','def0ff')
polygon([(330,168),(396,193),(431,173)],'a9dcff','71adff')
polygon([(431,173),(566,136),(503,182),(396,193)],'ffffff','cdeaff')
polygon([(389,45),(439,32),(439,56)],'ffbe67','ff8644')
wave(208,11,75,0.9,'6ed8fd','5aa1ff',-0.015)
wave(227,17,61,-1.75,'488cff','3567f5',-0.028)
mask=Image.new("L",(w,1));mask.putdata([int(255*min(1,(x/w/0.55)**1.85)) for x in range(w)])
im.putalpha(mask.resize(im.size))
im.resize((1650,560),Image.Resampling.LANCZOS).save(base/'sea.png',optimize=True)

