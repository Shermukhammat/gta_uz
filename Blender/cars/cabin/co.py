"""Insides after photos of the real cars, part 2. Parts that every one of them uses, then the Cobalt"""
from cars import *
import cars
S=smooth_line
def box(x0,x1,y0,y1,r=.007,q=2): return S([(x0,y0,r),(x0,y1,r),(x1,y1,r),(x1,y0,r)],q)
def slope(zf,x,y): return tilt(math.degrees(math.atan2(float(zf(x,y+.02)-zf(x,y-.02)),.04)))
def airvent(B,q,zf,cell,aim=0,rim=41,name='vent',deep=.026,turn=False):
    m=q.mean(0);w,h=np.ptp(q,0);z=float(zf(*m));well(B,q,zf,deep,41,rim,.003);n=unit(V3(aim,.10,-1));pic(B,V3(m[0],m[1],z+.008),n,(h if turn else w)-.003,(w if turn else h)-.003,name,**(dict(up=V3(1,0,0)) if turn else {}))
def visor(B,edge,zf,cell,hx,wide,y0,far=.036,back=.13,over=.010,p=4,at=.80):
    """the soft top that comes out over the instruments"""
    brow=lambda x,y:zf(x,y)+.003-far*np.exp(-((x-hx)/wide)**p)*np.clip((y-y0)/.05,0,1);o=np.clip((edge[:,1]-at)/.05,0,1)*over+.006;panel(B,offset(edge,o),[offset(edge,-.0005)],brow,cell,back=back,edge=.008);well(B,offset(edge,-.0005),brow,lambda x,y:zf(x,y)+.004,cell)
def turnknob(B,p,n,r,face=41,ring=41,mark=40,h=.015,turn=0):
    Q=basis(n);lathe(B,p,n,[(r*1.14,-.001),(r*1.12,.0015),(r,.002),(r*.95,h*.8),(r*.86,h),(0,h*1.02)],[6,6,ring,ring,face],22);a=math.radians(turn);d=Q[:,0]*math.sin(a)+Q[:,1]*math.cos(a);rbox(B,np.asarray(p)+unit(n)*(h*1.03)+d*r*.62,(r*.12,r*.34,.0012),mark,.0002,Q)
def handle(B,p,w=.10,cell=28,inn=41,h=.024):
    Q=basis(unit(V3(0,-.05,-1)));rbox(B,p,(w,h,.010),cell,.005,Q,2);rbox(B,p+Q@V3(0,.003,-.005),(w*.80,h*.42,.006),inn,.003,Q,2)
