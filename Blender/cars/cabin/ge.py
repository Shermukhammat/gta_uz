"""Gentra and Lacetti: one dashboard with a strip of wood, three dials under a hood and a shield in the middle (black or silver)"""
from co import *
from panel import woodpanel
import cars
def gentra(sh,lac=False):
    C=cars.gentra0(sh);hx=-.36;low=29;C.update(cloth='seat_n2',insert='seat_n2',plain=32 if lac else 31,seatback=28 if lac else 27,concell=29,armcell=29,pocket=29,lever='manual',surround=41,pillar=29,carpet=34)
    C['dash']=dict(C['dash'],cells=[27]*6+[27,27]+[28]*4+[6])
    C['wheel']=dict(rim=.187,rimcell=27,pad=(.082,.060),square=2.7,wide=.05,spokes=[(80,.050,.036,28 if not lac else 27),(280,.050,.036,28 if not lac else 27),(130,.046,.036,33),(230,.046,.036,33)],mark=.006,padcell=27 if lac else 28)
    R=tilt(19);top=.945;zd=.655;c=V3(hx,top-.057,zd-.022);n=-R[:,2];w=.330;k=w/440;dial=lambda px,py,z=0.:c+R@V3((px-220)*k,(72-py)*k,z)
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I
        zf=lambda x,y:np.interp(y,[.53,.64,.815,.90,1.0],[.535,.557,.584,.596,.612])+1.2*np.maximum(0,-(x+.55))**2+.12*np.maximum(0,x-.10)**2
        edge=S([(-.725,.785,.01),(-.725,.905,.02),(-.60,.925,.05),(-.545,.968,.06),(-.360,.988,.12),(-.175,.968,.06),(-.110,.935,.04),(.10,.925,.03),(.40,.922,.10),(.725,.900,.03),(.725,.785,.01)],5)
        inst=S([(-.522,.832,.030),(-.528,.905,.05),(-.450,.950,.07),(-.360,.958,.08),(-.270,.950,.07),(-.192,.905,.05),(-.198,.832,.030)],6);v3=box(-.695,-.612,.800,.856,.006,3)
        panel(B,edge,[inst,v3],zf,27,back=.10,edge=.005);visor(B,edge,zf,27,hx,.20,.925,.045,p=6,at=.86)
        bot=lambda x,y:c[2]-.004+(y-c[1])*math.tan(math.radians(19));well(B,inst,zf,bot,41,27,.006);pic(B,c,n,w,w*144/440,'clus_gentra');rbox(B,c+R@V3(0,0,.010),(w+.05,.160,.016),41,.004,R,0)
        for px,r in((66,58),(220,69),(374,58)): r*=k;lathe(B,dial(px,72),n,[(r+.0035,-.001),(r+.003,.006),(r+.0008,.0066),(r-.0012,.0006)],[33,40,41],30)
        for s in(-1,1): rbox(B,(s*.738,.36,.87),(.010,.34,.44),6,.002)
        # wood: under the dials with the left air vent in it, and in front of the passenger
        zw=lambda x,y:zf(x,y)-.004
        woodpanel(B,S([(-.710,.790,.006),(-.710,.866,.006),(-.560,.866,.02),(-.536,.822,.03),(-.184,.822,.03),(-.165,.862,.02),(-.120,.866,.004),(-.118,.790,.004)],4),[offset(v3,.002)],zw)
        v4=box(.560,.655,.800,.856,.006,3);woodpanel(B,S([(.118,.790,.004),(.120,.866,.004),(.42,.872,.05),(.705,.862,.012),(.705,.790,.012)],4),[offset(v4,.002)],zw)
        for v,a in((v3,.25),(v4,-.2)): well(B,offset(v,.002),zw,.012,41,41,.002);z=lambda x,y:zw(x,y)-.001;airvent(B,offset(v,.001),z,41,a,41)
        # light lower half
        zu=lambda x,y:zf(x,y)+.004+.35*np.maximum(0,.66-y);kn=S([(-.715,.784,.006),(-.118,.784,.006),(-.112,.655,.02),(-.20,.600,.03),(-.60,.600,.05),(-.715,.660,.05)],4);gl=S([(.118,.784,.006),(.715,.784,.006),(.715,.660,.05),(.60,.590,.05),(.13,.590,.04)],4)
        for q in(kn,gl): panel(B,q,[],zu,low,back=.09,edge=.006)
        gb=S([(.160,.715,.015),(.30,.742,.05),(.670,.742,.02),(.650,.650,.05),(.590,.612,.03),(.170,.612,.02)],4);panel(B,offset(gb,.003),[],lambda x,y:zu(x,y)-.0004,6,back=.002,edge=.0004);panel(B,gb,[],lambda x,y:zu(x,y)-.005,low,back=.007,edge=.004);handle(B,V3(.42,.706,float(zu(.42,.706))-.007),.066,low,41,.030)
        rbox(B,V3(-.635,.735,float(zu(-.635,.735))-.001),(.070,.036,.006),low,.004,None,2);lathe(B,V3(-.635,.735,float(zu(-.635,.735))-.004),(0,.1,-1),[(.011,0),(.0105,.003),(0,.0035)],[41,41],14)
        # shield in the middle
        cell=33 if lac else 41;zs=lambda x,y:zf(x,y)-.011;st=S([(-.128,.892,.018),(0,.898,.10),(.128,.892,.018),(.126,.780,.06),(.112,.670,.07),(.070,.600,.07),(-.070,.600,.07),(-.112,.670,.07),(-.126,.780,.06)],6)
        va=box(-.106,-.017,.826,.876,.005,2);vb=box(.017,.106,.826,.876,.005,2);rad=box(-.094,.094,.700,.790,.004,2);panel(B,st,[va,vb,rad],zs,cell,back=.05,edge=.006)
        for v in(va,vb): airvent(B,v,zs,cell,0,41);m=v.mean(0);rbox(B,V3(m[0],m[1],float(zs(*m))+.004),(.020,.0075,.006),40,.002)
        Q=slope(zs,0,.85);m=V3(0,.851,float(zs(0,.851)));rbox(B,m,(.024,.056,.006),36,.002,Q);pic(B,m-Q[:,2]*.0034,-Q[:,2],.017,.0145,'hazard')
        for s in(-1,1): rbox(B,V3(s*.1155,.851,float(zs(.11,.851))),(.007,.044,.006),41,.002,Q)
        m=V3(0,.808,float(zs(0,.808)));rbox(B,m,(.150,.018,.003),36,.002,Q);pic(B,m-Q[:,2]*.0019,-Q[:,2],.040,.015,'clock')
        for s in(-1,1): rbox(B,m+V3(s*.056,0,-.0008),(.034,.015,.003),27,.001,Q)
        # radio out of real parts: slot, green display, buttons, volume
        Q=slope(zs,0,.745);m=V3(0,.745,float(zs(0,.745)));g=lambda a,b,z=0.:m+Q@V3(a,b,z);well(B,rad,zs,.008,41,41,.002);rbox(B,g(0,0,.004),(.184,.086,.012),41,.003,Q,2);b=lambda x,y,w,h,c_=27:rbox(B,g(x,y,-.0030),(w,h,.0036),c_,.0012,Q)
        rbox(B,g(0,.0325,-.0022),(.150,.0125,.003),36,.005,Q);rbox(B,g(0,.0325,-.0036),(.108,.0022,.001),6,.0004,Q);pic(B,g(0,.0140,-.0030),-Q[:,2],.062,.0135,(536,501,656,520))
        for s in(-1,1):
            for j in range(3): b(s*.066,.0165-j*.0105,.030,.0070)
            for j in(0,1):
                for i in(0,1): b(s*(.036+.030*i),-.0175-.0125*j,.025,.0090)
        turnknob(B,g(0,-.020,-.0022),-Q[:,2],.0150,mark=41,h=.012)
        # heater
        Q=slope(zs,0,.65);p=lambda x,y,z=0.:V3(x,y,float(zs(x,y))-.0005)+Q@V3(0,0,z)
        if lac:
            for s in(-1,1): turnknob(B,p(s*.072,.662),-Q[:,2],.0190,mark=29,turn=-40*s)
            m=p(0,.664);rbox(B,m,(.082,.050,.006),41,.004,Q,2);pic(B,m+Q@V3(0,.006,-.0034),-Q[:,2],.056,.0295,(728,948,784,984))
            for i in(-1,0,1): rbox(B,m+Q@V3(i*.024,-.0165,-.0036),(.021,.010,.003),27,.001,Q);lathe(B,p(i*.038,.624),-Q[:,2],[(.0105,-.001),(.010,.003),(0,.0034)],[41,41],16)
        else:
            for x,t in((-.068,-50),(0,10),(.068,55)): turnknob(B,p(x,.660),-Q[:,2],.0215,mark=40,turn=t)
            for x,q in((.0575,37),): rbox(B,p(.068,.6865,-.001),(.012,.0018,.0006),39,.0002,Q)
            for i in(-1.5,-.5,.5,1.5): rbox(B,p(i*.024,.622),(.018,.0085,.005),27,.0015,Q)
        rbox(B,(0,.562,.640),(.180,.085,.10),41,.012);rbox(B,(0,.562,.592),(.140,.058,.010),6,.006)
    C['make']=make;return C
if not hasattr(cars,'gentra0'): cars.gentra0=cars.gentra
cars.CARS['gentra']=gentra;cars.CARS['lacetti']=lambda sh:gentra(sh,True)
