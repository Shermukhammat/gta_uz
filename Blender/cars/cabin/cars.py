"""What the inside of each car looks like. One function per car: it gets the body (Shell) and returns the numbers and a make(I, D, sh, C)
that puts parts into I (the inside) and D (the card of the driver's door). Unity axes: x right, y up, z forward, metres."""
import math,numpy as np
from shape import *
from atlas import BOX
from panel import *
import cabin as K
E3=V3(0,0,-1)
class Dash:
    """The dashboard: one profile from the windscreen down to the feet, carried from door to door, both ends cut by the body."""
    def __init__(s,sh,d,door=None):
        """door: f(y, z), half width at the front doors"""
        s.sh,s.d=sh,d;xs=np.linspace(0,.60,7);q=[sh.screen(x) for x in xs];ok=[(x,*p) for x,p in zip(xs,q) if p];x=np.array([o[0] for o in ok]);A=np.c_[np.ones(len(x)),x**2,x**4];s.gz=np.linalg.lstsq(A,np.array([o[1] for o in ok]),rcond=None)[0];s.gy=np.linalg.lstsq(A,np.array([o[2] for o in ok]),rcond=None)[0]
        dw=lambda y,z:door(min(y,d['top']-.05),z)+.006 if door and z<d.get('doorend',d['z']+.08) else 0;s.W=max(sh.half(d['top']-.03,d['z']+.02),min(dw(d['top']-.03,d['z']+.02),.74))-.006;s.hw={}
        for sd in(-1,1): s.hw[sd]=np.array([max(.3,min(max(sh.half(y,min(z,d.get('hz',.95)),sd),dw(y,z)),s.W+.12))-.007 for y,z in s.prof(s.W)])
        for sd in(-1,1): h=s.hw[sd];h[1:-1]=(h[:-2]+2*h[1:-1]+h[2:])/4
    def prof(s,x):
        """(y, z) from the glass to the wall behind the feet"""
        d=s.d;p=np.array([1,x*x,x**4]);zg,yg=float(s.gz@p)-.012,float(s.gy@p)-.010;u=abs(x)/s.W if hasattr(s,'W') else 0;zb=d['z']+d.get('sweep',.03)*u**3;yt=d['top']+(d['bump'](x) if 'bump' in d else 0);zb-=d['fore'](x) if 'fore' in d else 0;zg=max(zg,zb+.05)
        up=d.get('rise',.03);P=[(min(yg,yt+up),zg),(lerp(min(yg,yt+up),yt,.45)+.004,lerp(zg,zb,.42)),(yt,zb+.045),(yt-.0045,zb+.013),(yt-.018,zb)]
        for dy,dz in d['face']: P.append((yt-dy,zb+dz))
        P.append((d['low'],d['wall']-.02));return np.array(P)
    def at(s,x,j,off=0.):
        """point of the surface: x across, j = place along the profile (2.5 = between the points 2 and 3), off = metres in front of it"""
        P=s.prof(x);i=int(min(max(j,0),len(P)-1.001));f=j-i;y,z=lerp(P[i],P[i+1],f);t=x/s.W;h=lerp(s.hw[1 if x>0 else -1][i],s.hw[1 if x>0 else -1][i+1],f);k=max(0,(abs(t)-.80)/.20)**2;X=lerp(x,math.copysign(h,x),k) if x else 0.
        a=P[i+1]-P[i];n=np.array([a[1],-a[0]]);n/=np.linalg.norm(n);n=-n if n[1]*1.0-n[0]*.2>0 else n;return V3(X,y+n[0]*off,z+n[1]*off)
    def skin(s,B,cells,n=30):
        xs=np.unique(np.r_[np.linspace(-s.W,s.W,n+1),s.d.get('xs',[])]);m=len(s.prof(0));P=np.array([[s.at(x,j) for j in range(m)] for x in xs]);B.add(quads(P),spread(cells,len(xs)),face=(0,1.3,-.8),crease=38)
    def patch(s,B,x0,x1,j0,j1,off,cell_,n=8,m=4,side=None,uv=None):
        """a panel that lies on the dashboard, with edges that go back to it"""
        xs=np.linspace(x0,x1,n+1);js=np.unique(np.r_[np.linspace(j0,j1,m+1),np.arange(math.ceil(j0),math.floor(j1)+1)]);P=np.array([[s.at(x,j,off) for j in js] for x in xs]);T=quads(P);look=(0,1.3,-.8)
        if uv: B.add(T,uv=quv(P,BOX[uv]),face=look)
        else: B.add(T,cell_,face=look,crease=35)
        c=P.mean((0,1))+V3(0,-.02,.05)
        for E,x,j in((P[0],xs[:1],js),(P[-1],xs[-1:],js),(P[:,0],xs,js[:1]),(P[:,-1],xs,js[-1:])):
            Q=np.array([s.at(a,b,-.004) for a in x for b in j]);B.add(quads(np.stack([E,Q])),cell_ if side is None else side,away=c)
def basis(n): r,u,n=frame(n);return np.stack([r,u,-n],1)
def vent(B,c,n,w,h,frame_=41,turn=False,depth=.022,lip=.008):
    """air vent: a frame with the slats a little behind its edge"""
    R=basis(n);c=np.asarray(c,float);r,u,f=R.T
    for a,b,sx,sy in((0,h/2+lip/2,w+2*lip,lip),(0,-h/2-lip/2,w+2*lip,lip),(w/2+lip/2,0,lip,h),(-w/2-lip/2,0,lip,h)): rbox(B,c+r*a+u*b+f*(depth/2-.008),(sx,sy,depth),frame_,.003,R,0)
    pic(B,c-f*.002,n,h if turn else w,w if turn else h,'vent',up=r if turn else (0,1,0))
def rvent(B,c,n,rad,ring_=40):
    lathe(B,c,n,[(rad+.011,-.02),(rad+.011,.004),(rad+.006,.009),(rad,.004),(rad,-.004)],[41,ring_,ring_,41],24);round_pic(B,np.asarray(c)+unit(n)*(-.003),n,rad,'vent_round',(42,42),40,24)
def knob(B,c,n,r,h=.016,face_=41,ring_=33):
    lathe(B,c,n,[(r,-.002),(r*.96,h*.85),(r*.86,h),(0,h*1.02)],[41,ring_,face_],16);R=basis(n);rbox(B,np.asarray(c)+unit(n)*(h*1.06)+R[:,1]*r*.45,(r*.13,r*.62,.002),29,.0008,R,0)
def screen_pic(B,c,n,w,box,rim=36,depth=.012,grow=.008,extra=0):
    """a picture on a small housing; returns places on it: f(px, py) in pixels of the picture"""
    x0,y0,x1,y1=BOX[box];h=w*(y1-y0)/(x1-x0);R=basis(n);c=np.asarray(c,float);rbox(B,c+R[:,2]*(depth/2+.0004),(w+2*grow,h+2*grow+extra,depth),rim,.005,R);pic(B,c-R[:,2]*.0006,n,w,h,box);k=w/(x1-x0);return lambda px,py:c+R[:,0]*(px-(x1-x0)/2)*k-R[:,1]*(py-(y1-y0)/2)*k
