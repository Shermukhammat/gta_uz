"""Malibu of 2012 (Sulton 1) after a photo of the real inside: soft dark dashboard, two square dials, tall silver frame in the middle with vents, screen, radio and heater, dark red wood, chrome plate with a leather boot"""
from te import *
from on import well_of_dials,lower,lightswitch,place
from panel import woodpanel
import te,atlas
RED=(270,522,474,556)
def malibu1(sh):
    C=te.tesla(sh);hx=-.37;C.update(shell=True,evenroof=.13,doorhead=True,visback=.30,visflat=.35,eye=(hx,1.190,-.050),hub=(hx,.888,.415),tilt=24,seat=(hx,.555,-.150),floor=.275,sill=.350,wall=1.00,back=-1.15,cowl=.62,rear=(.530,-1.00,1.30),rooftop=1.440,covermax=.014,behind=.012,noquarter=True,hullwin=True,wmax=.84,mirror=(0,1.278),pillar=29,cloth=None,insert=41,plain=41,seatback=41,concell=27,armcell=27,pocket=27,carpet=34,
        belt=line([-1.,-.7,-.4,-.2,.1,.3,.5,.7,.9],[1.050,1.030,1.012,1.000,.985,.975,.965,.955,.955]),stackend=(.600,.610),contop=.540,gear=.300,conback=-.34,conw=.20,surround=27,lever='none')
    C['doorz']=(.760,-.255,-1.08);C['cardfront']=.86;C['liner']=lambda m,n:29
    C['dash']=dict(C['dash'],top=.965,z=.680,wall=1.00,low=.60,cells=[27]*12+[6])
    C['wheel']=dict(rim=.186,rimcell=41,pad=(.072,.062),square=2.8,wide=.22,spokes=[(82,.062,.040,27),(278,.062,.040,27)],vee=True,padcell=27,mark=.008,switches=True,swy=.010)
    R=tilt(17);c=V3(hx,.912,.655);w=.310;k=w/452;dial=lambda px,py,z=0.:c+R@V3((px-226)*k,(75-py)*k,z)
    C['needles']=[dict(kind='rpm',at=tuple(dial(78,77,-.004)),tilt=17,zero=-128,full=128,top=8000,len=.040),dict(kind='speed',at=tuple(dial(374,77,-.004)),tilt=17,zero=-128,full=128,top=220,len=.040)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;W=.728;zf=lambda x,y:np.interp(y,[.55,.68,.82,.90,1.0],[.580,.600,.620,.632,.655])+.9*np.maximum(0,-(x+.56))**2+.16*np.maximum(0,x-.16)**2
        edge=S([(-W,.800,.02),(-W,.940,.02),(-.60,.955,.04),(-.560,.992,.03),(-.500,1.002,.04),(-.240,1.002,.04),(-.185,.990,.03),(-.155,.965,.02),(.17,.965,.03),(.42,.960,.10),(W,.940,.03),(W,.800,.02)],5)
        inst=S([(-.528,.850,.02),(-.540,.945,.035),(-.505,.978,.03),(-.415,.978,.03),(-.385,.958,.03),(-.355,.958,.03),(-.325,.978,.03),(-.235,.978,.03),(-.200,.945,.035),(-.212,.850,.02)],6)
        panel(B,edge,[inst],zf,27,back=.10,edge=.006);visor(B,edge,zf,27,hx,.22,.950,.038,p=6,at=.90);well_of_dials(B,inst,zf,c,R,17,36,'clus_modern',w,w*150/452)
        for px in(78,374): lathe(B,dial(px,77),-R[:,2],[(.0525,-.001),(.0520,.007),(.0498,.0076),(.0488,.0006)],[33,40,41],30)
        # long air slot in front of the passenger with a bright line, a short one at the driver's door
        zb=lambda x,y:zf(x,y)-.004
        for s,q in((1,S([(.165,.842,.008),(.165,.880,.008),(.42,.892,.10),(W-.012,.905,.010),(W-.012,.862,.010),(.42,.852,.10)],5)),(-1,S([(-W+.012,.862,.010),(-W+.012,.905,.010),(-.572,.902,.008),(-.566,.858,.008)],4))):
            panel(B,q,[offset(q,-.004)],zb,41,back=.02,edge=.002);p=offset(q,-.004);well(B,p,zb,.016,41,41,.002);B.add(lift(sheet(p,[]),lambda x,y:zb(x,y)+.014),6,face=(0,.9,-2))
            x0,x1=q[:,0].min()+.008,q[:,0].max()-.008;Xs=np.linspace(x0,x1,12);mid=np.array([(np.interp(x,[.165,.42,W-.012],[.861,.872,.8835]) if s>0 else np.interp(x,[-W,-.566],[.8835,.880])) for x in Xs])
            for dy,cl,h in((0,33,.0032),(-.0105,41,.0022),(.0105,41,.0022)):
                P=np.array([[(x,y+dy+h/2,float(zb(x,y))+.012),(x,y+dy+h/2,float(zb(x,y))+.001),(x,y+dy-h/2,float(zb(x,y))+.001),(x,y+dy-h/2,float(zb(x,y))+.012)] for x,y in zip(Xs,mid)]);B.add(quads(P),cl,face=(0,.9,-3),crease=50)
        X=V3(.600,.8785,0);rbox(B,place(zb,X[0],X[1],.002),(.004,.030,.014),41,.001)
        zu=lower(B,zf,W,.832,[(.150,.832),(.30,.842),(.50,.848),(W,.846)],.610,27);lightswitch(B,zu,-.635,.770)
        # tall frame: silver arch, dark middle
        zs=lambda x,y:zf(x,y)-.020;out=S([(-.140,.590,.02),(-.146,.800,.10),(-.142,.950,.055),(-.090,.995,.06),(0,1.000,.10),(.090,.995,.06),(.142,.950,.055),(.146,.800,.10),(.140,.590,.02)],6);inn=offset(out,-.0155)
        panel(B,out,[inn],zs,33,back=.07,edge=.006,rim=33);zi=lambda x,y:zs(x,y)+.005
        va=S([(-.112,.912,.006),(-.112,.945,.03),(-.085,.973,.03),(-.008,.976,.006),(-.008,.912,.006)],4);vb=va[::-1]*[-1,1];panel(B,offset(inn,.002),[va,vb],zi,27,back=.03,edge=.003)
        Q=slope(zi,0,.94)
        for v in(va,vb):
            well(B,v,zi,.022,41,41,.002);B.add(lift(sheet(v,[]),lambda x,y:zi(x,y)+.020),6,face=(0,.9,-2));m=v.mean(0)
            for y in(.922,.934,.946,.958): a=np.interp(y,[.945,.973],[.108,.085]);rbox(B,place(zi,np.sign(m[0])*(a+.011)/2,y,.007),(a-.013,.0022,.013),41,.0006,Q)
            rbox(B,place(zi,m[0],.940,.001),(.012,.014,.008),41,.002,Q)
        rbox(B,place(zi,0,.944,-.001),(.0075,.062,.006),33,.002,Q)
        # screen, hazard, buttons
        Q=slope(zi,0,.85);n=-Q[:,2];g=lambda x,y,z=0.:place(zi,x,y,-.0006)+Q@V3(0,0,z)
        rbox(B,g(0,.858,.001),(.224,.088,.007),36,.004,Q,2);x0,y0,x1,y1=BOX['screen_map'];pic(B,g(0,.861,-.0031),n,.128,.076,'screen_map')
        for s in(-1,1):
            for j in range(3): rbox(B,g(s*.090,.880-.021*j,-.0030),(.026,.010,.002),41,.001,Q)
        pic(B,g(0,.8175,-.0031),n,.020,.0085,'hazard')
        Q=slope(zi,0,.77);n=-Q[:,2]
        for s in(-1,1): turnknob(B,g(s*.103,.789),n,.0170,face=41,ring=33,turn=-30*s)
        for y,cnt,wd in((.797,5,.024),(.778,6,.020)):
            for i in range(cnt): x=(i-(cnt-1)/2)*(wd+.0025);rbox(B,g(x,y,-.001),(wd,.014,.005),41,.0016,Q);rbox(B,g(x,y,-.0037),(wd*.42,.0014,.0006),40,.0001,Q)
        rbox(B,g(0,.7565,-.0005),(.150,.0060,.003),6,.001,Q);rbox(B,g(0,.7565,-.0004),(.160,.010,.002),41,.001,Q)
        for s in(-1,1): turnknob(B,g(s*.103,.728),n,.0170,face=41,ring=33,turn=-50*s);rbox(B,g(s*.103,.7065,-.001),(.022,.0024,.001),39 if s<0 else 37,.0002,Q)
        for y,cnt,wd in((.734,4,.030),(.714,6,.020)):
            for i in range(cnt): x=(i-(cnt-1)/2)*(wd+.0025);rbox(B,g(x,y,-.001),(wd,.015,.005),41,.0016,Q);rbox(B,g(x,y,-.0037),(wd*.42,.0014,.0006),40,.0001,Q)
        # wood below the heater with a round starter button and a few switches
        q=S([(-.122,.604,.006),(-.124,.692,.008),(.124,.692,.008),(.122,.604,.006)],3);woodpanel(B,q,[],lambda x,y:zi(x,y)-.003);z2=lambda x,y:zi(x,y)-.003
        Q=slope(z2,0,.65);n=-Q[:,2];lathe(B,place(z2,.078,.655),n,[(.0215,-.002),(.0210,.004),(.0180,.005),(0,.0052)],[33,41,41],22)
        for x,y in((-.094,.668),(-.066,.668),(-.038,.668),(-.094,.642),(-.066,.642)): rbox(B,place(z2,x,y,-.001),(.025,.020,.006),41,.002,Q);rbox(B,place(z2,x,y,-.0045),(.009,.0014,.0006),40,.0001,Q)
        # console: silver edges, wood field, chrome plate, boot and lever
        t=C['contop'];zg=.305;Y=lambda z:float(np.interp(z,[-.02,.08,.21,.40,.56,.61],[t-.030,t-.026,t+.002,t+.012,.592,.604]))
        for s in(-1,1): tube(B,[V3(s*.133,.640,float(zs(.133,.64))+.004),V3(s*.124,.604,.560),V3(s*.106,Y(.42)+.004,.42),V3(s*.096,Y(.22)+.003,.22),V3(s*.092,Y(.08)+.003,.08),V3(s*.088,Y(-.02)+.003,-.02)],[.0095,.0095,.0090,.0085,.0080,.0075],33,8)
        zz=np.linspace(.17,.565,9);wd=lambda z:float(np.interp(z,[.17,.42,.565],[.090,.099,.116]));P=np.array([[(x*wd(z),Y(z)+.0045,z) for x in(-1,-.33,.33,1)] for z in zz]);T=quads(P);x0,y0,x1,y1=RED;u=(T[...,2]-.17)/.395;v=(T[...,0]/.24+.5);B.add(T,uv=np.stack([(x0+4+(x1-x0-8)*u)/1024,1-(y0+3+(y1-y0-6)*v)/1024],-1),face=(0,3,.3))
        L=math.degrees(math.atan2(Y(.42)-Y(.20),.22));up=unit(V3(0,1,-math.tan(math.radians(L))));A=basis(up);cc=V3(0,Y(.31)+.0065,.310)
        if A[2,1]<0: A=A@np.diag([-1,-1,1])
        F=Bag();o=box(-.072,.072,-.108,.100,.026,6);h=box(-.044,.044,-.070,.064,.022,6);panel(F,o,[h],lambda x,y:0*x-.004,40,back=.012,edge=.006,rim=40,look=(0,0,-3));M=np.stack([V3(1,0,0),np.cross(V3(1,0,0),up)*-1,-up],1);M[:,1]=np.cross(M[:,2],M[:,0]);F.move(M,cc);B.join(F)
        zd=np.sign(M[2,1]) or 1.;ff=lambda x,y,z=0.:cc+M@V3(x,y,z)
        for s in(-1,1): rbox(B,ff(s*.058,.010,-.0045),(.016,.080,.004),41,.002,M)
        b0=cc-up*.004+M[:,1]*(-.003);rows=[];m=26
        for i,(r,hh) in enumerate([(.056,0),(.053,.010),(.043,.024),(.045,.034),(.033,.050),(.035,.060),(.024,.078),(.026,.088),(.017,.106),(.0125,.118)]):
            th=np.linspace(0,2*np.pi,m+1);e=2/(2+2.2*(1-i/9));x=np.sign(np.cos(th))*np.abs(np.cos(th))**e;y=np.sign(np.sin(th))*np.abs(np.sin(th))**e;wv=1+.05*np.sin(th*7+i*2.1)*(.3 if i in(0,9) else 1);rows.append(np.c_[x*r*.84*wv,y*r*1.22*wv,-(hh+.004*np.sin(th*3+i))])
        P=np.array(rows).transpose(1,0,2)@M.T+b0;B.add(quads(P),41,away=b0+up*.04,crease=70)
        U_=lambda q:b0+up*q;lathe(B,U_(.112),up,[(.0135,0),(.0150,.006),(.0125,.020),(.0130,.034),(.0190,.050),(.0225,.072),(.0225,.092),(.0190,.106),(.0120,.112),(0,.1135)],[40,40,40,41,41,41,40,40,40],24)
        # trim over the wheel arch beside the rear bench
        for s in(-1,1):
            P=np.array([[(s*x,y,z) for x,z in((.800,-.800),(.690,-.835),(.655,-.900),(.650,-1.10),(.640,-1.50))] for y in(.30,.60,.85,.975,1.000)]);P[4,1:,0]+=s*.03;P=np.concatenate([P,P[-1:]+0]);P[5,:,0]=s*.83;B.add(quads(P),27,face=(0,1.1,-.6),crease=50)
    C['make']=make;return C
cars.CARS['malibu1']=malibu1
import std
std.wrap('malibu1',cell=27,cloth=41,arm=27,wood=[(.015,-.215,.02),(.015,-.118,.02),(.40,-.118,.05),(.60,-.150,.05),(.42,-.205,.05)])
