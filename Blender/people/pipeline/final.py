"""One picture for the report: people line-up, walking people, traffic at a junction, getting into a car."""
from PIL import Image, ImageDraw, ImageFont
S='/mnt/user-data/uploads/gta_uz/.work/life/shots/'; W=2400
font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',26)
def label(im,t):
    d=ImageDraw.Draw(im); w=d.textlength(t,font=font); d.rectangle((0,0,w+28,44),fill=(20,24,30)); d.text((14,7),t,font=font,fill=(255,255,255)); return im
def load(n): return Image.open(S+n+'.png').convert('RGB')
def cells(n,cw,ch,pick,size):
    im=load(n); c=im.width//cw; out=Image.new('RGB',(size[0]*len(pick),size[1]))
    for i,k in enumerate(pick): out.paste(im.crop((k%c*cw,k//c*ch,k%c*cw+cw,k//c*ch+ch)).resize(size,Image.LANCZOS),(i*size[0],0))
    return out
rows=[label(load('people_front').crop((200,150,2400,560)).resize((W,447),Image.LANCZOS),'People of the city (left: the heroes Aziza and Bolta)')]
a=load('walk_bolta'); b=load('walk_aziza'); rows.append(label(Image.fromarray(__import__('numpy').hstack([__import__('numpy').asarray(a.crop((0,0,1200,320))),__import__('numpy').asarray(b.crop((0,0,1200,320)))])),'Walking (ten moments of a step)'))
j=load('junction'); rows.append(label(j.crop((0,0,2400,640)),'Traffic and people at a junction with lights'))
rows.append(label(cells('evict_1',400,300,[6,8,12,14,17,20],(400,300)),'Aziza takes a car: opens the door, the driver gets out, she gets in'))
rows.append(label(cells('enter_0',400,300,[2,5,7,9,12,16],(400,300)),'Bolta gets into his own car'))
H=sum(r.height for r in rows)+8*(len(rows)-1); im=Image.new('RGB',(W,H),(20,24,30)); y=0
for r in rows: im.paste(r,(0,y)); y+=r.height+8
im.save('/home/claude/work/life/final.jpg',quality=88); print(im.size)