def hood(B,cx,y0,w,h,z0,z1,cell_=27,inner=41,th=.013,sq=(3.2,2.4),sink=.05):
    """the roof over the instruments"""
    a=np.linspace(np.pi,0,23);X=np.sign(np.cos(a))*np.abs(np.cos(a))**(2/sq[0]);Y=np.abs(np.sin(a))**(2/sq[1]);P=[]
    for x,y in zip(X,Y):
        o=lambda k,z,dy=0.:(cx+x*(w/2-k),y0+y*(h-k)+dy,z);P.append([o(0,z1,-sink*y),o(0,lerp(z0,z1,.5),-.004),o(0,z0+.016),o(.0035,z0+.004),o(th*.5,z0),o(th,z0+.005),o(th+.002,z0+.03),o(th+.004,z1-.02)])
    P=np.array(P);c=(cx,y0,(z0+z1)/2);T=quads(P);n=P.shape[1]-1;k=np.tile(np.arange(n).repeat(2),len(P)-1);out=k<4;B.add(T[out],cell_,away=c,crease=50);B.add(T[~out],inner,face=(cx,y0+.02,(z0+z1)/2),crease=50)
def head(x,y,z): return V3(x,y,z)
def doors(I,D,sh,C):
    """cards of all doors: the driver's own one goes with his door"""
    z1,zb,z0=C['doorz'];zf=C.get('cardfront',z1);K.doorcard(D if len(sh.door) else I,sh,C,-1,zb+.012,zf);K.doorcard(I,sh,C,1,zb+.012,zf)
    if z0 is not None:
        for s in(-1,1): K.doorcard(I,sh,C,s,z0,zb-.05,front=False)
    w=C['_dw'][round(zb+.012,3),round(zf,3)];wr=C['_dw'].get((round(z0,3),round(zb-.05,3)),w) if z0 is not None else w
    for s in(-1,1):                                   # foot of the pillar between the doors
        y0,y1=C['sill']-.02,C['belt'](zb)+.02;q=[]
        for z in(zb+.020,zb+.004,zb-.040,zb-.060): q.append([(s*(min(w(y,zb),wr(y,zb-.05))-(.048 if zb-.05<z<zb+.01 else -.002)),y,z) for y in np.linspace(y0,y1,6)])
        I.add(quads(np.array(q)),C['pillar'],face=(0,.8,zb))
def shell(B,sh,C):
    """behind the back doors: side walls, the wall behind the back seat and the shelf under the rear window, so that nothing is open when the driver looks back"""
    z0=C['doorz'][2]+.03;zb=C.get('shellwalls') or C.get('shellz',C['rear'][1]-.42);ze=C.get('shellend',-2.05);y0=C['floor']-.02;ys=C['belt'](z0)-.025
    hw=lambda y,z:min(max(np.median([sh.half(y,z,s) for s in(-1,1)]),.50),.93)-.030
    Z=np.linspace(z0,zb,5);Y=np.linspace(y0,ys+.065,7);H=np.array([[hw(y,z) for y in Y] for z in Z]);S=np.linspace(zb,ze,6);W=np.array([hw(ys,z) for z in S])
    for s in(-1,1): B.add(quads(np.array([[(s*H[i,j],Y[j],Z[i]) for j in range(7)] for i in range(5)])),27,face=(0,.7,-1.2))
    if C.get('shellwalls'): return
    back=np.array([[(u*H[-1,j],min(Y[j],ys),zb-.004) for j in range(7)] for u in(-1,0,1)]);B.add(quads(back),6,face=(0,.7,-9))              # seen from the boot when its lid is gone
    B.add(quads(np.array([[(u*W[i],ys-.004,S[i]) for u in(-1,0,1)] for i in range(6)])),6,face=(0,-3,-1.6))
    B.add(quads(np.array([[(u*H[-1,j],min(Y[j],ys),zb) for j in range(7)] for u in(-1,0,1)])),27,face=(0,.7,0))
    B.add(quads(np.array([[(u*W[i],ys,S[i]) for u in(-1,-.5,0,.5,1)] for i in range(6)])),28,face=(0,3,-1.6))
    for s in(-1,1): B.add(quads(np.array([[(s*(W[i]-.004-t*.5),ys-.004+t,S[i]) for t in(0,.075)] for i in range(6)])),28,face=(0,1.1,-1.6))
    print('  shell',np.round(H[[0,-1]],2).tolist(),np.round(W,2).tolist(),round(ys,3))
def common(I,D,sh,C):
    C['_dash']=d=Dash(sh,C['dash'],K.doorw(sh,C,C['doorz'][1]+.012,C.get('cardfront',C['doorz'][0])));d.skin(I,C['dash']['cells']);K.floor(I,sh,C);K.console(I,C);x,y,z=C['seat']
    for s in(-1,1): K.seat(I,s*abs(x),(y,z),cloth=C['cloth'],plain=C['plain'],back=C['seatback'],**C.get('seats',{}))
    if C.get('rear'): K.bench(I,*C['rear'],cloth=C['cloth'],plain=C['plain'])
    if C.get('shell'): shell(I,sh,C)
    doors(I,D,sh,C);K.pedals(I,x,C['floor']+.10,C['wall']-.13);K.mirror(I,sh,*C['mirror'],aim=C['eye']);C.get('trim') or K.visors(I,sh,C);return d