def cobalt(sh):
    C=cars.cobalt0(sh);hx=-.35;C.update(plain=28,seatback=28,concell=28,armcell=28,pocket=28,lever='manual',surround=28,pillar=35,cloth='seat_n2',insert='seat_n2',carpet=34)
    C['dash']=dict(C['dash'],cells=[35]*8+[28]*4+[6])
    C['wheel']=dict(rim=.186,rimcell=28,pad=(.066,.072),square=3.4,wide=.14,spokes=[(97,.082,.050,28),(263,.082,.050,28),(158,.044,.040,28),(202,.044,.040,28)],mark=.026,padcell=28,switches=False)
    R=tilt(19);c=V3(hx,.884,.688);n=-R[:,2];w=.302;k=w/420;dial=lambda px,py,z=0.:c+R@V3((px-210)*k,(71-py)*k,z)
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        zf=lambda x,y:np.interp(y,[.53,.64,.815,.90,1.0],[.590,.612,.640,.652,.668])+1.2*np.maximum(0,-(x+.54))**2+.12*np.maximum(0,x-.10)**2
        edge=S([(-.725,.790,.02),(-.725,.905,.02),(-.60,.930,.05),(-.535,.965,.06),(-.350,.984,.12),(-.175,.965,.05),(-.120,.952,.02),(.120,.952,.03),(.40,.944,.10),(.725,.905,.03),(.725,.765,.02),(.40,.745,.05),(.150,.722,.02),(.120,.715,.02),(-.120,.715,.02),(-.155,.775,.03),(-.56,.780,.03)],5)
        inst=S([(-.500,.826,.045),(-.503,.905,.045),(-.440,.944,.05),(-.260,.944,.05),(-.197,.905,.045),(-.200,.826,.045)],6)
        stack=S([(-.138,.950,.02),(.138,.950,.02),(.134,.855,.05),(.118,.722,.02),(-.118,.722,.02),(-.134,.855,.05)],5)
        shelf=S([(.150,.738,.006),(.150,.758,.004),(.38,.800,.10),(.590,.822,.012),(.590,.778,.02),(.40,.756,.08)],4)
        v3=box(-.690,-.625,.815,.885,.012,3);v4=box(.598,.672,.830,.890,.012,3)
        panel(B,edge,[inst,offset(stack,-.012),shelf,v3,v4],zf,35,back=.10,edge=.005);visor(B,edge,zf,35,hx,.20,.925,.040,p=6,at=.86)
        bot=lambda x,y:c[2]-.004+(y-c[1])*math.tan(math.radians(19));well(B,inst,zf,bot,41,28,.006);pic(B,c,n,w,w*142/420,'clus_cobalt');rbox(B,c+R@V3(0,0,.010),(w+.06,.150,.016),41,.004,R,0)
        lathe(B,dial(74,71),n,[(.0540,-.001),(.0535,.006),(.0515,.0066),(.0500,.0008)],[41,40,41],30)
        well(B,shelf,zf,.090,6,27,.004);B.add(lift(sheet(shelf,[]),lambda x,y:zf(x,y)+.085),6,face=(.4,1,-2))
        airvent(B,v3,zf,28,.25,27);airvent(B,v4,zf,28,-.25,27)
        # middle: one satin piece with two air vents, buttons and the radio
        zs=lambda x,y:zf(x,y)-.010;va=box(-.112,-.010,.892,.932,.008,3);vb=box(.010,.112,.892,.932,.008,3);rad=box(-.092,.092,.738,.842,.005,2);bt=[box(-.108,-.052,.863,.880,.007,3),box(-.022,.022,.861,.882,.004,2),box(.052,.108,.863,.880,.007,3)]
        panel(B,stack,[va,vb,rad,*bt],zs,29,back=.03,edge=.005)
        for v in(va,vb): airvent(B,v,zs,29,0,41)
        for i,q in enumerate(bt): well(B,q,zs,.006,41,27,.0015);panel(B,offset(q,-.002),[],lambda x,y:zs(x,y)+.001,41,back=.006,edge=.0015)
        m=V3(0,.8715,float(zs(0,.8715))-.0005);pic(B,m,-slope(zs,0,.87)[:,2],.022,.0185,'hazard')
        for s in(-1,1): m=V3(s*.080,.8715,float(zs(0,.8715))-.0002);rbox(B,m,(.016,.0022,.0008),40,.0002)
        Q=slope(zs,0,.79);m=V3(0,.790,float(zs(0,.790)));g=lambda a,b,z=0.:m+Q@V3(a,b,z);well(B,rad,zs,.008,41,27,.002);rbox(B,g(0,0,.004),(.180,.100,.012),36,.003,Q,2);pic(B,g(0,-.003,-.0028),-Q[:,2],.138,.0818,'screen_map')
        for s in(-1,1):
            for j in range(5): rbox(B,g(s*.0800,-.034+.0165*j,-.0024),(.011,.0085,.003),41,.001,Q)
        rbox(B,g(0,.0435,-.0024),(.110,.0035,.001),6,.0003,Q)
        # round lower part with the three knobs, lower than the rest
        low=S([(-.118,.718,.01),(.118,.718,.01),(.112,.655,.05),(.070,.592,.06),(-.070,.592,.06),(-.112,.655,.05)],6);zl=lambda x,y:zf(x,y)-.004;panel(B,low,[],zl,28,back=.10,edge=.008)
        L=slope(zl,0,.66);p=lambda x,y:V3(x,y,float(zl(x,y))-.0005)
        for x,y,t in((-.070,.672,-60),(0,.640,15),(.070,.672,60)): turnknob(B,p(x,y),-L[:,2],.0205,turn=t)
        for x in(-.030,.030): lathe(B,p(x,.684),-L[:,2],[(.0092,-.001),(.0088,.003),(0,.0034)],[41,41],16);rbox(B,p(x,.6805)-L[:,2]*.0036,(.005,.0016,.0006),37,.0002,L)
        # darker lower half: knees on the left, glove box on the right
        zu=lambda x,y:zf(x,y)+.010+.35*np.maximum(0,.66-y);kn=S([(-.715,.785,.01),(-.13,.785,.01),(-.128,.655,.02),(-.20,.600,.03),(-.60,.600,.05),(-.715,.660,.05)],4);gl=S([(.128,.735,.01),(.40,.765,.05),(.715,.790,.01),(.715,.660,.05),(.60,.590,.05),(.16,.590,.04)],4)
        for q in(kn,gl): panel(B,q,[],zu,28,back=.09,edge=.008)
        gb=S([(.165,.715,.01),(.40,.738,.05),(.655,.752,.02),(.640,.655,.05),(.585,.615,.04),(.180,.615,.02)],4);panel(B,offset(gb,.003),[],lambda x,y:zu(x,y)-.0004,6,back=.002,edge=.0004);panel(B,gb,[],lambda x,y:zu(x,y)-.004,28,back=.006,edge=.003);handle(B,V3(.43,.712,float(zu(.43,.712))-.006),.10,28)
        # below: tray in front of the lever, light switch, glove box
        rbox(B,(0,.560,.700),(.190,.070,.10),27,.012);rbox(B,(0,.560,.652),(.150,.046,.010),6,.005)
        q=V3(-.635,.735,float(zu(-.635,.735))-.002);nn=unit(V3(.05,.12,-1));rbox(B,q,(.112,.052,.010),41,.006,basis(nn),2);turnknob(B,q+nn*.005+V3(-.026,0,0),nn,.0175)
        for y in(-.011,.011): rbox(B,q+nn*.006+V3(.026,y,0),(.036,.016,.003),27,.002,basis(nn))
    C['make']=make;return C
if not hasattr(cars,'cobalt0'): cars.cobalt0=cars.cobalt
cars.CARS['cobalt']=cobalt
