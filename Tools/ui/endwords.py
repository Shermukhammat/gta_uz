"""The big words of the end of a life: letters are windows, behind them the sun of the logo goes down over Tashkent.
"TAMOM" (the player went down): the O is a round window, the sun in it is its hole. "QO‘LGA OLINDINGIZ" (caught): Q and O are the two lamps of a
police car. One picture per word for the shader UZ/EndWord: red = window, green = frame, blue = what stands in front (towers, trees, houses),
alpha = hills (TAMOM) or lit windows (QO‘LGA OLINDINGIZ).
endwords.py <folder>     needs shapely and numpy, Pillow"""
import sys,math,numpy as np
from PIL import Image,ImageDraw
from shapely.geometry import Polygon,LineString,Point,box
from shapely.ops import unary_union
from shapely import affinity
H=300.; T=118.; B=84.                      # height, upright and level strokes
def poly(*p): return Polygon(p)
def ell(cx,cy,rx,ry): return affinity.scale(Point(cx,cy).buffer(1,quad_segs=64),rx,ry)
def stroke(pts,w): return LineString(pts).buffer(w/2,cap_style='flat',join_style='round',quad_segs=32)
def rnd(cx,cy,rx,ry,a,b,n=40): return [(cx+rx*math.cos(math.radians(a+(b-a)*i/n)),cy+ry*math.sin(math.radians(a+(b-a)*i/n))) for i in range(n+1)]
def slab(w,rx,ry,l=0,r=0):                 # rounded box with corner radii rx, ry; l, r = 1: that side is square
    c=box(rx if not l else 0,0,w-rx if not r else w,H).union(box(0,ry if not l else 0,w,H-ry if not l else H)) if not(l or r) else None
    return c
LET={}
def letter(ch,w):
    def deco(f): LET[ch]=(w,f()); return f
    return deco
@letter('T',306)
def _(): return box(0,0,306,B).union(box(94,0,94+T,H))
@letter('A',356)
def _(): return poly((112,0),(244,0),(356,H),(228,H),(212,250),(144,250),(128,H),(0,H)).difference(poly((178,98),(207,180),(149,180)))
@letter('M',396)
def _(): return poly((0,0),(132,0),(198,128),(264,0),(396,0),(396,H),(396-T,H),(396-T,146),(214,262),(182,262),(T,146),(T,H),(0,H))
@letter('O',312)
def _(): return Point(156,150).buffer(156,quad_segs=96)
@letter('Q',326)
def _(): return Point(156,150).buffer(156,quad_segs=96).union(poly((196,214),(262,196),(334,H+8),(238,H+8)))
@letter('‘',78)
def _(): return poly((34,-4),(82,-4),(66,34),(78,34),(78,100),(8,100),(8,52))
@letter('L',256)
def _(): return box(0,0,T,H).union(box(0,H-B-4,256,H))
@letter('G',334)
def _():
    ring=ell(166,150,166,156).difference(ell(168,150,52,64)).difference(box(178,92,360,136))
    return ring.union(box(168,136,332,208)).union(ell(166,150,166,156).intersection(box(214,136,340,310))).union(box(250,136,332,196)).difference(ell(168,150,52,64).difference(box(168,136,334,320)))
@letter('U',324)
def _():
    o=box(0,0,324,150).union(ell(162,150,162,156)); i=box(T,-10,324-T,150).union(ell(162,150,162-T,156-B+6))
    return o.difference(i)
@letter('S',312)
def _():
    w=78; a,b=94.,206.
    p=rnd(156,a,112,a-w/2,-18,-90,20)+[(150,w/2)]+rnd(148,a,109,a-w/2,-90,-270,40)[1:]+[(164,150)]+rnd(164,b,109,H-w/2-b,-90,90,40)[1:]+[(156,H-w/2)]+rnd(154,b,114,H-w/2-b,90,162,20)
    return stroke(p,w)
@letter('H',324)
def _(): return box(0,0,T,H).union(box(324-T,0,324,H)).union(box(0,104,324,190))
@letter('D',328)
def _():
    o=box(0,0,150,H).union(ell(150,150,178,150).intersection(box(150,0,400,H))); i=box(T,B,156,H-B).union(ell(156,150,56,66).intersection(box(156,0,400,H)))
    return o.difference(i)
@letter('I',118)
def _(): return box(0,0,T,H)
@letter('N',336)
def _(): return box(0,0,T,H).union(box(336-T,0,336,H)).union(poly((0,0),(128,0),(336,H),(208,H)))
@letter('Z',300)
def _(): return box(6,0,294,B).union(box(0,H-B,300,H)).union(poly((166,B-1),(294,B-1),(134,H-B+1),(0,H-B+1)))
def word(s,x,y,gap=33,kern={}):
    out=[];pos={}
    for i,ch in enumerate(s):
        w,g=LET[ch]; x+=kern.get(s[max(0,i-1):i+1],0) if i else 0
        out.append(affinity.translate(g,x,y)); pos[i]=(x,w); x+=w+gap
    return unary_union(out),pos,x-gap