# ------------------------------------------------------------------ Chaqqon
def spark(sh):
    """round instrument on the steering column, silver centre with upright vents, a band in the colour of the car"""
    top=.990;C=dict(eye=(-.33,1.245,-.10),hub=(-.308,.9705,.3586),tilt=29.9,seat=(-.33,.635,.02),floor=.27,wall=.725,back=-1.15,cowl=.62,sill=.36,cloth='seat',plain=31,seatback=27,rear=(.60,-.86,1.10),rooftop=1.47,mirror=(0,1.335),pillar=29,
        belt=lambda z:float(np.interp(z,[-1.1,-.8,-.4,0,.2,.4,.60],[1.12,1.10,1.07,1.01,.98,.957,.985])),cardcells=[41,28,28,28,28,28,28,28,28,28],insert=None,armcell=27,pocket=27,vis=(1.368,.33,15),stackend=(.545,.50),concell=27,contop=.522,gear=.30,conback=-.30,floorw=.66,tunnel=(.10,.10))
    C['doorz']=(.585,-.244,-1.02);C['cardfront']=.765
    C['dash']=dict(top=top,z=.600,wall=1.02,low=.62,sweep=.035,bump=lambda x:.016*math.exp(-((abs(x)-.36)/.17)**2)-.006,face=[(.034,.012),(.040,.017),(.128,.022),(.136,.013),(.150,.008),(.250,.018),(.330,.040),(.372,.090)],cells=[27,27,27,27,41,41,0,41,28,28,28,41,6])
    C['linerline']=h=1.345;C['liner']=lambda m,n,h=h:30 if m[1]>h else 29
    C['wheel']=dict(rim=.178,pad=(.060,.052),square=2.6,spokes=[(98,.060,.036,33),(262,.060,.036,33),(180,.066,.050,33)],swy=.008)
    c=V3(-.322,1.034,.505);R=tilt(20);n=-R[:,2];C['needles']=[dict(kind='speed',at=tuple(c-R[:,2]*.004),tilt=20,zero=-128,full=128,top=200,len=.046)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        # the round instrument and the small display beside it, one housing on the column
        lathe(B,c,n,[(.054,-.060),(.071,-.030),(.075,.004),(.0735,.010),(.069,.011),(.0655,.004),(.0645,-.002)],[27,27,33,40,41,41],30);round_pic(B,c-n*.0015,n,.0650,'dial_spark',(96,96),92,30)
        q=c+R@V3(.103,-.006,.004);rbox(B,q+R@V3(-.012,0,.017),(.110,.082,.040),27,.014,R,3);rbox(B,q+R@V3(.002,0,-.003),(.078,.060,.006),36,.004,R);pic(B,q+R@V3(.002,0,-.0068),n,.072,.050,'lcd_spark');rbox(B,c+R@V3(.03,-.075,.035),(.10,.07,.07),27,.02,R)
        # centre: silver frame, black panel
        yc=.845;L=tilt(9);f=lambda x,y,z=0.:V3(0,yc,.570)+L@V3(x,y,z);m=-L[:,2];rbox(B,f(0,-.005,.050),(.262,.345,.120),33,.022,L,3);rbox(B,f(0,.000,.044),(.224,.318,.120),36,.012,L,2)
        for s in(-1,1): vent(B,f(s*.079,.108,-.0165),m,.044,.082,33,True,.012,.006)
        rbox(B,f(0,.125,-.017),(.050,.030,.010),39,.004,L);rbox(B,f(0,.085,-.017),(.060,.022,.008),41,.004,L);pic(B,f(0,.085,-.0215),m,.050,.0188,'clock')
        screen_pic(B,f(0,-.005,-.0195),m,.196,'radio_spark',36,.006,.003);at=screen_pic(B,f(0,-.108,-.0195),m,.196,'clima_spark',36,.006,.003)
        knob(B,f(0,-.005-(96-68)*.196/228,-.020),m,.0205,.014,41,33)
        for x in(38,114,190): knob(B,at(x,35),m,.0165,.015,41,33)
        rbox(B,(0,.622,.590),(.232,.105,.10),41,.015);rbox(B,(0,.628,.541),(.196,.066,.012),6,.006)                 # open tray under it
        # ends: round vents with a ring, light switch, glove box
        for s in(-1,1): rvent(B,d.at(s*.585,6.45,.006),unit(V3(-s*.16,.10,-1)),.034,33)
        p=d.at(-.545,9.5,.004);pic(B,p+V3(0,0,-.004),unit(V3(.05,.15,-1)),.088,.0513,'lights');rbox(B,p+V3(0,0,.004),(.096,.059,.014),41,.004,basis(unit(V3(.05,.15,-1))))
        d.patch(B,.155,.605,9.1,10.95,.006,28,10,4,41);rbox(B,d.at(.38,9.35,.011),(.095,.020,.012),41,.005)
        d.patch(B,.16,.60,2.1,2.95,.0025,27,8,2,41)
    C['make']=make;return C
# ------------------------------------------------------------------ Legenda 2
def nexia2(sh):
    """After photos of the real car: one silver panel that runs from the left air vent around the instruments and swings down into the middle, black dashboard, manual gear lever with a leather boot, dark seats"""
    top=.902;hx=-.36;C=dict(eye=(-.36,1.135,-.155),hub=(-.36,.7942,.3844),tilt=24,seat=(-.36,.5,-.235),floor=.17,wall=1.06,back=-1.25,cowl=.60,sill=.27,cloth='seat_n2',carpet=32,plain=31,seatback=27,rear=(.47,-1.12,1.24),rooftop=1.36,wmax=.84,mirror=(0,1.258),pillar=29,
        belt=lambda z:float(np.interp(z,[-1.2,-.8,0,.4,.62,.8],[.905,.892,.862,.842,.835,.86])),cardcells=[41,27,27,27,41,27,27,27,27,27],insert='seat_n2',armcell=27,pocket=27,vis=(1.277,.150,17),stackend=(.485,.53),concell=27,contop=.395,gear=.235,conback=-.42,floorw=.72,tunnel=(.11,.12),lever='manual',lflat=4.5,lgrid=(16,58,14))
    C['doorz']=(.72,-.262,-1.10)
    C['dash']=dict(top=top,z=.655,wall=1.06,low=.55,sweep=.03,hz=.8,rise=.03,face=[(.034,-.016),(.075,-.024),(.125,-.020),(.168,-.008),(.174,.002),(.180,-.004),(.260,.004),(.325,.030),(.375,.09)],cells=[27,27,27,27,27,27,27,27,41,41,27,27,27,6])
    C['linerline']=1.245;C['liner']=lambda m,n:30;C['trim']=True;C['card']=dict(len=.97,cell=27,cloth=32,armcell=27,rise=(.026,.058),open=(.185,-.165),open2=(.155,-.165),
        field=[(.10,-.165,.05),(.17,-.105,.05),(.93,-.100,.03),(.93,-.335,.03),(.62,-.375,.06),(.25,-.335,.08),(.13,-.235,.06)],arm=[(.27,-.235,.04),(.45,-.225,.05),(.80,-.262,.03),(.835,-.325,.04),(.74,-.352,.05),(.36,-.325,.05)],
        field2=[(.09,-.105,.03),(.66,-.105,.04),(.60,-.27,.05),(.20,-.29,.05)],arm2=[(.24,-.235,.02),(.55,-.225,.03),(.52,-.32,.05),(.28,-.335,.05)],pocket=[(.10,-.385,.03),(.24,-.40,.05),(.88,-.475,.03),(.88,-.56,.02),(.10,-.56,.02)]);C['pillar']=27
    C['wheel']=dict(rim=.187,pad=(.098,.068),square=2.35,wide=.16,spokes=[(101,.112,.066,27),(259,.112,.066,27),(180,.078,.128,27)],mark=.010,switches=False,padcell=27)
    R=tilt(19);c=V3(hx,.852,.632);n=-R[:,2];w=.318;k=w/430;dial=lambda px,py,z=0.:c+R@V3((px-215)*k,(75-py)*k,z)
    C['needles']=[dict(kind='rpm',at=tuple(dial(84,108,-.003)),tilt=19,zero=-90,full=38,top=8000,len=.040),dict(kind='speed',at=tuple(dial(215,76,-.006)),tilt=19,zero=-110,full=110,top=200,len=.046)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        zf=lambda x,y:np.interp(y,[.49,.60,.775,.86,.96],[.520,.548,.574,.588,.606])+1.3*np.maximum(0,-(x+.52))**2+.35*np.maximum(0,x-.02)**2
        S=smooth_line
        edge=S([(-.735,.858,.02),(-.61,.890,.06),(-.50,.934,.06),(-.36,.950,.12),(-.22,.930,.08),(-.05,.884,.10),(.132,.848,.030),(.130,.770,.02),(.106,.497,.012),(-.106,.497,.012),(-.130,.768,.035),(-.21,.780,.03),(-.51,.780,.03),(-.60,.764,.03),(-.735,.764,.02)],5)
        dials=S([(-.520,.788,.022),(-.527,.862,.05),(-.468,.921,.06),(-.36,.931,.10),(-.252,.921,.06),(-.193,.862,.05),(-.200,.788,.022)],5)
        v1=S([(-.112,.788,.006),(-.112,.832,.006),(-.004,.832,.006),(-.004,.788,.006)],2);v2=S([(.006,.788,.006),(.006,.832,.006),(.112,.832,.006),(.111,.788,.006)],2);v3=S([(-.622,.782,.008),(-.622,.826,.008),(-.542,.826,.008),(-.542,.782,.008)],2);slot=S([(-.142,.874,.005),(-.142,.893,.005),(-.040,.868,.004),(-.024,.862,.003)],2)
        panel(B,edge,[dials,v1,v2,v3,slot],zf,33,back=.10,edge=.004)
        brow=lambda x,y:zf(x,y)+.003-.040*np.exp(-((x-hx)/.19)**4)*np.clip((y-.885)/.05,0,1);over=np.clip((edge[:,1]-.80)/.05,0,1)*.012+.008;panel(B,offset(edge,over),[offset(edge,-.0005)],brow,27,back=.13,edge=.008);well(B,offset(edge,-.0005),brow,lambda x,y:zf(x,y)+.004,27)      # the black pad around it, a visor over the instruments
        bot=lambda x,y:c[2]-.004+(y-c[1])*math.tan(math.radians(19));well(B,dials,zf,bot,41,33);pic(B,c,n,w+.030,(w+.030)*150/430,'dials_n2');rbox(B,c+R@V3(0,0,.008),(w+.05,.17,.012),41,.002,R,0)
        lathe(B,dial(215,76),n,[(.0560,-.001),(.0555,.007),(.0530,.0078),(.0515,.0010)],[33,40,41],36)
        for q in(v1,v2,v3): m=q.mean(0);w_,h_=np.ptp(q,0);z=float(zf(*m));well(B,q,zf,.028,41,33,.003);pic(B,V3(m[0],m[1],z+.010),unit(V3(0,.10,-1)) if m[0]>-.5 else unit(V3(.25,.10,-1)),w_-.004,h_-.004,'vent')
        well(B,slot,zf,.022,6,33,.003);B.add(lift(sheet(slot,[]),lambda x,y:zf(x,y)+.018),6,face=(0,1,-2))
        for x,y in((-.090,.853),(-.026,.850),(.040,.847),(-.585,.849)):                    # oval push buttons
            q=S([(x-.024,y-.0095),(x-.024,y+.0095),(x+.024,y+.0095),(x+.024,y-.0095)],4,.0094);panel(B,offset(q,.0016),[],lambda a,b:zf(a,b)-.0010,41,back=.004,edge=.001);panel(B,q,[],lambda a,b:zf(a,b)-.0045,33 if x!=.040 else 40,back=.006,edge=.002)
        L=lambda y:tilt(math.degrees(math.atan2(float(zf(0,y+.03)-zf(0,y-.03)),.06)))
        for y,wd,nm in((.728,.192,'air_n2'),(.6205,.180,'audio_n2')):                       # air conditioner, radio
            x0,y0,x1,y1=BOX[nm];h=wd*(y1-y0)/(x1-x0);Q=L(y);m=V3(0,y,float(zf(0,y)));g=lambda a,b,z=0.:m+Q@V3(a*wd/2,b*h/2,z);rbox(B,g(0,0,.003),(wd+.006,h+.006,.014),36,.004,Q,2);pic(B,g(0,0,-.0046),-Q[:,2],wd,h,nm)
            if nm=='air_n2':
                for a in(-.70,.70): lathe(B,g(a,-.02,-.0046),-Q[:,2],[(.0238,-.001),(.0232,.0035),(.0205,.0045)],[41,41],24)
                x=.040;y=.847;pic(B,V3(x,y,float(zf(x,y))-.0050),-L(y)[:,2],.013,.011,'hazard')
            else: lathe(B,g(0,.30,-.0046),-Q[:,2],[(.0230,-.001),(.0225,.006),(.0200,.0070),(.0190,.0062),(.0180,.015),(.0155,.0170),(0,.0174)],[40,40,41,33,33,41],26)
        # passenger's side: air vent in a silver frame, line and handle of the glove box
        p=d.at(.566,6.6,.004);nn=unit(V3(-.10,.06,-1));Q=basis(nn);rbox(B,p+Q@V3(0,0,.006),(.118,.088,.022),33,.010,Q,3);rbox(B,p+Q@V3(-.004,.002,.0055),(.084,.056,.024),41,.006,Q,2);pic(B,p+Q@V3(-.004,.002,-.0068),nn,.078,.050,'vent')
        p=d.at(.36,10.45,.003);Q=basis(unit(V3(0,-.05,-1)));rbox(B,p,(.108,.026,.010),41,.005,Q,2);rbox(B,p+Q@V3(0,.003,-.005),(.092,.012,.008),33,.004,Q,2)
        d.patch(B,-.62,-.17,10.1,12.0,.012,27,8,4,41)
    C['make']=make;return C
def lip(B,hx,top,z,w,out=.0):
    """closes the space under the hood of the instruments: from the glass of the dials to the dashboard"""
    X=[hx-w/2+w*i/10 for i in range(11)];P=np.array([[(x,top-.116,z-.013),(x,top-.129,z-.050),(x,top-.138,z-.077),(x,top-.160,z-.065),(x,top-.202,z+.002)] for x in X]);B.add(quads(P),27,face=(hx,1.4,-1),crease=50)
def line(zs,ys): return lambda z:float(np.interp(z,zs,ys))
# ------------------------------------------------------------------ Sardor
def cobalt(sh):
    """rev counter with a hand and the speed in figures beside it, upright vents left and right of the radio, round vents at the ends, open shelf over the glove box, light below"""
    top=.942;hx=-.35;C=dict(eye=(-.35,1.175,-.050),hub=(-.35,.836,.474),tilt=24,seat=(-.35,.540,-.130),floor=.205,wall=1.14,back=-1.22,cowl=.63,sill=.32,cloth='seat',plain=32,seatback=28,rear=(.52,-1.00,1.28),rooftop=1.40,mirror=(0,1.290),pillar=29,
        belt=line([-1.0,-.6,-.4,0,.2,.4,.6,.8],[1.032,1.02,1.012,.99,.972,.96,.952,.97]),cardcells=[41,27,27,27,29,29,29,29,29,29],insert='seat',armcell=27,pocket=29,vis=(1.330,.27,12),stackend=(.500,.61),concell=27,contop=.430,gear=.33,conback=-.32,floorw=.72,tunnel=(.10,.11))
    C['doorz']=(.70,-.181,-1.06);C['cardfront']=.90
    C['dash']=dict(top=top,z=.710,wall=1.14,low=.60,sweep=.03,hz=.90,bump=lambda x:-.010*min(1,max(0,(abs(x)-.15)/.4))**2,face=[(.034,.010),(.046,.016),(.118,.022),(.130,.010),(.144,.006),(.260,.022),(.335,.045),(.378,.10)],cells=[27,27,27,27,41,27,27,33,29,29,29,41,6])
    C['linerline']=h=1.300;C['liner']=lambda m,n,h=h:30 if m[1]>h else 29
    C['wheel']=dict(rim=.184,pad=(.066,.056),square=2.7,spokes=[(96,.056,.038,33),(264,.056,.038,33),(180,.074,.056,33)],swy=.006)
    R=tilt(19);c=V3(hx,.884,.688);n=-R[:,2];w=.302;k=w/420;dial=lambda px,py,z=0.:c+R@V3((px-210)*k,(71-py)*k,z)
    C['needles']=[dict(kind='rpm',at=tuple(dial(74,71,-.004)),tilt=19,zero=-128,full=128,top=8000,len=.040),dict(kind='digits',at=tuple(dial(258,73,-.0014)),tilt=19,size=54*k)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        hood(B,hx,top-.130,.376,.180,.630,.815,27,41,.014,(3.4,2.5),.055);rbox(B,c+R@V3(0,0,.012),(w+.022,.112,.022),41,.004,R);pic(B,c,n,w,w*142/420,'clus_cobalt');lip(B,hx,top,.710,.356)
        lathe(B,dial(74,71),n,[(.0540,-.001),(.0535,.008),(.0512,.0088),(.0490,.0008)],[33,40,41],30)
        # centre: silver frame with the vents beside the radio, three knobs, open tray
        L=tilt(9);f=lambda x,y,z=0.:V3(0,.796,.678)+L@V3(x,y,z);m=-L[:,2];rbox(B,f(0,-.010,.050),(.288,.330,.120),33,.026,L,3);rbox(B,f(0,-.006,.0445),(.262,.304,.120),41,.016,L,2)
        for s in(-1,1): vent(B,f(s*.1035,.072,-.0165),m,.036,.118,33,True,.012,.006)
        rbox(B,f(0,.134,-.016),(.046,.016,.010),39,.004,L);screen_pic(B,f(0,.061,-.0185),m,.152,'radio_spark',36,.006,.003,.006);at=screen_pic(B,f(0,-.050,-.0185),m,.214,'clima_spark',36,.006,.003)
        knob(B,f(0,.061-(96-68)*.152/228,-.019),m,.0170,.014,41,33)
        for x in(38,114,190): knob(B,at(x,35),m,.0190,.017,41,33)
        rbox(B,f(0,-.118,-.0165),(.215,.034,.008),27,.004,L)
        for i in range(5): rbox(B,f(-.080+.040*i,-.118,-.0215),(.030,.020,.006),41,.003,L)
        rbox(B,(0,.590,.700),(.250,.11,.10),27,.015);rbox(B,(0,.594,.651),(.210,.068,.012),6,.006)
        for s in(-1,1): rvent(B,d.at(s*.612,6.35,.006),unit(V3(-s*.16,.10,-1)),.036,33)
        p=d.at(-.585,9.45,.004);q=unit(V3(.05,.15,-1));rbox(B,p+V3(0,0,.004),(.096,.059,.014),41,.004,basis(q));pic(B,p+V3(0,0,-.0045),q,.088,.0513,'lights')
        d.patch(B,.165,.655,9.1,10.95,.006,29,10,4,41);d.patch(B,.205,.560,6.16,6.84,.003,6,8,2,41);rbox(B,d.at(.41,9.35,.012),(.100,.020,.012),41,.005);d.patch(B,.17,.60,1.7,2.8,.0025,27,8,3,41)
    C['make']=make;return C
# ------------------------------------------------------------------ Safar (sedan) and Jayron: one dashboard, other wheels and colours
def gentra(sh,lac=False):
    """three round instruments in silver rings under a hood, two vents with the hazard button, silver radio, three knobs, dark above and light below"""
    top=.920 if lac else .945;zd=.645 if lac else .655;o=-.012 if lac else 0.;hx=-.36
    C=dict(eye=(hx,top+.232,-.122+o),hub=(hx,top-.108,.412+o),tilt=24,seat=(hx,top-.402,-.202+o),floor=.185 if lac else .20,wall=zd+.435,back=-1.22,cowl=.62,sill=.29 if lac else .305,cloth='seat' if lac else 'seat2',plain=31 if lac else 32,seatback=27 if lac else 28,rear=(.49 if lac else .51,-1.06,1.28),rooftop=1.38 if lac else 1.41,wmax=.84,mirror=(0,top+.352),pillar=29,
        belt=line([-1.2,-.8,-.4,0,.2,.4,.6,.8],[.985,.96,.95,.935,.93,.925,.93,.95] if lac else [1.0,.97,.957,.945,.94,.935,.94,.96]),cardcells=[41,27,27,27,29,29,29,29,29,29] if not lac else [41,27,27,27,28,28,28,28,28,28],insert='seat' if lac else 32,armcell=27,pocket=28 if lac else 29,vis=(1.303,.14,9) if lac else (1.335,.15,9),stackend=(.485,.55),concell=27,contop=.415,gear=.265,conback=-.40,floorw=.72,tunnel=(.11,.12))
    C['doorz']=(.735,-.234,-1.06) if lac else (.745,-.242,-1.08);low=28 if lac else 29
    C['dash']=dict(top=top,z=zd,wall=zd+.435,low=.57,sweep=.025,hz=.82,face=[(.030,.008),(.052,.016),(.112,.020),(.124,.007),(.140,.004),(.268,.022),(.345,.045),(.388,.10)],cells=[27,27,27,27,41,27,27,33,low,low,low,41,6])
    C['linerline']=h=1.270 if lac else 1.300;C['liner']=lambda m,n,h=h:30 if m[1]>h else 29
    C['wheel']=dict(rim=.186,pad=(.068,.056),square=2.8,spokes=[(98,.054,.038,33),(262,.054,.038,33),(180,.070,.052,33)],swy=.006) if lac else dict(rim=.187,pad=(.078,.056),square=3.1,wide=.04,spokes=[(78,.042,.034,41),(282,.042,.034,41),(130,.044,.032,33),(230,.044,.032,33)],mark=.004)
    R=tilt(19);c=V3(hx,top-.057,zd-.022);n=-R[:,2];w=.330;k=w/440;dial=lambda px,py,z=0.:c+R@V3((px-220)*k,(72-py)*k,z)
    C['needles']=[dict(kind='rpm',at=tuple(dial(66,72,-.004)),tilt=19,zero=-128,full=128,top=8000,len=.035),dict(kind='speed',at=tuple(dial(220,72,-.004)),tilt=19,zero=-128,full=128,top=220,len=.043)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        hood(B,hx,top-.130,.406,.182,zd-.080,zd+.105,27,41,.014,(3.0,2.4),.055);rbox(B,c+R@V3(0,0,.012),(w+.022,.116,.022),41,.004,R);pic(B,c,n,w,w*144/440,'clus_gentra');lip(B,hx,top,zd,.386)
        for px,r in((66,58),(220,69),(374,58)): r*=k;lathe(B,dial(px,72),n,[(r+.0035,-.001),(r+.003,.006),(r+.0008,.0066),(r-.0012,.0006)],[33,40,41],30)
        # centre: vents, clock, radio, knobs, ashtray
        L=tilt(8);y0=top-.128;f=lambda x,y,z=0.:V3(0,y0,zd-.028)+L@V3(x,y,z);m=-L[:,2];rbox(B,f(0,-.022,.050),(.262,.300,.110),27,.018,L,3)
        for s in(-1,1): vent(B,f(s*.0745,.080,-.0055),m,.086,.056,33,False,.016,.006)
        rbox(B,f(0,.092,-.006),(.036,.026,.012),39,.004,L);rbox(B,f(0,.061,-.004),(.044,.020,.008),41,.003,L);pic(B,f(0,.061,-.0085),m,.040,.015,'clock')
        at=screen_pic(B,f(0,-.012,-.0085),m,.206,'radio_2din',33,.010,.006)
        for x in(30,198): knob(B,at(x,80),m,.0145,.014,41,33)
        at=screen_pic(B,f(0,-.102,-.0070),m,.206,'clima_n2',33,.008,.006)
        for x in(40,114,188): knob(B,at(x,42),m,.0215,.018,41,33)
        rbox(B,f(0,-.150,-.004),(.150,.026,.012),41,.005,L);rbox(B,(0,top-.330,zd+.010),(.236,.11,.10),27,.016);rbox(B,(0,top-.330,zd-.041),(.196,.066,.012),6,.006)
        for s in(-1,1): vent(B,d.at(s*.640,6.4,.004)+V3(0,0,-.006),unit(V3(-s*.12,.08,-1)),.080,.060,33,False,.018,.006)
        d.patch(B,.160,.655,9.1,10.95,.006,low,10,4,41);rbox(B,d.at(.40,9.35,.012),(.105,.022,.014),41,.005);d.patch(B,.17,.60,1.6,2.8,.0025,27,8,3,41)
        p=d.at(-.60,9.45,.004);q=unit(V3(.05,.12,-1));rbox(B,p,(.100,.044,.014),41,.004,basis(q))
        for i in(-1,0,1): rbox(B,p+V3(i*.029,0,-.008),(.024,.030,.006),27,.003,basis(q))
    C['make']=make;return C
def lacetti(sh): return gentra(sh,True)
# ------------------------------------------------------------------ Legenda 1
def nexia1(sh):
    """angular dashboard of the nineties: wide hood over a flat black instrument panel, vents over the slide controls of the heater and a small radio"""
    top=.900;zd=.620;hx=-.36;C=dict(eye=(hx,1.130,-.155),hub=(hx,.794,.380),tilt=24,seat=(hx,.495,-.235),floor=.165,wall=1.05,back=-1.22,cowl=.60,sill=.27,cloth='seat2',plain=32,seatback=28,rear=(.47,-1.08,1.24),rooftop=1.355,wmax=.84,mirror=(0,1.252),pillar=28,
        belt=line([-1.2,-.8,-.4,0,.4,.6,.8],[.905,.892,.882,.872,.872,.88,.90]),cardcells=[41,28,28,28,28,28,28,28,28,28],insert=32,armcell=28,pocket=28,vis=(1.297,.13,9),stackend=(.470,.52),concell=28,contop=.395,gear=.235,conback=-.42,floorw=.72,tunnel=(.11,.12))
    C['doorz']=(.700,-.264,-1.08)
    C['dash']=dict(top=top,z=zd,wall=1.05,low=.55,sweep=.012,hz=.8,face=[(.028,.004),(.096,.010),(.106,.022),(.150,.024),(.162,.006),(.272,.016),(.345,.040),(.385,.10)],cells=[27,27,27,27,27,27,41,41,27,28,28,41,6])
    C['linerline']=h=1.240;C['liner']=lambda m,n,h=h:30 if m[1]>h else 28
    C['wheel']=dict(rim=.188,pad=(.098,.058),square=5.0,wide=.03,spokes=[(82,.046,.036,41),(278,.046,.036,41),(124,.046,.032,41),(236,.046,.032,41)],mark=.002,switches=False)
    R=tilt(17);c=V3(hx,.846,.598);n=-R[:,2];w=.330;k=w/440;dial=lambda px,py,z=0.:c+R@V3((px-220)*k,(67-py)*k,z)
    C['needles']=[dict(kind='rpm',at=tuple(dial(150,72,-.0035)),tilt=17,zero=-128,full=128,top=8000,len=.039),dict(kind='speed',at=tuple(dial(306,72,-.0035)),tilt=17,zero=-128,full=128,top=200,len=.039)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        hood(B,hx,top-.130,.420,.176,zd-.080,zd+.105,27,41,.012,(7.0,5.0),.045);rbox(B,c+R@V3(0,0,.012),(w+.030,.112,.022),41,.004,R);pic(B,c,n,w,w*134/440,'clus_nexia1');lip(B,hx,top,zd,.404)
        # centre: vents, sliders, radio, lighter and ashtray
        L=tilt(7);f=lambda x,y,z=0.:V3(0,.772,.596)+L@V3(x,y,z);m=-L[:,2];rbox(B,f(0,-.018,.050),(.250,.278,.110),27,.008,L,2)
        for s in(-1,1): vent(B,f(s*.0600,.078,-.0055),m,.104,.052,41,False,.016,.005)
        screen_pic(B,f(0,.016,-.0070),m,.206,'clima_slide',41,.008,.004);screen_pic(B,f(0,-.052,-.0085),m,.206,'radio_n1',41,.010,.005)
        for x in(27,201):
            q=f((x-114)*.206/228,-.052+(28-24)*.206/228,-.0090);knob(B,q,m,.0125,.012,41,41)
        rbox(B,f(-.045,-.108,-.004),(.110,.036,.012),41,.004,L);lathe(B,f(.055,-.108,-.006),m,[(.014,-.002),(.014,.006),(.011,.007),(0,.007)],[33,41,27],16);rbox(B,f(.090,-.108,-.006),(.024,.026,.008),39,.003,L)
        rbox(B,(0,.580,.632),(.240,.12,.10),27,.010);rbox(B,(0,.580,.581),(.196,.074,.012),6,.005)
        for s in(-1,1): vent(B,d.at(s*.640,5.5,.004)+V3(0,0,-.006),unit(V3(-s*.08,.05,-1)),.084,.050,41,False,.018,.005)
        d.patch(B,.150,.640,9.12,10.95,.006,28,10,4,41);rbox(B,d.at(.395,9.4,.012),(.120,.020,.014),41,.004);d.patch(B,.15,.67,6.95,8.0,.004,6,8,2,41)
        for i in range(3): rbox(B,d.at(hx-.225+.032*i,5.6,.004)+V3(.06 if hx else 0,0,0),(.026,.034,.012),41,.003)
        p=d.at(-.60,9.55,.004);rbox(B,p,(.092,.040,.014),41,.004)
        for i in(-1,0,1): rbox(B,p+V3(i*.027,0,-.008),(.022,.028,.006),27,.002)
    C['make']=make;return C
# ------------------------------------------------------------------ Karvon
def damas(sh):
    """small van: upright seat over the front wheels, flat wheel with two spokes, one round speedometer, open shelf instead of a glove box lid"""
    top=1.150;zd=1.330;hx=-.33;C=dict(eye=(hx,1.425,.660),hub=(hx,1.105,1.150),tilt=48,seat=(hx,.785,.580),floor=.425,wall=1.62,back=-1.42,cowl=.95,sill=.46,cloth='seat2',plain=32,seatback=28,rear=(.78,-.42,1.12),rooftop=1.895,wmax=.75,mirror=(0,1.545),pillar=28,
        belt=line([-1.3,-.4,.4,.5,1.0,1.3],[1.165,1.17,1.18,1.195,1.198,1.21]),cardcells=[41,28,28,28,28,28,28,28,28,28],insert=32,armcell=28,pocket=28,vis=(1.680,.98,26),stackend=(.80,1.26),concell=27,contop=.640,gear=1.00,conback=.50,conw=.15,floorw=.62,tunnel=(.09,.10),kickz=1.40,linerback=-1.60,lgrid=(16,72,16),seats=dict(w=.44,lean=12,high=.52))
    C['doorz']=(1.300,.474,-.58);C['cardfront']=1.44
    C['dash']=dict(top=top,z=zd,wall=1.62,low=.86,sweep=.0,hz=1.38,face=[(.030,.004),(.085,.006),(.095,.000),(.108,.002),(.150,.004),(.162,.060),(.205,.062),(.222,.010),(.262,.030)],cells=[27,27,27,27,27,27,41,27,27,6,6,27,41,6])
    C['linerline']=h=1.62;C['liner']=lambda m,n,h=h:30 if m[1]>h else 28
    C['wheel']=dict(rim=.188,pad=(.060,.040),square=2.4,spokes=[(112,.050,.034,41),(248,.050,.034,41)],switches=False)
    R=tilt(24);c=V3(hx,1.112,1.292);n=-R[:,2];w=.236;k=w/220;dial=lambda px,py,z=0.:c+R@V3((px-110)*k,(55-py)*k,z)
    C['needles']=[dict(kind='speed',at=tuple(dial(110,58,-.0035)),tilt=24,zero=-128,full=128,top=140,len=.040)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        hood(B,hx,top-.112,.296,.176,zd-.075,zd+.085,27,41,.012,(5.0,3.6),.045);rbox(B,c+R@V3(0,0,.012),(w+.026,.130,.022),41,.004,R);pic(B,c,n,w,w*110/220,'clus_damas')
        X=[hx-.142+.0284*i for i in range(11)];B.add(quads(np.array([[(x,top-.098,zd-.012),(x,top-.112,zd-.045),(x,top-.120,zd-.072),(x,top-.142,zd-.060),(x,top-.165,zd+.006)] for x in X])),27,face=(hx,1.8,-1),crease=50)
        for s in(-1,1): vent(B,d.at(s*.585,5.5,.004)+V3(0,0,-.005),V3(0,.05,-1),.074,.044,41,False,.016,.005)
        for x in(-.055,.055): vent(B,d.at(x,5.5,.004)+V3(0,0,-.005),V3(0,.05,-1),.092,.044,41,False,.016,.005)
        # radio and heater hang under the shelf
        f=lambda x,y,z=0.:V3(x,y,zd-.010+z);m=V3(0,.06,-1);rbox(B,f(0,.960,.055),(.246,.150,.120),27,.010,None,2);screen_pic(B,f(0,.990,-.010),m,.206,'radio_n1',41,.010,.005);screen_pic(B,f(0,.925,-.0085),m,.206,'clima_slide',41,.008,.004)
        for x in(27,201): knob(B,f((x-114)*.206/228,.990+(28-24)*.206/228,-.0105),m,.0125,.012,41,41)
        # front seats stand on the boxes over the wheels, third row, plain roof with the handle
        for s in(-1,1): rbox(B,(s*.35,.535,.640),(.50,.260,.62),28,.020)
        K.bench(B,.78,-1.12,1.12,cloth='seat2',plain=32)
        for z in(-.40,-1.10): rbox(B,(0,.52,z),(1.05,.22,.34),28,.010)
        d.patch(B,.10,.60,1.7,2.8,.0025,27,8,3,41)
    C['make']=make;return C
# ------------------------------------------------------------------ Lochin
def onix(sh):
    """screen that stands free on the dashboard, two wide vents under it, dials with a display between them, light band across the car"""
    top=.968;zd=.710;hx=-.365;C=dict(eye=(hx,1.203,-.050),hub=(hx,.862,.474),tilt=24,seat=(hx,.568,-.130),floor=.23,wall=1.14,back=-1.22,cowl=.65,sill=.345,cloth='seat',plain=31,seatback=27,rear=(.54,-1.02,1.32),rooftop=1.45,wmax=.86,mirror=(0,1.322),pillar=29,
        belt=line([-1.0,-.6,-.4,0,.2,.4,.6,.8],[1.058,1.042,1.030,1.002,.99,.98,.962,.98]),cardcells=[41,27,27,31,28,28,28,27,27,27],insert='seat',armcell=27,pocket=27,vis=(1.368,.24,11),stackend=(.520,.61),concell=27,contop=.450,gear=.33,conback=-.32,floorw=.74,tunnel=(.10,.11))
    C['doorz']=(.70,-.181,-1.07);C['cardfront']=.84
    C['dash']=dict(top=top,z=zd,wall=1.14,low=.62,sweep=.045,hz=.90,bump=lambda x:-.012*min(1,max(0,(abs(x)-.12)/.45))**2,face=[(.026,.004),(.058,.018),(.068,.006),(.118,.000),(.128,.008),(.250,.026),(.335,.050),(.378,.10)],cells=[27,27,27,27,27,41,33,29,33,27,27,41,6])
    C['linerline']=h=1.335;C['liner']=lambda m,n,h=h:30 if m[1]>h else 29
    C['wheel']=dict(rim=.183,pad=(.070,.052),square=2.6,wide=.08,spokes=[(94,.050,.034,36),(266,.050,.034,36),(180,.078,.056,33)],swy=.004,mark=.002)
    R=tilt(17);c=V3(hx,top-.056,zd-.020);n=-R[:,2];w=.312;k=w/452;dial=lambda px,py,z=0.:c+R@V3((px-226)*k,(75-py)*k,z)
    C['needles']=[dict(kind='rpm',at=tuple(dial(78,77,-.004)),tilt=17,zero=-128,full=128,top=8000,len=.041),dict(kind='speed',at=tuple(dial(374,77,-.004)),tilt=17,zero=-128,full=128,top=220,len=.041)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        hood(B,hx,top-.128,.388,.172,zd-.078,zd+.105,27,41,.012,(3.8,2.7),.050);rbox(B,c+R@V3(0,0,.012),(w+.020,.112,.022),41,.004,R);pic(B,c,n,w,w*150/452,'clus_modern');lip(B,hx,top,zd,.370)
        for px in(78,374): lathe(B,dial(px,77),n,[(.0525,-.001),(.0520,.005),(.0502,.0056),(.0492,.0006)],[33,40,41],30)
        # the free screen, vents, knobs, open tray
        L=tilt(12);g=lambda x,y,z=0.:V3(0,top+.022,zd-.030)+L@V3(x,y,z);m=-L[:,2];rbox(B,g(0,-.004,.030),(.120,.090,.050),27,.012,L,2);screen_pic(B,g(0,0,0),m,.214,'screen_map',36,.014,.010,.006)
        L2=tilt(9);y0=top-.106;f=lambda x,y,z=0.:V3(0,y0,zd-.030)+L2@V3(x,y,z);q=-L2[:,2];rbox(B,f(0,-.055,.050),(.268,.210,.110),27,.020,L2,3)
        for s in(-1,1): vent(B,f(s*.0660,.010,-.0055),q,.108,.040,33,False,.016,.005)
        rbox(B,f(0,-.028,-.005),(.044,.016,.010),39,.004,L2);rbox(B,f(-.060,-.028,-.004),(.060,.014,.008),41,.003,L2);rbox(B,f(.060,-.028,-.004),(.060,.014,.008),41,.003,L2)
        at=screen_pic(B,f(0,-.078,-.0070),q,.212,'clima_spark',36,.008,.004)
        for x in(38,114,190): knob(B,at(x,35),q,.0195,.017,41,33)
        rbox(B,(0,top-.262,zd+.010),(.236,.100,.10),27,.016);rbox(B,(0,top-.258,zd-.041),(.200,.060,.012),6,.006);rbox(B,(-.05,top-.236,zd-.046),(.016,.008,.006),33,.002)
        for s in(-1,1): vent(B,d.at(s*.640,7.4,.004)+V3(0,0,-.006),unit(V3(-s*.14,.08,-1)),.100,.050,33,False,.018,.005)
        d.patch(B,.170,.660,9.12,10.95,.006,27,10,4,41);rbox(B,d.at(.42,9.4,.012),(.105,.020,.014),41,.005)
        p=d.at(-.60,9.5,.004);v=unit(V3(.05,.14,-1));rbox(B,p+V3(0,0,.004),(.096,.059,.014),41,.004,basis(v));pic(B,p+V3(0,0,-.0045),v,.088,.0513,'lights')
    C['make']=make;return C
# ------------------------------------------------------------------ Legenda 3
def nexia3(sh):
    """round vents everywhere, two of them over the radio in the silver middle, three round instruments, silver panel in front of the passenger"""
    top=.985;zd=.675;hx=-.35;C=dict(eye=(hx,1.212,-.095),hub=(hx,.874,.435),tilt=24,seat=(hx,.577,-.175),floor=.24,wall=1.105,back=-1.22,cowl=.65,sill=.345,cloth='seat',plain=31,seatback=27,rear=(.54,-1.04,1.30),rooftop=1.452,wmax=.86,mirror=(0,1.330),pillar=29,
        belt=line([-1.2,-.8,-.4,0,.2,.4,.6,.8],[1.06,1.042,1.028,1.012,1.0,.99,.982,1.0]),cardcells=[41,27,27,28,28,28,28,28,28,28],insert='seat2',armcell=27,pocket=27,vis=(1.368,.20,11),stackend=(.530,.575),concell=27,contop=.460,gear=.29,conback=-.36,floorw=.74,tunnel=(.10,.11))
    C['doorz']=(.700,-.278,-1.07);C['cardfront']=.82
    C['dash']=dict(top=top,z=zd,wall=1.105,low=.62,sweep=.03,hz=.86,rise=.070,bump=lambda x:-.014*min(1,max(0,(abs(x)-.12)/.45))**2,face=[(.030,.006),(.042,.014),(.128,.022),(.140,.010),(.152,.006),(.268,.022),(.345,.045),(.388,.10)],cells=[27,27,27,27,27,41,33,41,27,28,28,41,6])
    C['linerline']=h=1.335;C['liner']=lambda m,n,h=h:30 if m[1]>h else 29
    C['wheel']=dict(rim=.185,pad=(.074,.058),square=2.5,spokes=[(97,.052,.036,41),(263,.052,.036,41),(180,.080,.060,33)],swy=.006,mark=.002)
    R=tilt(19);c=V3(hx,top-.058,zd-.022);n=-R[:,2];w=.326;k=w/440;dial=lambda px,py,z=0.:c+R@V3((px-220)*k,(72-py)*k,z)
    C['needles']=[dict(kind='rpm',at=tuple(dial(66,72,-.004)),tilt=19,zero=-128,full=128,top=8000,len=.035),dict(kind='speed',at=tuple(dial(220,72,-.004)),tilt=19,zero=-128,full=128,top=220,len=.043)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        hood(B,hx,top-.130,.402,.182,zd-.080,zd+.105,27,41,.014,(2.6,2.2),.055);rbox(B,c+R@V3(0,0,.012),(w+.022,.114,.022),41,.004,R);pic(B,c,n,w,w*144/440,'clus_gentra');lip(B,hx,top,zd,.382)
        for px,r in((66,58),(220,69),(374,58)): r*=k;lathe(B,dial(px,72),n,[(r+.0035,-.001),(r+.003,.006),(r+.0008,.0066),(r-.0012,.0006)],[33,40,41],30)
        L=tilt(9);y0=top-.130;f=lambda x,y,z=0.:V3(0,y0,zd-.030)+L@V3(x,y,z);m=-L[:,2];rbox(B,f(0,-.028,.050),(.252,.330,.110),33,.034,L,4);rbox(B,f(0,-.024,.0455),(.230,.306,.110),27,.026,L,3)
        for s in(-1,1): rvent(B,f(s*.0560,.082,-.0175),m,.0395,33)
        rbox(B,f(0,.128,-.0095),(.034,.012,.008),39,.003,L);screen_pic(B,f(0,-.004,-.0125),m,.196,'radio_n2',41,.008,.004);at=screen_pic(B,f(0,-.086,-.0115),m,.196,'clima_n2',27,.006,.003)
        for x in(40,114,188): knob(B,at(x,42),m,.0205,.018,33,33)
        rbox(B,f(0,-.146,-.0095),(.120,.024,.008),41,.004,L);rbox(B,(0,top-.345,zd+.010),(.230,.10,.10),27,.016);rbox(B,(0,top-.342,zd-.041),(.192,.062,.012),6,.006)
        for s in(-1,1): rvent(B,d.at(s*.622,6.5,.006),unit(V3(-s*.18,.10,-1)),.040,33)
        d.patch(B,.165,.655,9.12,10.95,.006,28,10,4,41);rbox(B,d.at(.41,9.4,.012),(.105,.022,.014),41,.005)
        p=d.at(-.60,9.5,.004);v=unit(V3(.05,.14,-1));rbox(B,p,(.100,.044,.014),41,.004,basis(v))
        for i in(-1,0,1): rbox(B,p+V3(i*.029,0,-.008),(.024,.030,.006),27,.003,basis(v))
    C['make']=make;return C
CARS=dict(spark=spark,nexia2=nexia2,cobalt=cobalt,gentra=gentra,lacetti=lacetti,nexia1=nexia1,damas=damas,onix=onix,nexia3=nexia3)
# ------------------------------------------------------------------ cars whose model brought a good inside: only pictures, hands and a wheel that turns around its middle
# pictures: name, centre, tilt (0 = upright, towards the driver), width, rim. hands: kind, picture number, pixel, length
KEEP=dict(
    zeekr=dict(eye=(-.385,1.205,-.030),pics=[('ev',(-.3785,1.0412,.6862),12.8,.196),('map_in',(-.001,1.0277,.5918),8.3,.345,(-.069,.144,-.987))],hands=[],digits=(0,(105,58),46),mark=(0,.0,.026)),
    chazor=dict(eye=(-.375,1.18,-.020),pics=[('ev',(-.389,1.028,.7085),18,.188),('map_in',(.0,1.042,.6530),18,.334)],hands=[],digits=(0,(105,58),46),mark=(0,.0,.024)),
    yuanup=dict(eye=(-.370,1.270,.000),pics=[('ev',(-.4005,1.0265,.7075),0,.197),('map_in',(.001,1.013,.598),15,.250)],hands=[],digits=(0,(105,58),46),mark=(0,.004,.024)),
    malibu2=dict(eye=(-.390,1.165,-.020),pics=[('clus_modern',(-.4055,.963,.7680),18.7,.292),('screen_map',(0,.9435,.7265),29.2,.182)],hands=[('rpm',0,(78,77),8000),('speed',0,(374,77),220)]),
    equinox=dict(eye=(-.360,1.340,-.040),pics=[('clus_modern',(-.368,1.063,.6800),5.7,.274),('screen_map',(0,1.0775,.6452),39.7,.206)],hands=[('rpm',0,(78,77),8000),('speed',0,(374,77),220)]),
    tracker=dict(eye=(-.350,1.250,-.100),pics=[],on=('clus_tracker',(-.3465,1.0335,.6010),6.9,.251),hands=[('rpm',-1,(96,97),8000),('speed',-1,(351,97),220)]))
