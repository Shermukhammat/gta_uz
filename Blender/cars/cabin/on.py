"""Onix, Spark and Nexia 3 after photos of the real cars"""
from co import *
import cars
def place(zf,x,y,o=0.): return V3(x,y,float(zf(x,y))+o)
def well_of_dials(B,inst,zf,c,R,tl,cell,name,w,h,depth=.150):
    bot=lambda x,y:c[2]-.004+(y-c[1])*math.tan(math.radians(tl));well(B,inst,zf,bot,41,cell,.006);pic(B,c,-R[:,2],w,h,name);rbox(B,c+R@V3(0,0,.010),(w+.05,depth,.016),41,.004,R,0)
def lower(B,zf,W,yl,yr,yb,cell,xs=.120,hx=-.35,glove=True,drop=.010):
    """knees on the left (upper edge yl), glove box on the right (upper edge yr = [(x,y)..])"""
    zu=lambda x,y:zf(x,y)+drop+.35*np.maximum(0,yb+.07-y);kn=S([(-W,yl,.01),(-xs,yl,.01),(-xs,yb+.06,.02),(-xs-.08,yb,.03),(-W+.11,yb,.05),(-W,yb+.06,.05)],4);gl=S([*[(x,y,.03) for x,y in yr],(W,yb+.06,.05),(W-.11,yb-.01,.05),(xs+.02,yb-.01,.04)],4)
    for q in(kn,gl): panel(B,q,[],zu,cell,back=.09,edge=.007)
    if glove:
        t=np.interp(.40,*zip(*yr));gb=S([(xs+.04,yr[0][1]-.022,.01),*[(x,y-.022,.05) for x,y in yr[1:-1]],(W-.06,yr[-1][1]-.022,.02),(W-.075,yb+.055,.05),(W-.13,yb+.015,.04),(xs+.055,yb+.015,.02)],4);panel(B,offset(gb,.003),[],lambda x,y:zu(x,y)-.0004,6,back=.002,edge=.0004);panel(B,gb,[],lambda x,y:zu(x,y)-.004,cell,back=.006,edge=.003);handle(B,place(zu,.40,t-.055,-.006),.09,cell)
    return zu
def lightswitch(B,zu,x,y,cell=41):
    q=place(zu,x,y,-.002);nn=unit(V3(.05,.12,-1));rbox(B,q,(.108,.050,.010),cell,.006,basis(nn),2);turnknob(B,q+nn*.005+V3(-.026,0,0),nn,.0165);rbox(B,q+nn*.006+V3(.026,0,0),(.034,.030,.003),27,.002,basis(nn))
