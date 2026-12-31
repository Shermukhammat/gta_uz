"""Deepal (after photos of the S07 with the same dashboard): broad soft dashboard, thin air slot with a bright line, landscape screen, one silver air vent below it, wide console with two cups"""
from te import *
import te
def l07(sh):
    C=te.tesla(sh);hx=-.37;C.update(eye=(hx,1.215,-.070),hub=(hx,.885,.420),tilt=24,floor=.305,sill=.378,rooftop=1.435,mirror=(0,1.318),plain=31,insert=31,seatback=27,concell=27,armcell=31,pocket=27,pillar=28,conw=.23,surround=27,contop=.560,stackend=(.600,.600),conback=-.36,
        belt=line([-1.,-.7,-.4,-.2,.1,.3,.5,.7,.9],[1.085,1.056,1.034,1.014,.993,.983,.973,.963,.965]))
    C['liner']=lambda m,n:28
    C['dash']=dict(C['dash'],top=.965,cells=[31]*8+[27]*4+[6])
    C['wheel']=dict(rim=.182,rimcell=31,pad=(.080,.056),square=3.4,wide=.12,spokes=[(86,.060,.036,27),(274,.060,.036,27),(118,.022,.016,33),(242,.022,.016,33)],padcell=31,mark=.006,switches=True)
    L=tilt(9);sc=V3(0,.905,.560);g=lambda x,y,z=0.:sc+L@V3(x,y,z);W_,H_=.340,.197
    C['needles']=[dict(kind='digits',at=tuple(g(-.122,.066,-.0040)),tilt=9,size=.030)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;W=.735;zf=lambda x,y:np.interp(y,[.55,.70,.83,.90,.97],[.600,.610,.622,.632,.660])+.10*np.maximum(0,np.abs(x)-.35)**2
        # thick soft top, air slot with a bright line, soft band, darker lower part
        panel(B,S([(-W,.886,.006),(-W,.966,.012),(W,.966,.012),(W,.886,.006)],4),[],lambda x,y:zf(x,y)-.016+.5*np.maximum(0,y-.93),31,back=.09,edge=.010)
        panel(B,S([(-W,.862,.002),(-W,.890,.002),(W,.890,.002),(W,.862,.002)],2),[],lambda x,y:zf(x,y)+.020,6,back=.01,edge=.001)
        rbox_line(B,W-.01,.876,zf,.010,41,.004);rbox_line(B,W-.004,.8635,zf,-.012,33,.0055)
        panel(B,S([(-W,.770,.010),(-W,.861,.004),(W,.861,.004),(W,.770,.010)],3),[],lambda x,y:zf(x,y)-.010,31,back=.05,edge=.006)
        rbox_line(B,W-.01,.7895,zf,-.0106,28,.0016)                                       # seam
        lower(B,zf,W,.772,[(.150,.770),(.32,.770),(.50,.770),(W,.770)],.600,27)
        zc=lambda x,y:zf(x,y)-.004;v=box(-.112,.112,.706,.738,.010,4);panel(B,S([(-.155,.771,.004),(.155,.771,.004),(.140,.600,.02),(-.140,.600,.02)],3),[v],zc,27,back=.10,edge=.006)
        q=offset(v,.004);panel(B,q,[offset(v,-.001)],lambda x,y:zc(x,y)-.003,33,back=.006,edge=.002);airvent(B,v,zc,6,0,33)
        # oval window of the head-up display behind the wheel
        T=V3(hx,.968,.720);rbox(B,T,(.170,.010,.090),36,.004,tilt(0),2)
        # screen
        rbox(B,g(0,-.010,.045),(.120,.080,.080),27,.016,L,2)
        P=Bag();o=box(-W_/2-.010,W_/2+.010,-H_/2-.010,H_/2+.012,.010,4);panel(P,o,[],lambda x,y:0*x,36,back=.016,edge=.0035,rim=33,look=(0,0,-3));P.add(lift(sheet(o,[],.2),lambda x,y:0*x+.0165)[:,::-1],27,face=(0,0,3));P.move(L,sc);B.join(P);n=-L[:,2];pic(B,g(0,0,-.0012),n,W_,H_,'screen_map');rbox(B,g(-.122,.066,-.0018),(.078,.044,.0022),36,.001,L,0)
        # console: tray, two cups in a silver ring, silver handle
        Y=lambda z:float(np.interp(z,[.05,.10,.15,.20,.30,.40],[.524,.527,.551,.5625,.569,.577]));up=V3(0,1,0);Q=tilt(0)
        P=np.array([[(x,Y(z)+.0022,z) for z in(.275,.31,.35,.392)] for x in(-.078,-.026,.026,.078)]);B.add(quads(P),32,face=(0,3,.3))
        ring=[V3(x,Y(z)+.004,z) for x,z in((-.082,.270),(-.083,.33),(-.081,.385),(-.070,.400),(0,.404),(.070,.400),(.081,.385),(.083,.33),(.082,.270))];tube(B,ring,[.0032]*9,33,6)
        for s in(-1,1): lathe(B,V3(s*.044,Y(.215)+.0015,.215),unit(V3(0,1,-.09)),[(.0420,-.002),(.0405,.0050),(.0370,.0052),(.0360,.0010),(.0355,.0006),(0,.0006)],[33,33,33,6,6],24)
        rbox(B,(0,Y(.158)+.004,.158),(.085,.007,.018),33,.003,Q,2);rbox(B,(0,.5262,.0),(.0022,.0015,.20),6,.0004,Q)
        # light wood round the window switches
        for s in(-1,1): pass
    C['make']=make;return C
def s07(sh):
    # the taller sister: same salon, 11.5 cm higher (LIFT in cabin.py)
    te.header(sh,[(.40,.20)]);C=l07(sh);C.update(shell=True,evenroof=.13,doorhead=True,rooftop=1.440,visback=.30,visflat=.15,behind=.012,covermax=.014,noquarter=True,hullwin=True,wmax=.86,belt=line([-1.1,-1.0,-.9,-.7,-.5,-.3,-.1,.1,.3,.5,.7,.9],[1.120,1.105,1.095,1.073,1.050,1.036,1.038,1.038,1.038,1.038,1.036,1.034]))
    C['doorz']=(.800,-.235,-1.05);return C
def l07n(sh):
    # body of 31 December: belt from the glass of the car itself
    C=l07(sh);C.update(shell=True,evenroof=.13,doorhead=True,cowlclean=True,cowlx=.79,cowly=.045,visback=.30,visflat=.15,behind=.012,covermax=.014,noquarter=True,hullwin=True,wmax=.86,belt=line([-1.1,-1.0,-.9,-.7,-.5,-.3,-.1,.1,.3,.5,.7,.9],[1.090,1.082,1.075,1.062,1.056,1.050,1.044,1.027,1.001,.989,.985,.978]));C['doorz']=(.800,-.235,-1.05);return C
cars.CARS['l07']=l07n;cars.CARS['s07']=s07
import std
std.wrap('l07',cell=31,cloth=27,arm=31)
std.wrap('s07',cell=31,cloth=27,arm=31)