# ------------------------------------------------------------------ what stands behind the letters (y down, ground at g)
def tower(x,g,top,k=1.):                   # television tower of Tashkent
    h=g-top; u=lambda t:g-h*t
    return unary_union([poly((x-4*k,u(.55)),(x-2*k,u(1)),(x+2*k,u(1)),(x+4*k,u(.55))),box(x-11*k,u(.62),x+11*k,g),poly((x-34*k,u(.60)),(x+34*k,u(.60)),(x+24*k,u(.545)),(x-24*k,u(.545))),
        poly((x-25*k,u(.44)),(x+25*k,u(.44)),(x+18*k,u(.40)),(x-18*k,u(.40))),poly((x-62*k,g),(x-11*k,u(.37)),(x+11*k,u(.37)),(x+62*k,g),(x+44*k,g),(x,u(.33)),(x-44*k,g)),
        box(x-7*k,u(.72),x+7*k,u(.70)),box(x-6*k,u(.80),x+6*k,u(.785)),box(x-5*k,u(.88),x+5*k,u(.868))])
def minaret(x,g,h,k=1.):
    return unary_union([poly((x-26*k,g),(x-19*k,g-h*.72),(x+19*k,g-h*.72),(x+26*k,g)),box(x-28*k,g-h*.76,x+28*k,g-h*.71),box(x-16*k,g-h*.86,x+16*k,g-h*.74),
        Polygon([(x-20*k,g-h*.85),(x-19*k,g-h*.90),(x-8*k,g-h*.95),(x,g-h),(x+8*k,g-h*.95),(x+19*k,g-h*.90),(x+20*k,g-h*.85)])])
def dome(x,g,rx,ry): return ell(x,g,rx,ry).intersection(box(x-rx,g-ry-2,x+rx,g)).union(box(x-rx-7,g-5,x+rx+7,g+12))
def poplar(x,g,h,w): return Polygon([(x+w*math.sin(math.pi*t)**.8*(1-.45*t)*.62,g-h*.1-h*.9*t) for t in np.linspace(0,1,24)]+[(x-w*math.sin(math.pi*t)**.8*(1-.45*t)*.62,g-h*.1-h*.9*t) for t in np.linspace(1,0,24)]).union(box(x-3,g-h*.12,x+3,g))
def tree(x,g,r): return unary_union([Point(x,g-r*1.7).buffer(r),Point(x-r*.75,g-r*1.3).buffer(r*.7),Point(x+r*.8,g-r*1.25).buffer(r*.72),box(x-3,g-r*1.4,x+3,g)])
def car(x,g,k):
    p=[(6,-26),(4,-48),(24,-72),(78,-80),(112,-108),(150,-120),(232,-120),(270,-108),(308,-80),(372,-70),(394,-56),(398,-24),(388,-16),(12,-16)]
    return unary_union([Polygon(p),Point(84,-20).buffer(33),Point(318,-20).buffer(33)]).buffer(0) and affinity.translate(affinity.scale(unary_union([Polygon(p),Point(84,-26).buffer(33),Point(318,-26).buffer(33)]),k,k,origin=(0,0)),x,g+7*k)
def hills(pts,g): return Polygon(pts+[(pts[-1][0],g+400),(pts[0][0],g+400)])
SS=4
def raster(g,W,Hh,x0,y0,k):
    im=Image.new('L',(int(W*SS),int(Hh*SS)),0); d=ImageDraw.Draw(im); f=lambda r:[((x-x0)*k*SS,(y-y0)*k*SS) for x,y in r.coords]
    for p in (g.geoms if hasattr(g,'geoms') else [g]):
        if p.is_empty or p.geom_type!='Polygon': continue
        d.polygon(f(p.exterior),fill=255); [d.polygon(f(i),fill=0) for i in p.interiors]
    return np.asarray(im.resize((int(W),int(Hh)),Image.LANCZOS if False else Image.BOX))
FRAME=13.
def save(path,win,front,back,ext,px):
    x0,y0,x1,y1=win.buffer(FRAME+4).bounds; k=px/(x1-x0); W=px; Hh=int(math.ceil((y1-y0)*k/4)*4)
    frame=win.buffer(FRAME,join_style='round',quad_segs=16).difference(win.buffer(-2.5,join_style='mitre'))
    ch=[raster(g,W,Hh,x0,y0,k) for g in(win,frame,front,back)]
    Image.fromarray(np.dstack(ch).astype(np.uint8),'RGBA').save(path)
    return dict(box=[round(v,1) for v in(x0,y0,x1,y1)],size=[W,Hh],k=k)
