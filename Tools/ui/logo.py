"""UZ Drive logo set and the badges of the two invented car makes. Flat, one or two colours.
The mark: an eight-point Uzbek star outside, a steering wheel inside, and the wheel's lower spoke is a road to the horizon.
Font: Red Hat Display ExtraBold (OFL)."""
import cairocffi as C, math, os
P=math.pi; FONT='L2 red-hat-display 800-normal'
INK=(0.043,0.071,0.094); W=(1,1,1); TEAL=(.09,.72,.74)
TEAL_D=(0.02,0.30,0.38); TEAL_L=(0.35,0.90,0.88); SUN=(1.0,0.66,0.18); SUN_L=(1.0,0.84,0.45); RED=(0.93,0.28,0.18)      # used by atlas.py
def surf(w,h,bg=None):
    s=C.ImageSurface(C.FORMAT_ARGB32,w,h); c=C.Context(s)
    if bg: c.set_source_rgb(*bg); c.paint()
    return s,c
def star(c,cx,cy,R,rot=0.0,round_=0.0):
    r=R*math.cos(P/4)/math.cos(P/8); pts=[]
    for i in range(16):
        a=rot+P*i/8-P/2; q=R if i%2==0 else r; pts.append((cx+q*math.cos(a),cy+q*math.sin(a)))
    if not round_:
        for i,p in enumerate(pts): (c.move_to if i==0 else c.line_to)(*p)
        c.close_path(); return
    n=len(pts)
    for i in range(n):                                   # soften only the outer points
        p0,p,p1=pts[i-1],pts[i],pts[(i+1)%n]; k=round_*R if i%2==0 else 0
        def tow(a,b,d): L=math.dist(a,b); return (a[0]+(b[0]-a[0])*d/L,a[1]+(b[1]-a[1])*d/L)
        if k: s,e=tow(p,p0,k),tow(p,p1,k); (c.move_to if i==0 else c.line_to)(*s); c.curve_to(*p,*p,*e)
        else: (c.move_to if i==0 else c.line_to)(*p)
    c.close_path()
def group(f):
    def g(c,cx,cy,R,col,**k):
        c.push_group(); c.set_source_rgb(*col); f(c,cx,cy,R,**k); c.pop_group_to_source(); c.paint()
    return g
def cut(c): c.set_operator(C.OPERATOR_DEST_OUT)
def add(c): c.set_operator(C.OPERATOR_OVER)
def text(c,s,x,y,size,font,col,track=0.0,anchor='l'):
    c.select_font_face(font); c.set_font_size(size); c.set_source_rgb(*col)
    adv=[c.text_extents(ch)[4]+track*size for ch in s]; W=sum(adv)-track*size
    if anchor=='c': x-=W/2
    for ch,a in zip(s,adv): c.move_to(x,y); c.show_text(ch); x+=a
    return W
def lin(x0,y0,x1,y1,*st):
    g=C.LinearGradient(x0,y0,x1,y1)
    for t,col in st: g.add_color_stop_rgba(t,*(col if len(col)==4 else (*col,1)))
    return g
def rad(cx,cy,r,*st):
    g=C.RadialGradient(cx,cy,0,cx,cy,r)
    for t,col in st: g.add_color_stop_rgba(t,*(col if len(col)==4 else (*col,1)))
    return g
@group
def mark(c,cx,cy,R,hole=.625,bar=.15,y0=-.12,rt=.15,rb=.40,dash=True):
    """UZ Drive mark: eight-point star outside, steering wheel inside, its lower spoke is a road to the horizon."""
    star(c,cx,cy,R,round_=.045); c.fill(); cut(c); c.arc(cx,cy,hole*R,0,2*P); c.fill(); add(c)
    c.save(); c.arc(cx,cy,hole*R*1.02,0,2*P); c.clip()
    c.rectangle(cx-R,cy+(y0-bar/2)*R,2*R,bar*R); c.fill()
    yb=hole*1.1; c.move_to(cx-rt*R,cy+y0*R); c.line_to(cx+rt*R,cy+y0*R); c.line_to(cx+rb*R,cy+yb*R); c.line_to(cx-rb*R,cy+yb*R); c.close_path(); c.fill()
    c.restore()
    if dash:
        cut(c)
        for a,b in ((.075,.20),(.31,.50)):
            w=lambda y:(.020+.030*(y-y0)/.6)*R
            c.move_to(cx-w(a),cy+a*R); c.line_to(cx+w(a),cy+a*R); c.line_to(cx+w(b),cy+b*R); c.line_to(cx-w(b),cy+b*R); c.close_path(); c.fill()
        add(c)
