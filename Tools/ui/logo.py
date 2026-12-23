"""UZ Drive logo, app icon and splash. Own artwork: an eight-point girih star (Uzbek tile pattern) with a road running
through it to the mountains, plus a slanted wordmark."""
import cairocffi as C, math
FONT='Barlow Condensed'
TEAL=(0.05,0.62,0.66); TEAL_D=(0.02,0.30,0.38); TEAL_L=(0.35,0.90,0.88); SUN=(1.0,0.66,0.18); SUN_L=(1.0,0.84,0.45); RED=(0.93,0.28,0.18); INK=(0.035,0.06,0.10); CREAM=(1.0,0.97,0.90)
def star(c,cx,cy,r,rot=0.0,k=None,n=8):
    k=k or math.cos(math.pi/4)/math.cos(math.pi/8)          # two overlapping squares
    for i in range(n*2):
        a=rot+math.pi*i/n-math.pi/2; q=r if i%2==0 else r*k; p=(cx+q*math.cos(a),cy+q*math.sin(a)); (c.move_to if i==0 else c.line_to)(*p)
    c.close_path()
def lin(x0,y0,x1,y1,*st):
    g=C.LinearGradient(x0,y0,x1,y1)
    for t,col in st: g.add_color_stop_rgba(t,*(col if len(col)==4 else (*col,1)))
    return g
def rad(cx,cy,r,*st):
    g=C.RadialGradient(cx,cy,0,cx,cy,r)
    for t,col in st: g.add_color_stop_rgba(t,*(col if len(col)==4 else (*col,1)))
    return g
def emblem(c,cx,cy,R,frame=True):
    c.save()
    if frame:
        star(c,cx,cy,R); c.set_source(lin(cx-R,cy-R,cx+R,cy+R,(0,SUN_L),(.5,SUN),(1,(.78,.36,.08)))); c.fill()
        star(c,cx,cy,R*.955); c.set_source_rgb(*INK); c.fill()
        star(c,cx,cy,R*.925); c.set_source(lin(cx-R,cy-R,cx+R,cy+R,(0,TEAL_L),(.45,TEAL),(1,TEAL_D))); c.fill()
        star(c,cx,cy,R*.80); c.set_source_rgb(*INK); c.fill()
    r=R*.775; star(c,cx,cy,r); c.clip()
    # sky and sun
    c.rectangle(cx-r,cy-r,2*r,2*r); c.set_source(lin(cx,cy-r,cx,cy+r*.12,(0,(.07,.26,.44)),(.45,(.16,.55,.64)),(.8,(.98,.72,.40)),(1,(1.0,.86,.56)))); c.fill()
    sx,sy=cx+r*.02,cy-r*.10
    c.arc(sx,sy,r*.62,0,6.3); c.set_source(rad(sx,sy,r*.62,(0,(1,.92,.66,.85)),(.45,(1,.80,.42,.35)),(1,(1,.7,.3,0)))); c.fill()
    c.arc(sx,sy,r*.235,0,6.3); c.set_source(rad(sx,sy,r*.235,(0,(1,.99,.90)),(1,(1,.86,.48)))); c.fill()
    # mountains
    hz=cy+r*.16
    def ridge(pts,col0,col1):
        c.move_to(cx-r*1.05,hz+r*.05)
        for x,y in pts: c.line_to(cx+x*r,hz-y*r)
        c.line_to(cx+r*1.05,hz+r*.05); c.close_path(); c.set_source(lin(cx,hz-r*.42,cx,hz,(0,col0),(1,col1))); c.fill()
    far=[(-1.05,.10),(-.80,.24),(-.66,.17),(-.46,.36),(-.33,.24),(-.18,.31),(-.02,.16),(.14,.28),(.30,.20),(.48,.39),(.62,.24),(.80,.30),(1.05,.10)]
    ridge(far,(.33,.47,.62),(.66,.62,.62))
    for px,py,w in ((-.46,.36,.085),(.48,.39,.09),(-.80,.24,.05),(.80,.30,.055),(-.18,.31,.05),(.14,.28,.045)):      # snow
        X,Y=cx+px*r,hz-py*r; c.move_to(X,Y); c.line_to(X+w*r,Y+w*1.05*r); c.line_to(X+w*.45*r,Y+w*.78*r); c.line_to(X+w*.12*r,Y+w*1.2*r); c.line_to(X-w*.35*r,Y+w*.8*r); c.line_to(X-w*.95*r,Y+w*1.1*r); c.close_path(); c.set_source_rgba(1,.98,.95,.92); c.fill()
    near=[(-1.05,.05),(-.7,.10),(-.5,.06),(-.25,.09),(0,.03),(.25,.08),(.55,.05),(.8,.11),(1.05,.05)]
    ridge(near,(.12,.30,.36),(.08,.22,.27))
    # ground and road
    c.rectangle(cx-r,hz,2*r,r*1.2); c.set_source(lin(cx,hz,cx,cy+r,(0,(.10,.30,.31)),(.35,(.06,.20,.23)),(1,(.03,.10,.13)))); c.fill()
    vx,vy=cx+r*.02,hz
    c.move_to(vx-r*.018,vy); c.line_to(vx+r*.018,vy); c.line_to(cx+r*.64,cy+r*1.02); c.line_to(cx-r*.60,cy+r*1.02); c.close_path(); c.set_source(lin(cx,hz,cx,cy+r,(0,(.34,.35,.38)),(.3,(.17,.18,.21)),(1,(.09,.095,.115)))); c.fill()
    for s in (-1,1):                                         # edge lines
        c.move_to(vx+s*r*.015,vy); c.line_to(vx+s*r*.018,vy); c.line_to(cx+s*r*.585+r*.02,cy+r*1.02); c.line_to(cx+s*r*.535+r*.02,cy+r*1.02); c.close_path(); c.set_source_rgba(1,.97,.9,.92); c.fill()
    z=1.0; H=cy+r*1.02-vy
    for k in range(9):                                       # dashes in perspective
        t0=1/(1+k*.55+.0); t1=1/(1+k*.55+.27); y0,y1=vy+H*t0**1.55,vy+H*t1**1.55; w0,w1=r*.040*t0**1.5,r*.040*t1**1.5
        c.move_to(cx-w0+r*.02,y0); c.line_to(cx+w0+r*.02,y0); c.line_to(cx+w1+r*.02,y1); c.line_to(cx-w1+r*.02,y1); c.close_path(); c.set_source_rgba(*SUN_L,1); c.fill()
    c.restore()
