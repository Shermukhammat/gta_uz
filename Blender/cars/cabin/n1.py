"""Inside of the Nexia 1 after photos of the real car: grey dashboard, black instrument box with oval buttons on both sides, four air vents, heater with three knobs, cassette radio, open shelf in front of the passenger"""
from cars import *
import cars
def nexia1(sh):
    C=cars.nexia2(sh);hx=-.36;C.update(cloth='seat',plain=32,seatback=32,pillar=28,carpet=31,insert='seat',armcell=28,pocket=28,concell=28,cardcells=[41,28,28,28,41,28,28,28,28,28])
    C['dash']=dict(C['dash'],cells=[28,28,28,28,28,28,28,28,41,28,28,28,28,6]);C['card']=dict(C['card'],cell=28,cloth=31,armcell=28);C['wheel']=dict(C['wheel'],square=2.6,mark=-.020);C['surround']=28
    R=tilt(19);c=V3(hx,.846,.634);n=-R[:,2];w=.286;k=w/440;dial=lambda px,py,z=0.:c+R@V3((px-220)*k,(67-py)*k,z)
    C['needles']=[dict(kind='speed',at=tuple(dial(220,84,-.003)),tilt=19,zero=-90,full=112,top=200,len=.043)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;S=smooth_line
        zf=lambda x,y:np.interp(y,[.49,.60,.775,.86,.96],[.520,.548,.574,.588,.606])+1.3*np.maximum(0,-(x+.55))**2+.10*np.maximum(0,x-.02)**2
        edge=S([(-.735,.765,.02),(-.735,.850,.02),(-.625,.866,.03),(-.606,.925,.03),(-.555,.951,.04),(-.170,.951,.04),(-.120,.925,.03),(-.106,.866,.02),(.735,.850,.02),(.735,.772,.02),(.125,.766,.02),(.115,.497,.012),(-.115,.497,.012),(-.125,.766,.02)],5)
        box=lambda x0,x1,y0,y1,r=.007,q=2:S([(x0,y0,r),(x0,y1,r),(x1,y1,r),(x1,y0,r)],q)
        inst=S([(-.592,.786,.012),(-.592,.905,.03),(-.548,.932,.03),(-.176,.932,.03),(-.134,.905,.03),(-.134,.786,.012)],4)
        v=[box(-.106,-.006,.782,.842),box(.008,.108,.782,.842),box(-.712,-.622,.784,.836),box(.540,.632,.782,.840)];shelf=S([(.150,.790,.012),(.150,.838,.012),(.522,.838,.012),(.522,.790,.012)],3);bays=[box(-.098,.098,.692,.762,.005),box(-.098,.098,.612,.676,.005),box(-.098,.098,.548,.600,.005)]
        panel(B,edge,[inst,*v,shelf,*bays],zf,28,back=.10,edge=.004)
        brow=lambda x,y:zf(x,y)+.003-.034*np.exp(-((x-hx)/.20)**6)*np.clip((y-.880)/.05,0,1);over=np.clip((edge[:,1]-.80)/.05,0,1)*.010+.006;panel(B,offset(edge,over),[offset(edge,-.0005)],brow,28,back=.13,edge=.008);well(B,offset(edge,-.0005),brow,lambda x,y:zf(x,y)+.004,28)
        # black box of the instruments
        zi=lambda x,y:zf(x,y)+.014;well(B,inst,zf,zi,41,28,.003);dials=S([(-.505,.800,.012),(-.505,.892,.014),(-.215,.892,.014),(-.215,.800,.012)],4);panel(B,inst,[dials],zi,41,back=.05,edge=.001)
        bot=lambda x,y:c[2]-.004+(y-c[1])*math.tan(math.radians(19));well(B,dials,zi,bot,6,41);pic(B,c,n,w+.012,(w+.012)*134/440,'clus_nexia1');rbox(B,c+R@V3(0,0,.008),(w+.04,.13,.012),41,.002,R,0)
        for x in(-.550,-.175):
            for y in(.898,.868):
                q=S([(x-.027,y-.0105,.0),(x-.027,y+.0105,.0),(x+.027,y+.0105,.0),(x+.027,y-.0105,.0)][:0] or [(x-.027,y-.0105),(x-.027,y+.0105),(x+.027,y+.0105),(x+.027,y-.0105)],4,.0104);panel(B,offset(q,.002),[],lambda a,b:zi(a,b)-.001,6,back=.004,edge=.001);panel(B,q,[],lambda a,b:zi(a,b)-.0060,27,back=.007,edge=.003);rbox(B,V3(x,y,float(zi(x,y))-.0064),(.011,.0035,.001),40,.0003)
            q=S([(x-.029,.814),(x-.029,.846),(x+.029,.846),(x+.029,.814)],4,.012);panel(B,q,[],lambda a,b:zi(a,b)-.006,27,back=.007,edge=.003);rbox(B,V3(x+.012,.830,float(zi(x,.83))-.0070),(.015,.024,.004),41,.001)
        for i,q in enumerate(v):
            m=q.mean(0);w_,h_=np.ptp(q,0);z=float(zf(*m));well(B,q,zf,.028,41,28,.003);pic(B,V3(m[0],m[1],z+.008),unit(V3(.25 if i==2 else -.25 if i==3 else 0,.10,-1)),w_-.004,h_-.004,'vent')
        well(B,shelf,zf,.085,41,28,.004);B.add(lift(sheet(shelf,[]),lambda x,y:zf(x,y)+.083),6,face=(.4,1,-2))
        L=lambda y:tilt(math.degrees(math.atan2(float(zf(0,y+.03)-zf(0,y-.03)),.06)))
        for (q,nm) in zip(bays,('clima_o1','radio_o1',None)):
            m=q.mean(0);w_,h_=np.ptp(q,0);z=float(zf(*m));Q=L(m[1])
            if nm: well(B,q,zf,.007,41,28,.003);pic(B,V3(m[0],m[1],z+.0055),-Q[:,2],w_-.003,h_-.003,nm)
            else: well(B,q,zf,.070,6,28,.003);B.add(lift(sheet(q,[]),lambda x,y:zf(x,y)+.068),6,face=(0,1,-2))
            if nm=='clima_o1':
                for x in(-.066,0,.066):
                    p=V3(x,m[1]-.008,z+.0050);lathe(B,p,-Q[:,2],[(.0200,-.001),(.0195,.004),(.0170,.006),(.0165,.013),(.0145,.0145),(0,.0147)],[41]*5,22);rbox(B,p-Q[:,2]*.0165,(.0080,.031,.007),41,.002,Q);rbox(B,p-Q[:,2]*.0203+Q@V3(0,.010,0),(.002,.010,.0006),40,.0002,Q)
            elif nm: lathe(B,V3(-.077,m[1]-.012,z+.0055),-Q[:,2],[(.0125,-.001),(.0120,.009),(.0100,.0105),(0,.0107)],[41,41,41],18)
        p=d.at(.36,10.45,.003);Q=basis(unit(V3(0,-.05,-1)));rbox(B,p,(.090,.030,.010),28,.004,Q,2);rbox(B,p+Q@V3(0,.004,-.005),(.070,.012,.006),27,.003,Q,2)       # flap of the glove box
        d.patch(B,.150,.640,9.3,9.42,.003,28,10,1,41);d.patch(B,-.62,-.17,10.1,12.0,.012,28,8,4,41)
        rbox(B,(.085,.925,.80),(.100,.030,.060),28,.008,tilt(-12),2);rbox(B,(.085,.930,.768),(.074,.016,.004),6,.002,tilt(-12))                                                 # small clock on top
    C['make']=make;return C
cars.CARS['nexia1']=nexia1
