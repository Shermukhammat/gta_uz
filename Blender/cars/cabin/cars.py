"""What the inside of each car looks like. One function per car: it gets the body (Shell) and returns the numbers and a make(I, D, sh, C)
that puts parts into I (the inside) and D (the card of the driver's door). Unity axes: x right, y up, z forward, metres."""
import math,numpy as np
from shape import *
from atlas import BOX
import cabin as K
E3=V3(0,0,-1)
class Dash:
    """The dashboard: one profile from the windscreen down to the feet, carried from door to door, both ends cut by the body."""
    def __init__(s,sh,d):
        s.sh,s.d=sh,d;xs=np.linspace(0,.60,7);q=[sh.screen(x) for x in xs];ok=[(x,*p) for x,p in zip(xs,q) if p];x=np.array([o[0] for o in ok]);A=np.c_[np.ones(len(x)),x**2,x**4];s.gz=np.linalg.lstsq(A,np.array([o[1] for o in ok]),rcond=None)[0];s.gy=np.linalg.lstsq(A,np.array([o[2] for o in ok]),rcond=None)[0]
        s.W=sh.half(d['top']-.03,d['z']+.02)-.006;s.hw={}
        for sd in(-1,1): s.hw[sd]=np.array([max(.3,min(sh.half(y,min(z,d.get('hz',.95)),sd),s.W+.12))-.007 for y,z in s.prof(s.W)])
        for sd in(-1,1): h=s.hw[sd];h[1:-1]=(h[:-2]+2*h[1:-1]+h[2:])/4
    def prof(s,x):
        """(y, z) from the glass to the wall behind the feet"""
        d=s.d;p=np.array([1,x*x,x**4]);zg,yg=float(s.gz@p)-.012,float(s.gy@p)-.010;u=abs(x)/s.W if hasattr(s,'W') else 0;zb=d['z']+d.get('sweep',.03)*u**3;yt=d['top']+(d['bump'](x) if 'bump' in d else 0);zb-=d['fore'](x) if 'fore' in d else 0;zg=max(zg,zb+.05)
        P=[(min(yg,yt+.03),zg),(lerp(min(yg,yt+.03),yt,.45)+.004,lerp(zg,zb,.42)),(yt,zb+.045),(yt-.0045,zb+.013),(yt-.018,zb)]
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
    for s in(-1,1):                                   # foot of the pillar between the doors
        y0,y1=C['sill']-.02,C['belt'](zb)+.02;q=[]
        for z in(zb+.016,zb-.004,zb-.034,zb-.054): q.append([(s*(sh.half(y,zb-.02,s)-(.062 if zb-.05<z<zb+.01 else .034)),y,z) for y in np.linspace(y0,y1,6)])
        I.add(quads(np.array(q)),C['pillar'],face=(0,.8,zb))
def common(I,D,sh,C):
    C['_dash']=d=Dash(sh,C['dash']);d.skin(I,C['dash']['cells']);K.floor(I,sh,C);K.console(I,C);x,y,z=C['seat']
    for s in(-1,1): K.seat(I,s*abs(x),(y,z),cloth=C['cloth'],plain=C['plain'],back=C['seatback'],**C.get('seats',{}))
    if C.get('rear'): K.bench(I,*C['rear'],cloth=C['cloth'],plain=C['plain'])
    doors(I,D,sh,C);K.pedals(I,x,C['floor']+.10,C['wall']-.13);K.mirror(I,sh,*C['mirror'],aim=C['eye']);K.visors(I,sh,C);return d