def onix(sh):
    C=cars.onix0(sh);hx=-.365;C.update(mirror=(0,1.288),cloth=None,insert=27,plain=41,seatback=41,concell=27,armcell=27,pocket=27,pillar=29)
    C['dash']=dict(C['dash'],cells=[28]*8+[27]*4+[6]);C['wheel']=dict(rim=.184,rimcell=41,pad=(.070,.056),square=2.6,wide=.16,spokes=[(94,.062,.040,36),(266,.062,.040,36),(168,.024,.022,33),(192,.024,.022,33),(180,.034,.040,41)],mark=.006,padcell=41)
    top=.968;zd=.710;R=tilt(17);c=V3(hx,top-.056,zd-.020);w=.312;k=w/452;dial=lambda px,py,z=0.:c+R@V3((px-226)*k,(75-py)*k,z)
    def make(I,D,sh,C):
        for s,G in((-1,D),(1,I)):             # loudspeaker at the front of the door, over the pocket of the source model
            rbox(G,(s*.660,.594,.520),(.068,.128,.330),27,.028,None,3);lathe(G,V3(s*.6265,.594,.500),V3(-s,0,0),[(.052,-.002),(.052,.0025),(.048,.003),(.046,.001),(.020,.0035),(0,.004)],[33,41,41,6,6],24)
        d=common(I,D,sh,C);B=I;W=.725;zf=lambda x,y:np.interp(y,[.55,.66,.83,.92,1.02],[.592,.614,.642,.654,.670])+1.2*np.maximum(0,-(x+.55))**2+.12*np.maximum(0,x-.10)**2
        edge=S([(-W,.835,.02),(-W,.930,.02),(-.60,.950,.05),(-.555,.990,.05),(-.445,1.002,.05),(-.365,.996,.05),(-.285,1.002,.05),(-.175,.988,.05),(-.120,.965,.03),(.13,.962,.03),(.42,.960,.10),(W,.925,.03),(W,.850,.02),(.42,.850,.06),(.15,.790,.02),(-.13,.790,.02),(-.17,.815,.03)],5)
        inst=S([(-.525,.855,.03),(-.538,.925,.05),(-.480,.975,.05),(-.365,.962,.05),(-.250,.975,.05),(-.192,.925,.05),(-.205,.855,.03)],6)
        panel(B,edge,[inst],zf,28,back=.10,edge=.005);visor(B,edge,zf,28,hx,.21,.945,.042,p=6,at=.88);well_of_dials(B,inst,zf,c,R,17,41,'clus_modern',w,w*150/452)
        for px in(78,374): lathe(B,dial(px,77),-R[:,2],[(.0525,-.001),(.0520,.005),(.0502,.0056),(.0492,.0006)],[33,40,41],30)
        # light band that sweeps up from the middle, narrow air vents in a bright frame at both ends
        zb=lambda x,y:zf(x,y)-.006;band=S([(.135,.835,.02),(.140,.880,.02),(.33,.905,.10),(.52,.930,.08),(W-.01,.915,.02),(W-.01,.872,.02),(.50,.868,.08),(.32,.826,.08),(.150,.800,.02)],5);panel(B,band,[],zb,29,back=.02,edge=.005)
        for s in(1,-1):
            q=S([(s*.545,.858,.01),(s*.560,.892,.012),(s*(W-.015),.898,.01),(s*(W-.015),.862,.01)],4)
            if s<0: q=q[::-1]
            zz=lambda x,y:zb(x,y)-.006;panel(B,q,[offset(q,-.007)],zz,40,back=.02,edge=.002);well(B,offset(q,-.007),zz,.012,41,40,.002);m=q.mean(0);pic(B,place(zz,*m,.006),unit(V3(-s*.2,.08,-1)),.140,.026,'vent')
        # screen on top of the middle, buttons under it
        L=tilt(11);g=lambda x,y,z=0.:V3(0,.945,float(zf(0,.945))-.026)+L@V3(x,y,z);m=-L[:,2];scr=S([(-.112,-.082,.012),(-.120,.066,.012),(.120,.066,.012),(.112,-.082,.012)],4);P=Bag();panel(P,scr,[],lambda x,y:0*x,36,back=.034,edge=.005,look=(0,0,-3));P.move(L,g(0,0));B.join(P);pic(B,g(0,.006,-.0012),m,.186,.110,'screen_map')
        for i in(-2,-1,1,2): rbox(B,g(i*.034,-.066,-.001),(.022,.009,.003),41,.002,L)
        lathe(B,g(0,-.066,-.0005),m,[(.0100,-.001),(.0095,.007),(.0082,.008),(0,.0082)],[33,33,41],18)
        zs=lambda x,y:zf(x,y)-.012;st=S([(-.128,.872,.01),(.128,.872,.01),(.124,.812,.03),(.090,.788,.03),(-.090,.788,.03),(-.124,.812,.03)],5);va=S([(-.112,.822,.012),(-.112,.858,.006),(-.006,.858,.004),(-.006,.812,.004),(-.080,.808,.01)],3);vb=va[::-1]*[-1,1];panel(B,st,[va,vb],zs,41,back=.05,edge=.005)
        for v in(va,vb): airvent(B,v,zs,41,0,41)
        lipq=S([(-.128,.812,.01),(-.092,.784,.03),(.092,.784,.03),(.128,.812,.01),(.120,.800,.02),(.088,.774,.03),(-.088,.774,.03),(-.120,.800,.02)],4);panel(B,lipq,[],lambda x,y:zs(x,y)-.004,33,back=.02,edge=.002)
        zu=lower(B,zf,W,.812,[(.118,.782),(.32,.812),(.50,.850),(W,.855)],.615,27);lightswitch(B,zu,-.635,.765)
        # heater: gloss panel with two knobs, buttons, hazard
        low=S([(-.118,.770,.02),(.118,.770,.02),(.112,.690,.03),(-.112,.690,.03)],5);zl=lambda x,y:zf(x,y)-.006;panel(B,offset(low,.010),[],lambda x,y:zl(x,y)+.003,41,back=.09,edge=.005);panel(B,low,[],zl,36,back=.01,edge=.003);Q=slope(zl,0,.73)
        for s in(-1,1): lathe(B,place(zl,s*.082,.727),-Q[:,2],[(.0245,-.001),(.0240,.002),(.0225,.003)],[33,41],24);turnknob(B,place(zl,s*.082,.727,-.002),-Q[:,2],.0190,face=36,turn=-40*s)
        rbox(B,place(zl,0,.752),(.024,.013,.004),39,.002,Q)
        for x in(-.040,.040):
            for y in(.736,.714): rbox(B,place(zl,x,y),(.022,.013,.004),41,.0015,Q);rbox(B,place(zl,x,y,-.0024),(.008,.0014,.0006),40,.0001,Q)
        pic(B,place(zl,0,.724,-.0006),-Q[:,2],.046,.0296,(728,948,784,984))
        panel(B,S([(-.112,.682,.01),(.112,.682,.01),(.098,.560,.02),(-.098,.560,.02)],3),[],lambda x,y:zf(x,y)+.012,27,back=.10,edge=.006);rbox(B,place(zf,0,.625,.012),(.150,.060,.010),6,.006,Q)
        # bright frame around the lever
        y0,z0=C['stackend'];t=C['contop']+.014;zg=C['gear']
        for s in(-1,1): tube(B,[V3(s*.090,y0+.004,z0-.03),V3(s*.078,t+.006,zg+.10),V3(s*.056,t,zg-.10),V3(s*.040,t,zg-.125)],[.0055]*4,40,8)
        tube(B,[V3(-.040,t,zg-.125),V3(.040,t,zg-.125)],[.0055]*2,40,8)
    C['make']=make;return C
