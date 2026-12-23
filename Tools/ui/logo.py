"""UZ Drive logo set and the badges of the two invented car makes. Flat shapes, two colours, all letters are our own.
The mark: U and Z drawn as one line of the same width, like a race track. Under it DRIVE, spread to the same slant.
Run it: writes out/ (logo, app icon, badges). atlas.py takes the mark for the steering wheel."""
import math, os
import cairocffi as C
from shapely.geometry import LineString, Polygon, box
from shapely.ops import unary_union
from shapely import affinity as A
P=math.pi; H=100.0; SLANT=12
INK=(.035,.043,.055); W=(1,1,1); ORANGE=(1.0,.36,.12); AMBER=(1.0,.72,.22); PALE=(.955,.96,.965)
TEAL=ORANGE; TEAL_D=(.45,.12,.03); TEAL_L=(1.0,.62,.36); SUN=ORANGE; SUN_L=AMBER; RED=(0.93,0.28,0.18)      # names atlas.py uses

# ------------------------------------------------------------------ small tools
def surf(w,h,bg=None):
    s=C.ImageSurface(C.FORMAT_ARGB32,w,h); c=C.Context(s)
    if bg: c.set_source_rgb(*bg); c.paint()
    return s,c
def lin(x0,y0,x1,y1,*st):
    g=C.LinearGradient(x0,y0,x1,y1)
    for t,col in st: g.add_color_stop_rgba(t,*(col if len(col)==4 else (*col,1)))
    return g
def rad(cx,cy,r,*st):
    g=C.RadialGradient(cx,cy,0,cx,cy,r)
    for t,col in st: g.add_color_stop_rgba(t,*(col if len(col)==4 else (*col,1)))
    return g
def star(c,cx,cy,R,rot=0.0,round_=0.0):                  # eight-point Uzbek star, for map symbols
    r=R*math.cos(P/4)/math.cos(P/8)
    for i in range(16):
        a=rot+P*i/8-P/2; q=R if i%2==0 else r; (c.move_to if i==0 else c.line_to)(cx+q*math.cos(a),cy+q*math.sin(a))
    c.close_path()
def slant(g,deg=SLANT): return A.affine_transform(g,[1,math.tan(math.radians(deg)),0,1,0,0])
def draw(c,g,x,y,k,col):
    """x, y = left end of the baseline on the picture, k = scale. Shapes are y up."""
    c.save(); c.translate(x,y); c.scale(k,-k); c.set_source_rgba(*col,*([1] if len(col)==3 else []))
    for p in getattr(g,'geoms',[g]):
        if p.is_empty or p.geom_type!='Polygon': continue
        for ring in (p.exterior,*p.interiors):
            q=list(ring.coords); c.move_to(*q[0]); [c.line_to(*a) for a in q[1:]]; c.close_path()
    c.set_fill_rule(C.FILL_RULE_EVEN_ODD); c.fill(); c.restore()
def center(c,g,cx,cy,k,col):
    b=g.bounds; draw(c,g,cx-k*(b[0]+b[2])/2,cy+k*(b[1]+b[3])/2,k,col)

# ------------------------------------------------------------------ the mark
def rounded_path(pts,rad_):
    out=[pts[0]]
    for i in range(1,len(pts)-1):
        a,b,c=pts[i-1],pts[i],pts[i+1]; r=rad_[i-1]
        if r<=0: out.append(b); continue
        u=(a[0]-b[0],a[1]-b[1]); v=(c[0]-b[0],c[1]-b[1]); lu,lv=math.hypot(*u),math.hypot(*v); u=(u[0]/lu,u[1]/lu); v=(v[0]/lv,v[1]/lv)
        ang=math.acos(max(-1,min(1,u[0]*v[0]+u[1]*v[1]))); d=r/math.tan(ang/2); h=r/math.sin(ang/2)
        bis=(u[0]+v[0],u[1]+v[1]); lb=math.hypot(*bis); cen=(b[0]+bis[0]/lb*h,b[1]+bis[1]/lb*h)
        a0=math.atan2(b[1]+u[1]*d-cen[1],b[0]+u[0]*d-cen[0]); a1=math.atan2(b[1]+v[1]*d-cen[1],b[0]+v[0]*d-cen[0]); da=(a1-a0+P)%(2*P)-P
        out+=[(cen[0]+r*math.cos(a0+da*k/32),cen[1]+r*math.sin(a0+da*k/32)) for k in range(33)]
    return out+[pts[-1]]
def ribbon(s,w1,zt,zb,gap,rU,rZ,top):
    m=s/2; zl=w1+m+gap+m*1.35
    pts=[(0,H+20),(0,m),(w1,m),(w1,H-m),(w1+zt,H-m),(zl,m),(zl+zb,m)]
    return LineString(rounded_path(pts,[rU,rU,top,rZ,rZ])).buffer(m,cap_style='flat',join_style='mitre',mitre_limit=8,quad_segs=24).intersection(box(-50,0,400,H))
SHARP=ribbon(23,58,96,74,11,22,0,0).intersection(box(-50,0,158,H))      # the logo
TRACK=ribbon(20,58,84,70,12,27,15,25)                                   # round version, kept as an alternative
MARK=SHARP
def mark(c,cx,cy,R,col): g=slant(MARK); b=g.bounds; center(c,g,cx,cy,2*R/(b[2]-b[0]),col)

