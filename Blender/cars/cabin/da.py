"""Damas after a photo of the real car: grey angular dashboard, upright air vents beside the heater, radio under it, lid and two open trays in front of the passenger, window winders"""
from co import *
import cars
def damas(sh):
    C=cars.damas0(sh);hx=-.33;C.update(plain=35,seatback=28,concell=28,lever='manual',surround=28,pillar=29,carpet=34)
    C['dash']=dict(C['dash'],cells=[28]*13+[6]);C['wheel']=dict(rim=.190,rimcell=35,pad=(.092,.046),square=2.3,wide=-.10,spokes=[(103,.080,.052,35),(257,.080,.052,35),(180,.078,.044,35)],padcell=35,mark=.004,switches=False)
    R=tilt(24);c=V3(hx,1.112,1.292);w=.236;k=w/220;dial=lambda px,py,z=0.:c+R@V3((px-110)*k,(55-py)*k,z)
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;W=.640;zf=lambda x,y:np.interp(y,[.86,1.0,1.20],[1.236,1.248,1.268])+.9*np.maximum(0,np.abs(x)-.50)**2
        edge=S([(-W,.932,.02),(-W,1.135,.02),(-.485,1.140,.02),(-.455,1.186,.03),(-.205,1.186,.03),(-.175,1.140,.02),(W,1.135,.02),(W,.932,.02),(.175,.926,.02),(.165,.868,.012),(-.110,.868,.012),(-.122,.926,.02)],4)
        inst=S([(-.449,1.040,.012),(-.449,1.150,.02),(-.425,1.168,.02),(-.235,1.168,.02),(-.211,1.150,.02),(-.211,1.040,.012)],4)
        vs=[box(-.620,-.562,1.018,1.108,.004,2),box(-.108,-.058,1.024,1.110,.004,2),box(.132,.182,1.024,1.110,.004,2),box(.568,.622,1.018,1.108,.004,2)];ht=box(-.044,.118,1.030,1.108,.006,2);rd=box(-.062,.136,.952,1.004,.005,2);sh_=[box(.198,.352,.948,.990,.006,2),box(.366,.552,.948,.990,.006,2)]
        panel(B,edge,[inst,*vs,ht,rd,*sh_],zf,28,back=.10,edge=.006);visor(B,edge,zf,28,hx,.15,1.155,.028,p=8,at=1.10)
        bot=lambda x,y:c[2]-.004+(y-c[1])*math.tan(math.radians(24));well(B,inst,zf,bot,41,41,.004);pic(B,c,-R[:,2],w,w*110/220,'clus_damas');rbox(B,c+R@V3(0,0,.010),(w+.04,.170,.016),41,.004,R,0);lathe(B,dial(110,58),-R[:,2],[(.0500,-.001),(.0495,.004),(.0480,.0045),(.0470,.0006)],[41,40,41],28)
        for i,q in enumerate(vs): airvent(B,q,zf,28,.2 if i==0 else -.2 if i==3 else 0,28,turn=True);m=q.mean(0);[rbox(B,place(zf,m[0]+x,m[1],.006),(.0025,.082,.004),28,.0006) for x in(-.013,0,.013)]
        Q=slope(zf,.04,1.06)
        for q,nm,ww,hh in((ht,'clima_slide',.152,.056),(rd,'radio_n1',.190,.0455)):
            m=q.mean(0);well(B,q,zf,.010 if nm[0]=='c' else .003,41,28,.003);p=place(zf,*m,.008 if nm[0]=='c' else -.001);rbox(B,p+Q[:,2]*.004,(np.ptp(q[:,0])-.002,np.ptp(q[:,1])-.002,.008),41,.001,Q,0);pic(B,p-Q[:,2]*.0006,-Q[:,2],ww,hh,nm)
            if nm[0]=='c': turnknob(B,p+Q@V3((198-114)*ww/220,-.001,-.0008),-Q[:,2],.0135)
            else: turnknob(B,p+Q@V3((27-114)*ww/228,-.0005,-.0008),-Q[:,2],.0115,h=.010)
        for q in sh_: well(B,q,zf,.070,6,28,.004);B.add(lift(sheet(q,[]),lambda x,y:zf(x,y)+.066),6,face=(.3,1.4,0))
        # square switches beside the instruments, two buttons and the ashtray under the radio
        def key(x,y,w_,h_,cell=41,lamp=False):
            p=place(zf,x,y,-.0005);rbox(B,p,(w_,h_,.006),cell,.002,Q)
            if lamp: rbox(B,p+Q@V3(0,-h_*.26,-.0034),(w_*.55,h_*.14,.0008),37,.0002,Q)
        for y,l in((1.088,False),(1.042,True)): key(-.538,y,.028,.036,41,l);key(-.186,y,.034,.036,41,l)
        for y in(1.086,1.044): key(-.490,y,.046,.036)
        for x in(-.074,-.030): key(x,.900,.034,.034,41,x<-.05)
        lathe(B,place(zf,-.030,.900,-.004),-Q[:,2],[(.0125,0),(.012,.006),(0,.0065)],[41,41],16)
        p=place(zf,.072,.900,-.001);rbox(B,p,(.132,.040,.008),28,.004,Q,2);rbox(B,p+Q@V3(0,.013,-.004),(.110,.008,.004),27,.001,Q)
        # lid in front of the passenger that stands above the dashboard
        lid=S([(.200,1.022,.006),(.200,1.150,.008),(.545,1.150,.008),(.545,1.022,.006)],2);zl=lambda x,y:zf(x,y)-.008;panel(B,offset(lid,.003),[],lambda x,y:zf(x,y)-.0008,6,back=.003,edge=.0005);panel(B,lid,[],zl,28,back=.17,edge=.004);T=[(.200,1.153),(.545,1.153)]
        B.add(quads(np.array([[(x,1.1535,float(zl(x,1.15))+.004),(x,1.158,1.44)] for x in(.200,.545)])),28,face=(.37,3,1.2));rbox(B,V3(.372,1.156,1.300),(.075,.006,.030),27,.002)
        rbox(B,(0,.800,1.30),(.215,.150,.09),28,.010);rbox(B,(0,.806,1.253),(.170,.105,.010),6,.006)
        # front seats stand on the boxes over the wheels, third row
        for s in(-1,1): rbox(B,(s*.35,.535,.640),(.50,.260,.62),28,.020)
        K.bench(B,.78,-1.12,1.12,cloth='seat2',plain=35)
        for z in(-.40,-1.10): rbox(B,(0,.52,z),(1.05,.22,.34),28,.010)
    C['make']=make;return C
from on import place
if not hasattr(cars,'damas0'): cars.damas0=cars.damas
cars.CARS['damas']=damas