# ------------------------------------------------------------------ Chaqqon
def spark(sh):
    """round instrument on the steering column, silver centre with upright vents, a band in the colour of the car"""
    top=.990;C=dict(eye=(-.33,1.245,-.10),hub=(-.308,.9705,.3586),tilt=29.9,seat=(-.33,.635,.02),floor=.27,wall=1.02,back=-1.15,cowl=.62,sill=.36,cloth='seat',plain=31,seatback=27,rear=(.60,-.86,1.10),rooftop=1.47,mirror=(0,1.335),pillar=29,
        belt=lambda z:float(np.interp(z,[-1.1,-.8,-.4,0,.2,.4,.60],[1.12,1.10,1.07,1.01,.98,.957,.985])),cardcells=[41,28,28,28,28,28,28,28,28,28],insert=None,armcell=27,pocket=27,vis=(1.368,.33,15),stackend=(.545,.50),concell=27,contop=.475,gear=.30,conback=-.30,floorw=.66,tunnel=(.10,.10))
    C['doorz']=(.585,-.244,-1.02);C['cardfront']=.765
    C['dash']=dict(top=top,z=.600,wall=1.02,low=.62,sweep=.035,bump=lambda x:.016*math.exp(-((abs(x)-.36)/.17)**2)-.006,face=[(.034,.012),(.040,.017),(.128,.022),(.136,.013),(.150,.008),(.250,.018),(.330,.040),(.372,.090)],cells=[27,27,27,27,41,41,0,41,28,28,28,41,6])
    C['liner']=lambda m,n:30 if m[1]>1.345 else 29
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
    """hooded cluster with two dials, two vents in the middle over radio and three knobs, dark above and light grey below"""
    top=.902;hx=-.36;C=dict(eye=(-.36,1.135,-.155),hub=(-.36,.7942,.3844),tilt=24,seat=(-.36,.5,-.235),floor=.17,wall=1.06,back=-1.25,cowl=.60,sill=.27,cloth='seat2',plain=32,seatback=28,rear=(.47,-1.12,1.24),rooftop=1.36,wmax=.84,mirror=(0,1.258),pillar=29,
        belt=lambda z:float(np.interp(z,[-1.2,-.8,0,.4,.62,.8],[.905,.892,.862,.842,.835,.86])),cardcells=[41,28,28,28,29,28,28,28,29,29],insert=32,armcell=28,pocket=28,vis=(1.288,.12,9),stackend=(.470,.52),concell=28,contop=.395,gear=.235,conback=-.42,floorw=.72,tunnel=(.11,.12))
    C['doorz']=(.72,-.262,-1.10)
    C['dash']=dict(top=top,z=.625,wall=1.06,low=.55,sweep=.02,hz=.8,face=[(.030,.006),(.110,.018),(.122,.006),(.136,.000),(.150,.004),(.270,.020),(.345,.045),(.385,.10)],cells=[27,27,27,27,27,27,41,27,29,29,29,41,6])
    C['liner']=lambda m,n:30 if m[1]>1.245 else 29
    C['wheel']=dict(rim=.187,pad=(.082,.056),square=3.4,wide=.05,spokes=[(76,.040,.032,41),(284,.040,.032,41),(128,.042,.030,41),(232,.042,.030,41)],mark=.004,switches=False)
    R=tilt(19);c=V3(hx,.846,.602);n=-R[:,2];w=.315;k=w/430;dial=lambda px,py,z=0.:c+R@V3((px-215)*k,(75-py)*k,z)
    C['needles']=[dict(kind='rpm',at=tuple(dial(98,76,-.004)),tilt=19,zero=-128,full=128,top=8000,len=.040),dict(kind='speed',at=tuple(dial(332,76,-.004)),tilt=19,zero=-128,full=128,top=200,len=.040)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        hood(B,hx,.772,.392,.180,.545,.730,27,41,.014,(3.6,2.6),.055);rbox(B,c+R@V3(0,0,.012),(w+.022,.122,.022),41,.004,R);pic(B,c,n,w,w*150/430,'dials_n2')
        for px in(98,332): lathe(B,dial(px,76),n,[(.0545,-.001),(.0540,.004),(.0515,.0045),(.0505,.0005)],[33,40,41],30)
        P=np.array([[(hx-.186+.0372*i,.786,.612),(hx-.186+.0372*i,.773,.575),(hx-.186+.0372*i,.764,.548),(hx-.186+.0372*i,.742,.560),(hx-.186+.0372*i,.700,.625)] for i in range(11)]);B.add(quads(P),27,face=(hx,1.0,0),crease=50)
        # middle: two vents, radio, knobs, ashtray
        L=tilt(8);f=lambda x,y,z=0.:V3(0,.775,.600)+L@V3(x,y,z);m=-L[:,2];rbox(B,f(0,-.004,.050),(.244,.262,.110),28,.014,L,3)
        for s in(-1,1): vent(B,f(s*.054,.084,-.0055),m,.090,.060,41,False,.016,.006)
        rbox(B,f(0,.122,-.004),(.030,.012,.010),39,.003,L);screen_pic(B,f(0,.013,-.0085),m,.186,'radio_n2',41,.008,.004);at=screen_pic(B,f(0,-.060,-.0065),m,.186,'clima_n2',28,.006,.003)
        for x in(40,114,188): knob(B,at(x,42),m,.0205,.018,41,41)
        rbox(B,f(0,-.112,-.004),(.120,.026,.012),41,.005,L);rbox(B,(0,.585,.640),(.236,.12,.10),28,.016);rbox(B,(0,.585,.589),(.190,.070,.012),6,.006)
        for s in(-1,1): vent(B,d.at(s*.640,5.5,.004)+V3(0,0,-.006),unit(V3(-s*.12,.05,-1)),.074,.058,41,False,.018,.006)
        d.patch(B,.150,.640,9.15,10.95,.006,29,10,4,41);rbox(B,d.at(.395,9.4,.012),(.110,.022,.014),41,.005);d.patch(B,.16,.56,5.12,5.88,.003,27,8,2,41);d.patch(B,.18,.60,1.6,2.8,.0025,27,8,3,41)
        p=d.at(-.60,9.55,.004);n2=unit(V3(.05,.12,-1));rbox(B,p,(.092,.040,.014),41,.004,basis(n2))
        for i in(-1,0,1): rbox(B,p+V3(i*.027,0,-.008),(.022,.028,.006),27,.003,basis(n2))
    C['make']=make;return C
CARS=dict(spark=spark,nexia2=nexia2)
