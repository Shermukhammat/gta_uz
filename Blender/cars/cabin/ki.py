"""Kia K5: one glossy panel with the instruments and a wide screen, silver bands with narrow vents under it, wheel with three wide spokes and a flat silver foot"""
from co import *
from on import place,well_of_dials,lower,lightswitch
import cars
def k5(sh):
    C=cars.onix0(sh);hx=-.37;C.update(eye=(hx,1.172,-.060),hub=(hx,.858,.430),tilt=24,seat=(hx,.535,-.140),floor=.215,sill=.330,wall=1.00,back=-1.18,cowl=.62,rear=(.515,-1.00,1.30),rooftop=1.415,wmax=.84,mirror=(0,1.270),pillar=41,cloth=None,insert=27,plain=41,seatback=41,concell=27,armcell=27,pocket=27,carpet=34,cowlclean=True,visorcell=27,
        belt=line([-1.,-.7,-.4,-.1,.1,.3,.5,.7,.9],[1.045,1.030,1.018,1.005,.997,.985,.968,.958,.95]),stackend=(.590,.600),contop=.525,gear=.310,conback=-.34,floorw=.72,tunnel=(.10,.12),conw=.21,visx=.34)
    C['doorz']=(.700,-.181,-1.08);C['cardfront']=.84;C['liner']=lambda m,n:27;C.pop('linerline',None)
    C['dash']=dict(C['dash'],top=.958,z=.680,wall=1.00,low=.60,sweep=.030,bump=lambda x:0.,cells=[27]*8+[27]*4+[6]);C['dash'].pop('hz',None)
    C['wheel']=dict(rim=.183,rimcell=41,pad=(.068,.060),square=2.3,wide=.10,spokes=[(92,.070,.050,36),(268,.070,.050,36),(163,.026,.024,41),(197,.026,.024,41),(180,.016,.030,33)],padcell=27,mark=.004,swy=.004)
    R=tilt(17);c=V3(hx,.906,.655);w=.300;k=w/452;dial=lambda px,py,z=0.:c+R@V3((px-226)*k,(75-py)*k,z)
    C['needles']=[dict(kind='rpm',at=tuple(dial(78,77,-.004)),tilt=17,zero=-128,full=128,top=8000,len=.039),dict(kind='speed',at=tuple(dial(374,77,-.004)),tilt=17,zero=-128,full=128,top=220,len=.039)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;W=.725;zf=lambda x,y:np.interp(y,[.55,.68,.82,.90,1.0],[.575,.598,.618,.630,.648])+.9*np.maximum(0,-(x+.56))**2+.14*np.maximum(0,x-.16)**2
        # soft base from door to door
        base=S([(-W,.800,.02),(-W,.945,.02),(-.60,.955,.04),(.30,.955,.05),(W,.935,.03),(W,.800,.02)],4);inst=S([(-.525,.856,.03),(-.535,.930,.04),(-.480,.968,.04),(-.260,.968,.04),(-.205,.930,.04),(-.215,.856,.03)],6)
        edge=S([(-W,.800,.02),(-W,.945,.02),(-.600,.955,.04),(-.555,.985,.05),(-.480,.995,.05),(-.260,.995,.05),(-.175,.985,.05),(-.120,.976,.03),(.180,.972,.03),(.225,.955,.03),(W,.935,.03),(W,.800,.02)],5)
        panel(B,edge,[inst],zf,27,back=.10,edge=.006);visor(B,edge,zf,27,hx,.22,.945,.034,p=6,at=.90);well_of_dials(B,inst,zf,c,R,17,36,'clus_modern',w,w*150/452)
        for px in(78,374): lathe(B,dial(px,77),-R[:,2],[(.0505,-.001),(.0500,.004),(.0483,.0045),(.0473,.0006)],[33,40,41],30)
        # glossy panel with the wide screen: knob and buttons on the left, buttons on the right
        zg=lambda x,y:zf(x,y)-.014;gl=S([(-.180,.850,.012),(-.184,.962,.012),(.205,.962,.022),(.198,.850,.022)],5);panel(B,gl,[],zg,36,back=.03,edge=.006,rim=41);Q=slope(zg,0,.905);n=-Q[:,2]
        rbox(B,place(zg,.020,.906,-.0015),(.250,.102,.004),41,.002,Q,0);pic(B,place(zg,.020,.906,-.0040),n,.238,.094,(268,572,592,700))
        turnknob(B,place(zg,-.147,.932,-.001),n,.0130,face=36,ring=33)
        for i in range(3): rbox(B,place(zg,-.147,.901-.0165*i,-.0008),(.022,.0032,.0008),40 if i<2 else 33,.0002,Q)
        for i in range(5): rbox(B,place(zg,.176,.939-.0165*i,-.0008),(.022,.0032,.0008),40,.0002,Q)
        # silver bands with the vents
        zb=lambda x,y:zf(x,y)-.018
        for x0,x1,y in((-.185,W-.01,.838),): 
            X=np.linspace(x0,x1,14);P=np.array([[(x,y+.0085,float(zb(x,y))+.010),(x,y+.006,float(zb(x,y))),(x,y-.006,float(zb(x,y))-.002),(x,y-.0085,float(zb(x,y))+.010)] for x in X]);B.add(quads(P),spread([40,33,33],14),face=(0,y,-3),crease=50)
        v=S([(-.178,.788,.010),(-.178,.824,.006),(.205,.824,.006),(.180,.788,.016)],4);v1=S([(-.168,.795,.006),(-.168,.819,.004),(-.020,.819,.003),(-.020,.795,.003)],3);v2=S([(.020,.795,.003),(.020,.819,.003),(.190,.819,.004),(.172,.795,.008)],3);panel(B,v,[v1,v2],zb,33,back=.04,edge=.004)
        for q in(v1,v2):
            well(B,q,zb,.020,41,41,.002);B.add(lift(sheet(q,[]),lambda x,y:zb(x,y)+.018),6,face=(.0,.9,-2));m=q.mean(0);h_=np.ptp(q[:,0])
            for y in(.8115,.8025): rbox(B,place(zb,m[0],y,.006),(h_-.006,.0022,.012),41,.0006,Q)
            rbox(B,place(zb,m[0],m[1],.001),(.030,.012,.008),41,.002,Q);rbox(B,place(zb,m[0],m[1],-.0034),(.024,.0014,.0008),33,.0002,Q)
        rbox(B,place(zb,0,.807,-.001),(.028,.026,.006),41,.003,Q);pic(B,place(zb,0,.807,-.0045),n,.019,.016,'hazard')
        for s in(-1,1):
            q=S([(s*.560,.868,.01),(s*.565,.912,.012),(s*(W-.015),.915,.01),(s*(W-.015),.872,.01)],4);q=q[::-1] if s<0 else q;zz=lambda x,y:zf(x,y)-.006;panel(B,q,[offset(q,-.007)],zz,33,back=.02,edge=.002);well(B,offset(q,-.007),zz,.014,41,41,.002);B.add(lift(sheet(offset(q,-.008),[]),lambda x,y:zz(x,y)+.0125),6,face=(0,.9,-2));m=q.mean(0);h_=np.ptp(q[:,0])-.018
            for y in(m[1]-.007,m[1]+.007): p=place(zz,m[0],y,.004);e=place(zz,m[0]+.05,y,.004)-place(zz,m[0]-.05,y,.004);rbox(B,p,(h_,.0024,.010),41,.0006,yaw(-math.degrees(math.atan2(e[2],e[0]))) if 1 else None)
        zu=lower(B,zf,W,.800,[(.128,.784),(.30,.812),(.50,.816),(W,.816)],.610,27);lightswitch(B,zu,-.630,.755)
        # heater: glossy strip with two knobs and a small display, open tray below
        zl=lambda x,y:zf(x,y)-.004;low=S([(-.132,.780,.012),(.132,.780,.012),(.124,.726,.02),(-.124,.726,.02)],5);panel(B,offset(low,.008),[],lambda x,y:zl(x,y)+.003,41,back=.09,edge=.005);panel(B,low,[],zl,36,back=.01,edge=.003);Q2=slope(zl,0,.75)
        for s in(-1,1): turnknob(B,place(zl,s*.102,.754,-.001),-Q2[:,2],.0145,face=36,ring=33,turn=-40*s)
        pic(B,place(zl,0,.758,-.0006),-Q2[:,2],.052,.030,(728,948,784,984))
        for i in(-3,-2,2,3): rbox(B,place(zl,i*.0225,.754,-.001),(.017,.011,.003),41,.001,Q2);rbox(B,place(zl,i*.0225,.754,-.0030),(.008,.0014,.0006),40,.0001,Q2)
        panel(B,S([(-.124,.716,.01),(.124,.716,.01),(.112,.590,.02),(-.112,.590,.02)],3),[],lambda x,y:zf(x,y)+.012,27,back=.10,edge=.006);rbox(B,place(zf,0,.665,.012),(.170,.062,.010),6,.006,Q)
        # silver edges of the console, glossy field around the lever, round mode knob
        y0,z0=C['stackend'];t=C['contop']+.014;z1=C['gear']
        for s in(-1,1): tube(B,[V3(s*.128,.700,float(zf(0,.70))+.01),V3(s*.112,y0+.012,z0-.05),V3(s*.092,t+.004,z1+.11),V3(s*.088,t-.004,z1-.12),V3(s*.086,t-.034,z1-.26)],[.0045]*5,33,6)
        lathe(B,V3(-.045,C['contop']+.004,.175),(0,1,.05),[(.021,-.002),(.021,.010),(.0185,.014),(0,.0145)],[33,33,36],22)
    C['make']=make;return C
if not hasattr(cars,'onix0'): cars.onix0=cars.CARS['onix']
cars.CARS['k5']=k5