def tamom():
    win,pos,end=word('TAMOM',0,0,kern={'TA':-44}); g=236.; o=pos[3][0]+156
    front=[tower(pos[0][0]+94+59,g,14,.92)]
    a=pos[1][0]; front+=[poplar(a+44,g+4,104,24),poplar(a+76,g+4,132,26),tree(a+300,g+4,24),poplar(a+328,g+4,92,22)]
    m=pos[2][0]; front+=[minaret(m+58,g,204,.95),dome(m+338,g,64,74),dome(m+198,g+3,50,30)]
    front+=[poplar(o-118,g+3,84,20),poplar(o-96,g+3,60,18),poplar(o+112,g+3,92,22),tree(o+84,g+3,15)]
    n=pos[4][0]; front+=[poly((n+10,g),(n+10,g-138),(n+58,g-116),(n+58,g)),box(n+62,g-74,n+112,g),box(n+68,g-86,n+72,g),poly((n+292,g),(n+292,g-104),(n+330,g-104),(n+330,g)),poly((n+334,g),(n+338,g-168),(n+352,g-190),(n+366,g-168),(n+370,g)),tree(n+196,g+3,22),poplar(n+236,g+3,70,18)]
    front.append(box(-60,g,end+60,g+400))
    back=hills([(-60,206),(40,178),(130,204),(250,150),(330,190),(420,160),(560,206),(700,176),(860,204),(980,150),(1090,196),(1180,206),(1330,204),(1470,168),(1560,196),(1690,142),(1790,186),(1900,170)],g)
    f=unary_union(front); d=[(m+338,64,74),(m+198,50,30)]; tiles=[]
    for x,rx,ry in d:
        whole=ell(x,g,rx,ry).intersection(box(x-rx,g-ry-2,x+rx,g-5))
        for i in range(3):
            y=g-5-ry*(.16+.27*i); r=rx*math.sqrt(max(0,1-((g-y)/ry)**2))*1.02; n0=9-2*i
            tiles.append(whole.intersection(stroke([(x-r+2*r*j/(2*n0),y+(6 if j%2 else -6)*(1-.2*i)) for j in range(2*n0+1)],5.5)))
        tiles.append(Point(x,g-ry-3).buffer(4))
    k=unary_union(tiles)
    return win,f.union(k),back.difference(f.buffer(.5)).union(k),dict(sun=(o,150.),ground=g,o=o,end=end)
def qolga():
    a,p,e1=word('QO‘LGA',0,0,kern={'O‘':-24,'‘L':-4,'GA':-12}); b,q,e2=word('OLINDINGIZ',0,0,gap=36,kern={'LI':-6}); k=.76                 # the longer word is smaller
    b=affinity.scale(b,k,k,origin=(0,0)); b=affinity.translate(b,0,346); q={i:(v[0]*k,v[1]*k) for i,v in q.items()}; e2*=k
    win=a.union(b); g=346+232.*k; rng=np.random.default_rng(5)
    front=[tower(q[1][0]+59*k,g,358,.74)]; lit=[]
    x=330.
    while x<max(e1,e2)+40:
        w=float(rng.choice([54,66,78,92])); h=float(rng.uniform(52,160)); front.append(box(x,g-h,x+w,g))
        for iy in range(int((h-16)//22)):
            for ix in range(int((w-12)//16)):
                if rng.random()<.42: lit.append(box(x+8+ix*16,g-h+12+iy*22,x+8+ix*16+8,g-h+12+iy*22+11))
        x+=w+float(rng.choice([0,0,10,22]))
    front.append(box(-60,g,max(e1,e2)+60,g+400))
    lit.append(box(-60,g+34,max(e1,e2)+60,g+37))
    return win,unary_union(front),unary_union(lit),dict(red=(p[0][0]+156,150.),blue=(p[1][0]+156,150.),ground=g)
if __name__=='__main__':
    out=sys.argv[1]
    for n,f,px in(('end_tamom',tamom,1536),('end_qolga',qolga,1536)):
        win,front,back,at=f(); r=save(f'{out}/{n}.png',win,front,back,None,px); x0,y0,x1,y1=r['box']
        uv=lambda p:(round((p[0]-x0)/(x1-x0),4),round(1-(p[1]-y0)/(y1-y0),4))
        print(n,r,{k:(uv(v) if isinstance(v,tuple) else v) for k,v in at.items()},'ground v',round(1-(at['ground']-y0)/(y1-y0),4),'radius O in u',round(156/(x1-x0),4))