def word(c,x,y,size,col,anchor='l'):
    """UZ DRIVE, letters spaced a little, word gap tighter than the font's own space."""
    c.select_font_face(FONT); c.set_font_size(size); t=.03*size; gap=.30*size
    adv=lambda s:sum(c.text_extents(ch)[4]+t for ch in s)-t
    L=adv('UZ')+gap+adv('DRIVE')
    if anchor=='c': x-=L/2
    c.set_source_rgb(*col)
    for w in ('UZ','DRIVE'):
        for ch in w: c.move_to(x,y); c.show_text(ch); x+=c.text_extents(ch)[4]+t
        x+=gap-t
    return L
@group
def dev(c,cx,cy,R):                                      # V with two horns: the giant ("dev")
    c.new_path(); c.set_line_width(.29*R); c.set_line_join(C.LINE_JOIN_MITER); c.set_line_cap(C.LINE_CAP_BUTT); c.set_miter_limit(20)
    c.move_to(cx-.74*R,cy-.98*R); c.curve_to(cx-1.10*R,cy-.52*R,cx-.98*R,cy-.16*R,cx-.52*R,cy-.16*R); c.line_to(cx,cy+.84*R); c.line_to(cx+.52*R,cy-.16*R); c.curve_to(cx+.98*R,cy-.16*R,cx+1.10*R,cy-.52*R,cx+.74*R,cy-.98*R); c.stroke()
@group
def chavandoz(c,cx,cy,R,op=.60):                         # horseshoe, open side up
    r=.78*R; w=.33*R; h=.20*R; y=cy+.06*R-r*math.cos(op)
    c.save(); c.rectangle(cx-2*R,y-h*.7,4*R,4*R); c.clip(); c.new_path(); c.set_line_width(w); c.arc(cx,cy+.06*R,r,-P/2+op*.62,1.5*P-op*.62); c.stroke(); c.restore()
    for s in (1,-1): x=cx+s*(r*math.sin(op)+.11*R); c.rectangle(x-.30*R,y-h*.75,.60*R,h); c.fill()
def save(name,w,h,f,bg=None):
    s,c=surf(w,h,bg); f(c); s.write_to_png('out/'+name)
def rounded(c,n,r): 
    c.new_sub_path(); c.arc(n-r,r,r,-P/2,0); c.arc(n-r,n-r,r,0,P/2); c.arc(r,n-r,r,P/2,P); c.arc(r,r,r,P,1.5*P); c.close_path()
if __name__=='__main__':
    os.makedirs('out',exist_ok=True)
    save('logo_wide.png',1700,384,lambda c:(mark(c,196,192,180,TEAL),word(c,440,192+92,256,W)))
    save('logo_wide_dark.png',1700,384,lambda c:(mark(c,196,192,180,TEAL),word(c,440,192+92,256,INK)))
    save('logo_stacked.png',1024,860,lambda c:(mark(c,512,316,300,TEAL),word(c,512,806,196,W,'c')))
    save('mark_white.png',512,512,lambda c:mark(c,256,256,250,W)); save('mark_teal.png',512,512,lambda c:mark(c,256,256,250,TEAL))
    save('icon_1024.png',1024,1024,lambda c:mark(c,512,512,356,W),TEAL)
    save('icon_bg.png',1024,1024,lambda c:None,TEAL); save('icon_fg.png',1024,1024,lambda c:mark(c,512,512,272,W))
    save('badge_dev.png',512,512,lambda c:dev(c,256,262,212,W)); save('badge_chavandoz.png',512,512,lambda c:chavandoz(c,256,256,236,W))
    # presentation sheet
    s,c=surf(2000,1240,INK)
    mark(c,360,290,200,TEAL); word(c,640,290+90,250,W)
    c.set_source_rgb(*W); c.rectangle(0,580,2000,300); c.fill(); mark(c,250,730,100,TEAL); word(c,390,730+44,122,INK)
    for i,(bg,fg) in enumerate(((TEAL,W),(INK,TEAL),(W,TEAL))):
        c.save(); c.translate(1180+i*240,630); rounded(c,200,46); c.set_source_rgb(*bg); c.fill_preserve(); c.set_source_rgb(.80,.84,.86); c.set_line_width(2); c.stroke(); mark(c,100,100,70,fg); c.restore()
    for i,(m,n) in enumerate(((dev,'DEV'),(chavandoz,'CHAVANDOZ'))):
        x=330+i*700; m(c,x,1060,86,(.90,.92,.93)); text(c,n,x+150,1060+26,74,'L2 red-hat-display 800-normal',(.90,.92,.93),.12)
    s.write_to_png('out/UZ_Drive_logo.png')