def spark(sh):
    C=cars.spark0(sh);C.update(cloth='seat_n2',insert='seat_n2',plain=27,seatback=27,pillar=29);C['wheel']=dict(C['wheel'],rimcell=41,pad=(.064,.056),wide=.12,padcell=41);base=C['make'];C['dash']=dict(C['dash'],cells=[35]*8+[28]*4+[6])
    c=V3(-.322,1.034,.505);R=tilt(20);n=-R[:,2]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;W=.665;zf=lambda x,y:np.interp(y,[.60,.72,.88,.96,1.04],[.500,.520,.548,.562,.580])+1.0*np.maximum(0,-(x+.45))**2+.16*np.maximum(0,x-.10)**2
        # round speedometer and display in one silver housing on the column
        lathe(B,c,n,[(.054,-.060),(.071,-.030),(.075,.004),(.0735,.010),(.069,.011),(.0655,.004),(.0645,-.002)],[27,27,40,40,41,41],30);round_pic(B,c-n*.0015,n,.0650,'dial_spark',(96,96),92,30)
        P=Bag();pod=S([(.045,-.058,.004),(.050,.054,.004),(.128,.050,.034),(.150,-.004,.03),(.134,-.058,.03)],5);panel(P,pod,[],lambda x,y:0*x+.006,33,back=.050,edge=.008,look=(0,0,-3));q2=S([(.055,-.046,.004),(.055,.046,.004),(.120,.041,.026),(.134,-.004,.02),(.122,-.046,.02)],5);panel(P,q2,[],lambda x,y:0*x+.0036,36,back=.006,edge=.002,look=(0,0,-3));P.move(R,c);B.join(P);pic(B,c+R@V3(.1015,-.003,.0026),n,.054,.0377,'lcd_spark');rbox(B,c+R@V3(.03,-.075,.035),(.10,.07,.07),27,.02,R)
        for i in range(4): rbox(B,c+R@V3(.1375-.0012*abs(i-1.5)*3,.026-.0165*i,.0045),(.009,.013,.003),29,.001,R)
        edge=S([(-W,.850,.02),(-W,.985,.03),(-.50,1.012,.08),(-.30,1.006,.08),(-.12,1.000,.05),(.12,1.000,.05),(.30,1.006,.08),(.50,1.012,.08),(W,.985,.03),(W,.850,.02),(.45,.856,.06),(.12,.800,.02),(-.12,.800,.02),(-.45,.856,.06)],5)
        panel(B,edge,[],zf,35,back=.10,edge=.008)
        # silver band to both ends, round air vents over it
        zb=lambda x,y:zf(x,y)-.004
        for s in(1,-1):
            q=S([(s*.125,.812,.01),(s*.30,.852,.08),(s*.46,.872,.08),(s*(W-.005),.868,.02),(s*(W-.005),.800,.02),(s*.50,.812,.06),(s*.30,.806,.06),(s*.150,.786,.01)],5);q=q if s>0 else q[::-1];panel(B,q,[],zb,33,back=.03,edge=.006)
            p=place(zf,s*(W-.085),.928,-.006);v=unit(V3(-s*.16,.10,-1));rvent(B,p,v,.040,41);lathe(B,p,v,[(.052,-.012),(.052,.003),(.0495,.005)],[33,40],28)
        yr=[(.115,.782),(.30,.803),(.50,.810),(W,.798)];zu=lower(B,zf,W,.800,yr,.640,28,xs=.110);lightswitch(B,zu,-.585,.760)
        # gloss black middle: display under a hood, two air vents, radio; knobs in the grey part below
        zs=lambda x,y:zf(x,y)-.014;st=S([(-.108,1.010,.02),(0,1.018,.06),(.108,1.010,.02),(.122,.930,.05),(.112,.830,.04),(.082,.768,.03),(-.082,.768,.03),(-.112,.830,.04),(-.122,.930,.05)],6);va=box(-.103,-.010,.912,.958,.008,3);vb=va[::-1]*[-1,1];dp=box(-.058,.058,.972,.998,.008,3);panel(B,st,[va,vb,dp],zs,36,back=.06,edge=.007)
        for v in(va,vb): airvent(B,v,zs,36,0,40)
        well(B,dp,zs,.020,41,36,.003);pic(B,place(zs,0,.985,.009),unit(V3(0,.10,-1)),.050,.0188,'clock');Q=slope(zs,0,.84);pic(B,place(zs,0,.900,-.0006),-Q[:,2],.018,.015,'hazard')
        x0,y0,x1,y1=BOX['radio_spark'];h=.176*(y1-y0)/(x1-x0);m=place(zs,0,.836);pic(B,m-Q[:,2]*.0008,-Q[:,2],.176,h,'radio_spark');k=.176/228;turnknob(B,m+Q@V3(0,(68-96)*k,-.0008),-Q[:,2],.0190,ring=33,mark=6)
        for s in(-1,1): turnknob(B,m+Q@V3(s*.090,.034,-.0008),-Q[:,2],.0110,ring=33,h=.010)
        low=S([(-.112,.775,.02),(.112,.775,.02),(.100,.680,.04),(.080,.600,.03),(-.080,.600,.03),(-.100,.680,.04)],5);zl=lambda x,y:zf(x,y)-.004;panel(B,low,[],zl,28,back=.10,edge=.008);Q=slope(zl,0,.70)
        for x,y,t in((-.062,.722,-50),(0,.700,10),(.062,.722,50)): turnknob(B,place(zl,x,y),-Q[:,2],.0200,ring=33,turn=t)
        for s in(-1,1): rbox(B,place(zl,s*.022,.750),(.034,.012,.004),41,.002,Q)
        rbox(B,place(zl,0,.638),(.120,.046,.008),6,.008,Q,2)
    C['make']=make;return C