def text_path(c,s,size,weight=C.FONT_WEIGHT_NORMAL,fam='Barlow Condensed Black'):
    c.select_font_face(fam,C.FONT_SLANT_ITALIC,weight); c.set_font_size(size); return c.text_extents(s)
def wordmark(c,x,y,h,centre=True,dark=True):
    """UZ DRIVE, x = centre, y = baseline, h = cap height"""
    size=h/.70; gap=h*.30
    e1=text_path(c,'UZ',size); e2=text_path(c,'DRIVE',size); W=e1[4]+gap+e2[4]; x0=x-W/2 if centre else x
    c.save()
    def run(dx,dy,src,stroke=None):
        cx=x0+dx
        for s,e in (('UZ',e1),('DRIVE',e2)):
            text_path(c,s,size); c.move_to(cx,y+dy); c.text_path(s); cx+=e[4]+gap
        if stroke: c.set_line_width(stroke); c.set_line_join(C.LINE_JOIN_ROUND)
        src(); (c.stroke if stroke else c.fill)()
    run(h*.035,h*.055,lambda:c.set_source_rgba(0,0,0,.45),h*.16)
    run(0,0,lambda:c.set_source_rgb(*INK),h*.15)
    text_path(c,'UZ',size); c.move_to(x0,y); c.text_path('UZ'); c.set_source(lin(0,y-h,0,y,(0,TEAL_L),(.5,(.10,.72,.74)),(1,(.03,.46,.54)))); c.fill()
    text_path(c,'DRIVE',size); c.move_to(x0+e1[4]+gap,y); c.text_path('DRIVE'); c.set_source(lin(0,y-h,0,y,(0,(1,1,1)),(.52,(.93,.95,.97)),(.53,(.80,.84,.88)),(1,(.97,.98,1)))); c.fill()
    # speed cuts through the letters
    c.restore(); return W
def surf(w,h): s=C.ImageSurface(C.FORMAT_ARGB32,w,h); return s,C.Context(s)
def underline(c,x,y,W,h):
    c.move_to(x-W/2-h*.1,y+h*.25); c.line_to(x+W/2+h*.05,y+h*.25); c.line_to(x+W/2-h*.0,y+h*.34); c.line_to(x-W/2-h*.14,y+h*.34); c.close_path(); c.set_source(lin(x-W/2,0,x+W/2,0,(0,SUN),(.75,RED),(1,(RED[0],RED[1],RED[2],0)))); c.fill()
if __name__=='__main__':
    # horizontal logo
    s,c=surf(1800,560); emblem(c,300,280,262); h=215; W=wordmark(c,1130,385,h); underline(c,1130,385,W,h); s.write_to_png('out/logo_wide.png')
    # stacked logo
    s,c=surf(1100,1000); emblem(c,550,360,345); h=170; W=wordmark(c,550,905,h); underline(c,550,905,W,h*.9); s.write_to_png('out/logo_stacked.png')
    # icon: full-bleed background + emblem (Android adaptive: foreground and background layers)
    def bg(c,n):
        c.rectangle(0,0,n,n); c.set_source(rad(n*.5,n*.42,n*.78,(0,(.06,.42,.49)),(.6,(.03,.22,.30)),(1,(.015,.09,.14)))); c.fill()
        c.save(); c.set_line_width(n*.0045)                   # faint girih lattice
        st=n/5
        for i in range(-1,7):
            for j in range(-1,7): star(c,i*st,j*st,st*.52); c.set_source_rgba(.55,.95,.95,.10); c.stroke()
        c.restore()
    s,c=surf(1024,1024); bg(c,1024); emblem(c,512,512,440); s.write_to_png('out/icon_1024.png')
    s,c=surf(1024,1024); bg(c,1024); s.write_to_png('out/icon_bg.png')
    s,c=surf(1024,1024); emblem(c,512,512,330); s.write_to_png('out/icon_fg.png')
    s,c=surf(512,512); emblem(c,256,256,250); s.write_to_png('out/emblem_512.png')
