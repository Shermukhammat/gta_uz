"""Pictures of the map from above: python3 look.py out.jpg x y metres [pixels]"""
import numpy as np,shapely
from PIL import Image,ImageDraw
COL=dict(land=(196,190,170),walk=(176,172,166),median=(120,160,90),asphalt=(74,76,80),wall=(128,112,112),deck=(112,112,138),trench=(90,70,110),roof=(150,140,160),low=(70,60,90),house=(206,170,140),water=(110,160,210))
def draw(out,x,y,size,area,lanes=(),js=(),houses=None,px=1600,names=True,lane=True):
    S=2; W=px*S; k=W/size; im=Image.new('RGB',(W,W),COL['land']); d=ImageDraw.Draw(im); f=lambda p:[((a-x)*k+W/2,W/2-(b-y)*k) for a,b in np.asarray(p)[:,:2]]
    box=shapely.box(x-size/2,y-size/2,x+size/2,y+size/2)
    def poly(g,c,hole=None):
        for q in shapely.get_parts(shapely.intersection(g,box)):
            if q.geom_type!='Polygon' or q.area<.01: continue
            m=Image.new('1',(W,W)); e=ImageDraw.Draw(m); e.polygon(f(q.exterior.coords),fill=1)
            for r in q.interiors: e.polygon(f(r.coords),fill=0)
            im.paste(c,mask=m)
    for n in ('water','walk','median','asphalt'): 
        if n in area: poly(area[n],COL[n])
    for s in area['strips']:
        if s.t=='roof' and s.poly.intersects(box): d.line(f(s.poly.exterior.coords),fill=(255,60,255),width=5)
    if houses is not None:
        for h in houses: d.polygon(f(h.exterior.coords),fill=COL['house'],outline=(140,110,90))
    for s in sorted(area['strips'],key=lambda s:('roof','trench','wall','deck').index(s.t)): 
        if s.t!='roof' and s.poly.intersects(box): d.polygon(f(s.poly.exterior.coords),fill=COL[s.t],outline=(20,20,20))
    c={0:(255,255,255),1:(255,210,60),2:(90,220,120),3:(255,90,200)}
    if lane:
        for l in lanes:
            p=l['p']
            if p[:,0].max()<x-size/2 or p[:,0].min()>x+size/2 or p[:,1].max()<y-size/2 or p[:,1].min()>y+size/2: continue
            d.line(f(p),fill=c[l['turn']] if l['junction']>=0 else (150,200,255),width=max(1,int(.25*k)))
    for j in js:
        if j.signal and abs(j.p[0]-x)<size/2 and abs(j.p[1]-y)<size/2: q=f([j.p])[0]; d.ellipse([q[0]-8,q[1]-8,q[0]+8,q[1]+8],fill=(255,40,40))
    im.resize((px,px),Image.LANCZOS).save(out,quality=88)
