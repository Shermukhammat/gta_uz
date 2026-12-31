"""Matiz after photos of the real inside (Wikimedia, Daewoo Matiz M150): grey rounded dashboard, silver oval middle with two round air vents, round dials under a half-round hood, lever and cup holders low, patterned seats"""
from co import *
from on import place
import cars
def matiz(sh):
    C=cars.nexia10(sh);hx=-.31;C.update(eye=(hx,1.125,-.10),hub=(hx,.835,.395),tilt=28,seat=(hx,.485,-.20),floor=.215,cowlclean=True,wall=.86,back=-1.02,cowl=.60,sill=.26,cloth='seat_mz',insert=32,plain=28,seatback=28,rear=(.485,-.86,1.04),rooftop=1.395,wmax=.70,mirror=(0,1.265),pillar=28,carpet=34,
        belt=line([-1.2,-.8,-.4,0,.4,.6,.8],[.955,.945,.935,.925,.910,.905,.905]),concell=28,armcell=28,pocket=28,contop=.350,gear=.265,conback=-.30,floorw=.60,tunnel=(.10,.10),stackend=(.440,.48),lever='floor',levertop=.530,surround=28,conw=.14,seats=dict(w=.45),visx=.29)
    C['doorz']=(.690,-.150,-.78);C['cardfront']=.70
    C['dash']=dict(C['dash'],top=.930,z=.655,wall=.95,low=.53,cells=[28]*12+[6])
    C['wheel']=dict(rim=.183,rimcell=27,pad=(.108,.078),square=2.8,wide=.10,spokes=[(100,.095,.060,27),(260,.095,.060,27),(146,.064,.050,27),(214,.064,.050,27)],padcell=27,mark=.002,switches=False)
    R=tilt(20);c=V3(hx,.873,.622);w=.210;k=w/220;dial=lambda px,py,z=0.:c+R@V3((px-110)*k,(55-py)*k,z)
    C['needles']=[dict(kind='speed',at=tuple(dial(110,58,-.0035)),tilt=20,zero=-128,full=128,top=140,len=.036)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;W=.600;zf=lambda x,y:np.interp(y,[.52,.70,.80,.95],[.555,.548,.555,.600])+.95*np.maximum(0,np.abs(x)-.42)**2
        edge=S([(-W,.690,.04),(-W,.880,.05),(-.465,.900,.03),(-.430,.948,.05),(-.310,.970,.08),(-.190,.948,.05),(-.150,.915,.03),(.150,.915,.03),(W,.880,.05),(W,.690,.04),(.150,.680,.03),(.112,.540,.03),(-.112,.540,.03),(-.150,.680,.03)],4)
        inst=S([(-.425,.800,.02),(-.418,.890,.06),(-.310,.938,.08),(-.202,.890,.06),(-.195,.800,.02)],5);dsh=[(-.548,.800,.037),(.548,.800,.037)]
        panel(B,edge,[inst],zf,28,back=.10,edge=.010)
        well(B,inst,zf,lambda x,y:c[2]-.004+(y-c[1])*math.tan(math.radians(20)),41,41,.004);pic(B,c,-R[:,2],w,w*110/220,'clus_damas');rbox(B,c+R@V3(0,0,.010),(w+.05,.180,.016),41,.004,R,0)
        lathe(B,dial(110,58),-R[:,2],[(.0452,-.001),(.0447,.004),(.0432,.0045),(.0422,.0006)],[41,40,41],28)
        # silver ring of the dials
        q=S([(-.436,.796,.02),(-.429,.895,.065),(-.310,.950,.09),(-.191,.895,.065),(-.184,.796,.02)],5);panel(B,q,[inst],lambda x,y:zf(x,y)-.004,33,back=.006,edge=.003)
        # silver middle: wide on top, narrow below
        mid=S([(-.136,.900,.05),(.136,.900,.05),(.146,.800,.05),(.112,.560,.03),(-.112,.560,.03),(-.146,.800,.05)],6);zm=lambda x,y:zf(x,y)-.012+.25*x*x
        ht=box(-.098,.098,.690,.762,.012,3);rd=box(-.096,.096,.628,.680,.004,2);tr=box(-.090,.090,.572,.618,.008,2)
        panel(B,mid,[ht,rd,tr],zm,33,back=.020,edge=.005);Q=slope(zm,0,.72)
        for x in(-.062,.062): rvent(B,place(zm,x,.850,-.007),-slope(zm,x,.850)[:,2],.040,41)
        for i,x in enumerate((-.068,0,.068)):
            p=place(zm,x,.786,-.001);n=-slope(zm,x,.786)[:,2];K_=slope(zm,x,.786);a=np.linspace(0,2*np.pi,20,endpoint=False);rbox(B,p,(.050,.020,.008),41,.0038,K_);rbox(B,p+n*.0044,(.010,.005,.0006),37 if i==1 else 40,.0002,K_)
        well(B,ht,zm,.006,41,33,.003);p=place(zm,0,.726,.004);rbox(B,p+Q[:,2]*.004,(.194,.070,.008),41,.004,Q,0)
        for x in(-.062,0,.062): pp=p+Q@V3(x,.007,-.0005);turnknob(B,pp,-Q[:,2],.0185)
        for x in(-.070,-.024,.024,.070): rbox(B,p+Q@V3(x,-.026,-.001),(.034,.010,.005),6,.002,Q)
        well(B,rd,zm,.003,41,33,.003);p=place(zm,0,.654,-.001);rbox(B,p+Q[:,2]*.004,(.190,.050,.008),41,.001,Q,0);pic(B,p-Q[:,2]*.0006,-Q[:,2],.184,.0445,'radio_n1');[turnknob(B,p+Q@V3((x-114)*.184/228,-.0005,-.0008),-Q[:,2],.0105,h=.010) for x in(27,201)]
        well(B,tr,zm,.07,6,33,.005);B.add(lift(sheet(tr,[]),lambda x,y:zm(x,y)+.066),6,face=(.2,1.2,0))
        # round vents at both ends with the small window vents above
        for x,y,r in dsh: n=-slope(zf,x,y)[:,2];rvent(B,place(zf,x,y,-.007),n,r,41);rbox(B,place(zf,x*1.0,y+.062,-.0005),(.050,.022,.006),41,.0028,slope(zf,x,y+.062));[rbox(B,place(zf,x,y+.062+e,-.004),(.040,.0022,.002),28,.0004,slope(zf,x,y+.062)) for e in(-.005,.001,.007)]
        # airbag lid and glove box on the passenger's side
        def frame(q,ins=.0035,cell=6,dz=-.0004):
            from shapely.geometry import Polygon as PG
            i=np.array(PG(q).buffer(-ins).exterior.coords)[:-1];panel(B,q,[i],lambda x,y:zf(x,y)+dz,cell,back=.002,edge=.0004)
        frame(S([(.185,.880,.03),(.440,.872,.03),(.455,.760,.04),(.200,.748,.03)],5),.0022)
        frame(S([(.175,.728,.02),(.500,.728,.02),(.500,.700,.01),(.175,.700,.01)],4),.0018);pp=place(zf,.335,.714,-.002);rbox(B,pp,(.060,.016,.010),27,.004,slope(zf,.335,.714))
    C['make']=make;return C
if not hasattr(cars,'nexia10'): cars.nexia10=cars.nexia1 if cars.nexia1.__module__=='cars' else cars.nexia1
cars.CARS['matiz']=matiz
from std import wrap
wrap('matiz',cell=28,cloth=32,arm=27,simple=True,stripes='seat_mz',field=[(.10,-.075,.05),(.30,-.050,.06),(.88,-.060,.05),(.93,-.150,.06),(.80,-.300,.08),(.45,-.310,.08),(.16,-.200,.07)],field2=[(.06,-.050,.05),(.62,-.050,.05),(.64,-.180,.06),(.48,-.290,.07),(.14,-.270,.07)],
    open=(.30,-.115),open2=(.20,-.105),wind=(.33,-.345),wind2=(.30,-.345),bar=(.48,.80,-.215),bar2=(.28,.52,-.205),grooves=(-.440,-.460))