def nexia3(sh):
    C=cars.nexia30(sh);hx=-.35;C.update(cloth='seat2',insert=38,plain=38,seatback=38,concell=38,armcell=38,pocket=38,pillar=38,lever='manual',surround=38)
    C['dash']=dict(C['dash'],cells=[27]*8+[38]*4+[6]);C['wheel']=dict(rim=.187,rimcell=27,pad=(.084,.060),square=2.7,wide=.05,spokes=[(80,.050,.036,27),(280,.050,.036,27),(132,.046,.036,33),(228,.046,.036,33)],mark=.006,padcell=27)
    top=.985;zd=.675;R=tilt(19);c=V3(hx,top-.058,zd-.022);w=.326;k=w/440;dial=lambda px,py,z=0.:c+R@V3((px-220)*k,(72-py)*k,z)
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;W=.725;zf=lambda x,y:np.interp(y,[.57,.68,.85,.94,1.04],[.557,.579,.606,.618,.634])+1.2*np.maximum(0,-(x+.55))**2+.12*np.maximum(0,x-.10)**2
        edge=S([(-W,.870,.02),(-W,.965,.03),(-.60,.975,.05),(-.545,1.010,.06),(-.350,1.030,.12),(-.155,1.008,.06),(-.10,.990,.04),(.10,.990,.04),(.40,.985,.10),(W,.955,.03),(W,.880,.02),(.50,.862,.10),(.30,.805,.08),(.13,.745,.02),(-.13,.745,.02),(-.22,.835,.05),(-.50,.855,.05)],5)
        inst=S([(-.512,.872,.030),(-.518,.945,.05),(-.440,.990,.07),(-.350,.998,.08),(-.260,.990,.07),(-.182,.945,.05),(-.188,.872,.030)],6)
        panel(B,edge,[inst],zf,27,back=.10,edge=.005);visor(B,edge,zf,27,hx,.20,.965,.042,p=6,at=.90);well_of_dials(B,inst,zf,c,R,19,27,'clus_gentra',w,w*144/440)
        for px,r in((66,58),(220,69),(374,58)): r*=k;lathe(B,dial(px,72),-R[:,2],[(r+.0035,-.001),(r+.003,.006),(r+.0008,.0066),(r-.0012,.0006)],[33,40,41],30)
        for s in(-1,1): rvent(B,place(zf,s*(W-.100),.918,-.004),unit(V3(-s*.18,.10,-1)),.038,40)
        # silver strip between the black top and the light lower half
        zb=lambda x,y:zf(x,y)-.003;panel(B,S([(.150,.752,.004),(.30,.808,.08),(.50,.865,.10),(W-.02,.882,.02),(W-.02,.842,.02),(.52,.824,.10),(.32,.770,.08)],5),[],zb,33,back=.02,edge=.004)
        zu=lower(B,zf,W,.850,[(.120,.740),(.32,.775),(.52,.828),(W,.846)],.635,38,drop=.006);lightswitch(B,zu,-.635,.800)
        # middle: black with two round air vents and the radio, light part with three silver knobs
        zs=lambda x,y:zf(x,y)-.010;st=S([(-.112,.992,.03),(.112,.992,.03),(.124,.900,.05),(.116,.752,.02),(-.116,.752,.02),(-.124,.900,.05)],6);panel(B,st,[],zs,41,back=.05,edge=.007);Q=slope(zs,0,.85)
        for s in(-1,1): rvent(B,place(zs,s*.056,.936,-.004),-Q[:,2],.0400,40)
        m=place(zs,0,.826);rbox(B,m,(.196,.096,.006),36,.004,Q,2);x0,y0,x1,y1=BOX['radio_n2'];pic(B,m+Q@V3(0,.012,-.0034),-Q[:,2],.188,.188*(y1-y0)/(x1-x0),'radio_n2')
        for i in range(6): rbox(B,m+Q@V3((i-2.5)*.029,-.0365,-.0036),(.025,.013,.0034),41,.0015,Q)
        low=S([(-.122,.746,.02),(.122,.746,.02),(.118,.640,.04),(.100,.590,.03),(-.100,.590,.03),(-.118,.640,.04)],5);zl=lambda x,y:zf(x,y)-.006;panel(B,low,[],zl,38,back=.10,edge=.008);Q=slope(zl,0,.69)
        for x,t in((-.070,-50),(0,10),(.070,50)): p=place(zl,x,.692);lathe(B,p,-Q[:,2],[(.0285,-.001),(.0280,.003),(.0255,.004),(.0205,.0035)],[41,41,41],26);turnknob(B,p-Q[:,2]*.003,-Q[:,2],.0190,face=33,ring=33,mark=6,turn=t)
        rbox(B,place(zl,0,.730),(.018,.012,.005),39,.002,Q)
        for i in(-1,1): lathe(B,place(zl,i*.040,.640),-Q[:,2],[(.0125,-.001),(.0120,.003),(.0095,.0034),(0,.0036)],[41,41,27],16)
    C['make']=make;return C
for i in('onix','spark','nexia3'):
    if not hasattr(cars,i+'0'): setattr(cars,i+'0',getattr(cars,i))
    cars.CARS[i]=globals()[i]
