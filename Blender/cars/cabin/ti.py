"""Tico: small grey dashboard with a square hood over three dials, sliders and radio in the middle, open tray in front of the passenger, two-spoke wheel, manual lever, window winders.
No photo of the real inside could be opened: the layout is my own guess from general knowledge of the car, and the parts come from the Damas of the same maker and years"""
from co import *
from on import place
import cars
def tico(sh):
    C=cars.nexia10(sh);hx=-.32;C.update(eye=(hx,1.135,-.075),hub=(hx,.812,.418),tilt=30,seat=(hx,.500,-.155),floor=.228,cowlclean=True,wall=.83,back=-1.02,cowl=.58,sill=.27,cloth='seat2',insert=32,plain=28,seatback=28,rear=(.500,-.86,1.06),rooftop=1.352,wmax=.72,mirror=(0,1.245),pillar=28,carpet=34,
        belt=line([-1.2,-.8,-.4,0,.4,.6,.8],[.93,.925,.915,.905,.885,.878,.885]),concell=28,armcell=28,pocket=28,contop=.375,gear=.265,conback=-.30,floorw=.60,tunnel=(.10,.10),stackend=(.460,.50),lever='manual',surround=28,conw=.14,seats=dict(w=.44),visx=.29)
    C['doorz']=(.690,-.150,-.78);C['cardfront']=.70
    C['dash']=dict(C['dash'],top=.900,z=.655,wall=.93,low=.55,cells=[27]*8+[28]*4+[6])
    C['wheel']=dict(rim=.182,rimcell=27,pad=(.085,.046),square=2.6,spokes=[(108,.072,.046,27),(252,.072,.046,27)],padcell=27,mark=.002,switches=False)
    R=tilt(20);c=V3(hx,.850,.612);w=.232;k=w/220;dial=lambda px,py,z=0.:c+R@V3((px-110)*k,(55-py)*k,z)
    C['needles']=[dict(kind='speed',at=tuple(dial(110,58,-.0035)),tilt=20,zero=-128,full=128,top=140,len=.040)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;W=.600;zf=lambda x,y:np.interp(y,[.54,.70,.94],[.545,.562,.590])+.8*np.maximum(0,np.abs(x)-.46)**2
        edge=S([(-W,.700,.02),(-W,.862,.02),(-.470,.866,.02),(-.446,.922,.03),(-.194,.922,.03),(-.170,.866,.02),(W,.862,.02),(W,.700,.02),(.128,.694,.02),(.118,.545,.012),(-.118,.545,.012),(-.128,.694,.02)],4)
        inst=S([(-.437,.785,.012),(-.437,.890,.02),(-.418,.906,.02),(-.222,.906,.02),(-.203,.890,.02),(-.203,.785,.012)],4)
        vs=[box(-.108,-.005,.800,.848,.005,2),box(.005,.108,.800,.848,.005,2),box(-.578,-.500,.796,.846,.005,2),box(.500,.578,.796,.846,.005,2)];ht=box(-.102,.102,.732,.784,.005,2);rd=box(-.100,.100,.660,.712,.005,2);tr=box(-.095,.095,.578,.640,.008,2);shf=box(.150,.560,.722,.776,.008,3)
        panel(B,edge,[inst,*vs,ht,rd,tr,shf],zf,28,back=.10,edge=.006);visor(B,edge,zf,27,hx,.15,.885,.030,p=8,at=.83)
        bot=lambda x,y:c[2]-.004+(y-c[1])*math.tan(math.radians(20));well(B,inst,zf,bot,41,41,.004);pic(B,c,-R[:,2],w,w*110/220,'clus_damas');rbox(B,c+R@V3(0,0,.010),(w+.04,.170,.016),41,.004,R,0);lathe(B,dial(110,58),-R[:,2],[(.0492,-.001),(.0487,.004),(.0472,.0045),(.0462,.0006)],[41,40,41],28)
        for i,q in enumerate(vs): airvent(B,q,zf,28,.2 if i==2 else -.2 if i==3 else 0,41)
        Q=slope(zf,0,.72)
        for q,nm,ww,hh in((ht,'clima_slide',.196,.046),(rd,'radio_n1',.192,.046)):
            m=q.mean(0);r_=nm[0]=='r';well(B,q,zf,.003 if r_ else .009,41,28,.003);p=place(zf,*m,-.001 if r_ else .007);rbox(B,p+Q[:,2]*.004,(np.ptp(q[:,0])-.002,np.ptp(q[:,1])-.002,.008),41,.001,Q,0);pic(B,p-Q[:,2]*.0006,-Q[:,2],ww,hh,nm)
            if r_: [turnknob(B,p+Q@V3((x-114)*ww/228,-.0005,-.0008),-Q[:,2],.0115,h=.010) for x in(27,201)]
            else: turnknob(B,p+Q@V3((198-114)*ww/220,-.001,-.0008),-Q[:,2],.0125)
        for q,e in((shf,.10),(tr,.06)): well(B,q,zf,e,6,28,.005);B.add(lift(sheet(q,[]),lambda x,y,e=e:zf(x,y)+e-.004),6,face=(.2,1.2,0))
        for i in(0,1,2): p=place(zf,-.560+.036*i,.748,-.0005);rbox(B,p,(.030,.034,.006),41,.002,Q);rbox(B,p+Q@V3(0,-.009,-.0034),(.016,.004,.0008),37 if i==1 else 40,.0002,Q)
        p=place(zf,.300,.835,-.0008);rbox(B,p,(.260,.0016,.002),6,.0003,Q)
        lathe(B,V3(-.075,.616,float(zf(-.075,.616))+.0),-Q[:,2],[(.0,.0),(.0,.0)],[41],6) if 0 else None
    C['make']=make;return C
if not hasattr(cars,'nexia10'): cars.nexia10=cars.nexia1 if cars.nexia1.__module__=='cars' else cars.nexia1
cars.CARS['tico']=tico