# ------------------------------------------------------------------ letters
def arc(cx,cy,r,a0,a1,n=24): return [(cx+r*math.cos(math.radians(a0+(a1-a0)*i/n)),cy+r*math.sin(math.radians(a0+(a1-a0)*i/n))) for i in range(n+1)]
def rrect(x0,y0,x1,y1,tl=0,tr=0,br=0,bl=0):
    q=min(x1-x0,y1-y0)/2-.01; tl,tr,br,bl=(min(a,q) for a in (tl,tr,br,bl))
    return Polygon((arc(x1-tr,y1-tr,tr,0,90) if tr else [(x1,y1)])+(arc(x0+tl,y1-tl,tl,90,180) if tl else [(x0,y1)])+(arc(x0+bl,y0+bl,bl,180,270) if bl else [(x0,y0)])+(arc(x1-br,y0+br,br,270,360) if br else [(x1,y0)]))
def letters(v,h,R,r,w):
    """D R I V E. v = stem, h = bar, R / r = outer / inner corner, w = width"""
    def D(): X=82*w; return rrect(0,0,X,H,tr=R,br=R).difference(rrect(v,h,X-v,H-h,tr=r,br=r)),X
    def R_():
        X=80*w; m=36; bowl=rrect(0,m,X,H,tr=R*.9,br=R*.9).difference(rrect(v,m+h*.95,X-v,H-h,tr=r,br=r))
        return unary_union([bowl,box(0,0,v,H),Polygon([(X*.40,m+4),(X*.40+v*1.16,m+4),(X+2,0),(X+2-v*1.22,0)])]),X
    def V(): X=88*w; k=v*1.08; return Polygon([(0,H),(k,H),(X/2,v*1.02),(X-k,H),(X,H),(X/2+v*.62,0),(X/2-v*.62,0)]),X
    def E(): X=68*w; return unary_union([box(0,0,v,H),box(0,0,X,h),box(0,H-h,X,H),box(0,H/2-h*.47,X*.86,H/2+h*.47)]),X
    return {'D':D(),'R':R_(),'I':(box(0,0,v,H),v),'V':V(),'E':E()}
def stacked(c,x,y,k,col,col2):
    """UZ with DRIVE spread under it. x, y = upper left corner. Returns width and height."""
    g=slant(MARK); b=g.bounds; draw(c,g,x-b[0]*k,y+H*k,k,col)
    t=math.tan(math.radians(SLANT)); h=.285*H*k; yb=y+1.17*H*k+h; low=yb-y-H*k; f=letters(25,21,28,9,.92); q=h/H
    left=x+(-b[0]-4)*k-low*t; right=x+(MARK.intersection(box(-50,0,400,2)).bounds[2]-b[0])*k-low*t+h*t
    free=(right-left-t*H*q-sum(f[a][1] for a in 'DRIVE')*q)/4
    for a in 'DRIVE': draw(c,slant(f[a][0]),left,yb,q,col2); left+=f[a][1]*q+free
    return (b[2]-b[0])*k,yb-y
def one_line(c,x,y,k,col,col2,gap=17):
    """UZ DRIVE on one line. x, y = left end of the baseline. Returns the width."""
    b=slant(MARK).bounds; x-=b[0]*k; draw(c,slant(MARK),x,y,k,col); f=letters(24.5,22,32,10,1.0); q=MARK.bounds[2]+gap
    for i,a in enumerate('DRIVE'): draw(c,slant(A.translate(f[a][0],q,0)),x,y,k,col2); q+=f[a][1]+9+{'RI':2,'IV':-3,'VE':-3}.get('DRIVE'[i:i+2],0)
    return (q-9+math.tan(math.radians(SLANT))*H-b[0])*k

# ------------------------------------------------------------------ badges of the car makes
def tulpor(g=3.3):                                       # a T of two raised wings
    a=Polygon([(g,-66),(g,17),(17,36),(100,60),(85,31),(37,17),(25,3)]); return unary_union([a,A.scale(a,-1,1,origin=(0,0))])
def dev():                                               # a D with a cut stem
    return slant(rrect(-52,-60,64,60,tr=52,br=52).difference(rrect(-22,-34,34,34,tr=27,br=27)).difference(box(-30,-80,-22,80)))

def save(name,w,h,f,bg=None): s,c=surf(w,h,bg); f(c); s.write_to_png('out/'+name)
if __name__=='__main__':
    os.makedirs('out',exist_ok=True)
    save('logo_wide.png',1700,300,lambda c:one_line(c,20,290,2.8,W,W))
    save('logo_stacked.png',900,700,lambda c:stacked(c,110,40,4.0,W,ORANGE))
    save('icon_1024.png',1024,1024,lambda c:mark(c,512,512,384,W),ORANGE)
    save('icon_bg.png',1024,1024,lambda c:None,ORANGE); save('icon_fg.png',1024,1024,lambda c:mark(c,512,512,262,W))
    save('mark_white.png',512,512,lambda c:mark(c,256,256,240,W))
    save('badge_tulpor.png',512,512,lambda c:center(c,tulpor(),256,256,2.44,W)); save('badge_dev.png',512,512,lambda c:center(c,dev(),256,256,3.3,W))
