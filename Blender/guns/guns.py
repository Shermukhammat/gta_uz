"""The four guns: shapes and pictures. Own designs, no maker's marks. Outlines are (z, y) in metres, grip at the origin, barrel to +z."""
import numpy as np
from kit import Gun, round_poly, unit
from paint import sd_box, sd_line, star, step, fbm, noise, lin, mix
PI=np.pi
def line(z0,z1,n,f): z=np.linspace(z0,z1,n); return z,f(z)
def sm(x,pts):
    """smooth curve through points (monotone)"""
    from scipy.interpolate import PchipInterpolator
    p=np.array(pts,float); return PchipInterpolator(p[:,0],p[:,1])(np.clip(x,p[0,0],p[-1,0]))
def guard(g,name,z0,z1,y,drop,w=.0052,t=.0034,back=.004,dens=.8):
    """trigger guard: from the front down, back and up again"""
    a=[(z1+.003,y+.003),(z1-.0005,y-drop*.38),(z1-.0050,y-drop*.72),(z1-.0130,y-drop*.95),(z1-.0230,y-drop),(z0+.016,y-drop*.96),(z0+.0065,y-drop*.80),(z0+back*.2,y-drop*.45),(z0-back,y+.002)]; return g.band(name,np.array(a),t,w,.0,dens=dens,tol=.0025,smooth=60)
def smooth_path(p,n):
    from scipy.interpolate import splprep,splev
    p=np.asarray(p,float); tck,u=splprep(p.T,s=0,k=3); return np.array(splev(np.linspace(0,1,(len(p)-1)*n+1),tck)).T
def trigger(g,z,y,h=.021):
    g.band('trigger',[(z+.002,y+.004),(z+.0042,y-h*.32),(z+.0046,y-h*.66),(z+.0085,y-h)],.0045,.0032,.0,dens=.9,far=False,smooth=60)
def common(g,**k): g.places=k; return g
def casing(g,r,l,neck=None):
    """empty brass case: rim behind, open in front"""
    h=l/2; pr=[(-h,.0002),(-h,r*1.04),(-h+.0012,r*1.04),(-h+.0016,r*.94),(-h+.0024,r)]+([(h*.35,r*.97),(h*.55,neck),(h,neck)] if neck else [(h,r)])+[(h,(neck or r)*.8),(h-.004,.0002)]
    g.part('Shell'); g.turn('casing',pr,0.,seg=3,dens=.42,far=False)
def hull(g,part,y=0.,z=0.):
    """shotgun shell: red plastic on a brass foot"""
    r=.0101; g.part(part); g.turn('hull',[(z-.031,.0002),(z-.031,r*1.07),(z-.0296,r*1.07),(z-.0290,r),(z-.018,r),(z+.030,r*.98),(z+.031,r*.80),(z+.029,.0002)],y,seg=3,dens=.42 if part=='Shell' else .45,far=False)
# ================================================================================================ pistol
def pistol():
    g=Gun('pistol'); g.scale=1.45
    # ---- frame: dust cover, bridge over the hand, grip. Grip axis leans 14 degrees
    g.part('Body'); t=np.tan(np.radians(14)); lean=np.array([np.cos(np.radians(14)),-np.sin(np.radians(14))])
    fr=round_poly([(-.034,.036),(-.047,.040),(-.044,.047),(-.030,.0515),(.128,.0515),(.128,.041),(.120,.0365),(.066,.0365),(.050,.030),(.012,.030),(-.018,.028)],[.004,0,0,0,0,.003,.003,.003,.003,.003,.006],1)
    g.plate('frame',fr,.0118,.0011)
    secs=[]                                                        # y, front, back, half width
    for y,f,b,w in((.0350,.0200,-.0290,.0104),(.0290,.0245,-.0262,.0136),(.018,.0258,-.0235,.0150),(.000,.0255,-.0250,.0156),(-.020,.0250,-.0265,.0154),(-.040,.0255,-.0265,.0152),(-.0545,.0275,-.0260,.0155),(-.0575,.0268,-.0250,.0146)): secs.append((y*t+(f+b)/2,y,(f-b)/2,w,3.4,2.7))
    g.loft('grip',secs,seg=7,dir=lean,far=(1,3,5,7),farcols=(0,2,5,7))
    guard(g,'guard',.0245,.0640,.0375,.0250); trigger(g,.0345,.0330)
    g.plate('hammer',[(-.043,.046),(-.0505,.055),(-.0545,.0670),(-.0520,.0710),(-.0485,.0700),(-.0440,.0610),(-.038,.047)],.0038,.0007,far=False,smooth=50)
    g.plate('lever',[(-.026,.0475),(-.026,.0520),(-.008,.0525),(-.004,.0500),(-.010,.0478)],.0140,.0008,x0=.0116,far=False)
    g.plate('stop',[(.020,.0462),(.020,.0502),(.046,.0498),(.050,.0475),(.040,.0458)],.0136,.0008,x0=.0116,far=False)
    g.turn('barrel',[(.120,.0078),(.1505,.0078),(.1520,.0070),(.1520,.0046),(.1380,.0042),(.1378,.0002)],.0632,seg=5,far=(0,1,3,5))
    # ---- slide
    g.part('Slide'); g.plate('slide',[(-.0425,.0515),(-.0425,.0695),(-.0395,.0765),(-.0340,.0790),(.1370,.0790),(.1440,.0765),(.1480,.0700),(.1480,.0515)],.0128,[.0008,.0010,.0030,.0036,.0036,.0030,.0012,.0008],smooth=30)
    g.plate('rear',round_poly([(-.0385,.0785),(-.0385,.0822),(-.0365,.0868),(-.0300,.0868),(-.0270,.0785)],.0010,1),.0098,.0008,x0=.0021); g.plate('rearbase',[(-.0365,.0785),(-.0365,.0822),(-.0290,.0822),(-.0275,.0785)],.0022,.0,far=False)
    g.plate('front',round_poly([(.1290,.0785),(.1330,.0862),(.1385,.0868),(.1400,.0785)],.0008,1),.0017,.0005)
    # ---- magazine
    g.part('Magazine'); ax=lambda y,f:(y*t+f,y); g.plate('mag',[ax(-.058,-.0215),ax(-.058,.0195),ax(.030,.0195),ax(.030,-.0215)],.0105,.0016,dens=.55); g.plate('magfoot',round_poly([ax(-.0660,-.0250),ax(-.0665,.0265),ax(-.0600,.0290),ax(-.0572,.0275),ax(-.0572,-.0250)],[.003,.003,.002,.001,.002],1),.0148,.0012)
    casing(g,.0050,.0190)
    return common(g,muzzle=(0,.0632,.154),eject=((.010,.074,.052),(1,.35,0),(0,1,0)),left=((-.0255,.0035,.030),(.05,-.36,.93),(1,0,-.1)),sight=(0,.0868,-.032),butt=(0,.02,-.05),slideBack=(0,0,-.036),magazineOut=(0,-.115,-.030),magazineHold=(0,-.068,-.012),chargeHold=(0,.083,-.022))
def paint_pistol(s):
    z,y,x=s.z,s.y,s.x; t=np.tan(np.radians(14)); a=z-y*t; side=np.abs(s.N[:,0])>.55
    k=s.on('frame','guard','barrel','trigger','hammer','lever','stop'); s.steel(k,(72,74,79),.60,seed=2); s.steel(s.on('barrel'),(128,128,132),.72,seed=3,brown=.1); k=s.on('barrel'); inn=k&(z>.128)&(np.hypot(x,y-.0632)<.0048); s.c[inn]=lin(8,8,9); s.s[inn]=.1; s.m[inn]=0
    k=s.on('slide','rear','front'); s.steel(k,(44,46,52),.66,seed=11,brown=.22)
    k=s.on('slide'); f=k&side
    for i in range(8): s.cut(f&(y<.0755),np.abs((z+.0368-i*.0036)-(y-.064)*.22),.0007,.00072,.5)
    for i in range(6): s.cut(f&(y<.0755),np.abs((z-.1175-i*.0036)-(y-.064)*.22),.0006,.00068,.45)
    s.cut(f,np.abs(y-.0552),.00035,.0004,.35)
    up=k&(y>.0665)&(z>.026)&(z<.066); q=s.pocket(k&(y>.055),sd_box(z,y,.046,.0755,.0185,.0088,.001),.0022,.0003); b=q>.5; s.c[b]=mix(lin(150,150,155),lin(84,85,90),fbm(s.P[b],(90,90,500),2)); s.s[b]=.68; s.m[b]=1; s.dirt=np.maximum(s.dirt,k*np.exp(-(sd_box(z,y,.046,.0755,.0185,.0088,.001)/.0006)**2)*.9)
    k=s.on('frame'); f=k&side; s.cut(f,np.abs(sd_box(z,y,.103,.0445,.018,.0032,.001)),.0004,.0004,.3); s.screw(f,z,y,.0560,.0425,.0019,.4); s.screw(f,z,y,.0050,.0385,.0019,1.2)
    k=s.on('grip'); s.steel(k,(72,74,79),.56,seed=2); d=sd_box(a,y,.0008,-.0100,.0186,.0395,.006); cut=np.maximum(d,-(np.hypot(a-.030,y-.022)-.012)); inside=k&(cut<0)&(np.abs(x)>.0060); s.walnut(inside,(48,28,20),(110,68,44),.52,seed=21,axis=(0,.5),ring=120); s.cut(k,np.abs(cut),.0006,.0005,.9); s.h+=inside*.0004
    ch=inside&(cut<-.0035)&(np.hypot(a-.0008,y+.012)>.0085); u,v=(a+y*.55),(a-y*.55); dia=np.abs(((u/.0021)%1)-.5)*2; dib=np.abs(((v/.0021)%1)-.5)*2; pat=np.minimum(dia,dib); s.h+=ch*(step(0,.7,pat)-.6)*.00042; s.dirt=np.maximum(s.dirt,ch*(1-step(0,.45,pat))*.55); s.cut(inside,np.abs(cut+.0035),.0004,.0004,.6)
    R=np.hypot(a-.0008,y+.012); s.cut(inside,np.abs(R-.0080),.0004,.0004,.7); s.cut(inside&(R<.0078),np.minimum(star(a-.0008,y+.012,.0068),star(a-.0008,y+.012,.0036)),.00045,.00038,.8)
    s.screw(k&(np.abs(x)>.006),a,y,.0008,.0215,.0026,.7); s.screw(k&(np.abs(x)>.006),a,y,.0008,-.0430,.0026,2.1)
    fr=k&(np.abs(x)<.0070); s.h-=fr*np.exp(-((((y+.2)%.0042)-.0021)/.0006)**2)*.0005*(np.abs(y+.012)<.036)
    s.steel(s.on('mag'),(86,87,91),.58,seed=8); s.rubber(s.on('magfoot'),(26,26,27),.33); k=s.on('mag')&side
    for i in range(5): d=np.hypot(a-.006,y+.044-i*.0125); s.h-=k*(d<.0026)*.0006; s.dirt=np.maximum(s.dirt,k*(d<.0026)*.95)
    k=s.on('rear','rearbase'); s.steel(k,(34,35,39),.40,seed=9,brown=.1); k=s.on('front')&(s.N[:,2]<-.3)&(y>.0815); s.c[k]=lin(226,218,190); s.m[k]=0; s.s[k]=.35; s.keep[k]=1
# ================================================================================================ small automatic
def smg():
    g=Gun('smg'); g.scale=1.12; g.part('Body'); r=15.; t=np.tan(np.radians(r)); lean=np.array([np.cos(np.radians(r)),-np.sin(np.radians(r))])
    g.plate('receiver',[(-.0780,.0340),(-.0820,.0420),(-.0820,.0700),(-.0760,.0800),(-.0660,.0835),(.1400,.0835),(.1400,.0310),(.0920,.0310),(.0300,.0330)],.0190,[.0012,.0016,.0030,.0070,.0075,.0075,.0012,.0012,.0012],smooth=30,rimdens=.8)
    g.plate('well',round_poly([(.0830,.0330),(.0800,.0090),(.0840,.0050),(.1240,.0050),(.1290,.0100),(.1330,.0330)],.002,1),.0160,.0016)
    secs=[]
    for y,f,b,w in((.038,.0220,-.0270,.0120),(.026,.0235,-.0245,.0140),(.010,.0240,-.0240,.0150),(-.012,.0235,-.0255,.0152),(-.036,.0240,-.0262,.0148),(-.0620,.0275,-.0270,.0152),(-.0665,.0260,-.0255,.0140)): secs.append((y*t+(f+b)/2,y,(f-b)/2,w,3.2,2.8))
    g.loft('grip',secs,seg=6,dir=lean,far=(0,2,4,6),farcols=(0,2,4,6)); guard(g,'guard',.0240,.0800,.0350,.0230,w=.0062); trigger(g,.0370,.0320)
    # hand guard with cooling slots, barrel, brake
    g.plate('fore',[(.1400,.0330),(.1400,.0800),(.1440,.0820),(.2480,.0790),(.2560,.0730),(.2580,.0400),(.2520,.0330),(.1450,.0310)],.0205,[.0010,.0050,.0060,.0060,.0040,.0040,.0060,.0060],smooth=30)
    g.turn('barrel',[(.250,.0092),(.300,.0085),(.3000,.0118),(.3020,.0126),(.3470,.0126),(.3500,.0112),(.3500,.0060),(.3380,.0050),(.3378,.0002)],.0580,seg=5,far=(0,2,5,7))
    # sights
    g.plate('rear',round_poly([(-.0560,.0830),(-.0560,.0930),(-.0520,.1025),(-.0420,.1025),(-.0340,.0900),(-.0300,.0830)],.0015,1),.0098,.0010,x0=.0024); g.plate('rearbase',[(-.0520,.0830),(-.0520,.0975),(-.0440,.0975),(-.0400,.0830)],.0026,.0,far=False)
    g.plate('ear',[(.2160,.0790),(.2205,.1010),(.2250,.1045),(.2310,.1035),(.2400,.0780)],.0098,.0008,x0=.0070); g.plate('post',[(.2250,.0790),(.2262,.0998),(.2292,.0998),(.2310,.0790)],.0014,.0003)
    # folding stock: hinge, two struts, shoulder plate
    g.plate('hinge',round_poly([(-.0960,.0460),(-.0980,.0560),(-.0960,.0680),(-.0800,.0700),(-.0800,.0440)],.003,1),.0170,.0015); g.turn('strut',[(-.0900,.0046),(-.2790,.0046)],.0575,x=-.0115,seg=3,half=False,far=(0,1),farseg=3); 
    g.plate('brace',round_poly([(-.2000,.0540),(-.2000,.0610),(-.1880,.0610),(-.1880,.0540)],.001,1),.0118,.0006,far=False)
    g.plate('butt',[(-.2915,-.0270),(-.2955,.0100),(-.2950,.0700),(-.2905,.0755),(-.2800,.0740),(-.2765,.0660),(-.2768,.0060),(-.2805,-.0255),(-.2865,-.0290)],.0150,.0022,smooth=50)
    g.part('Slide'); g.turn('knob',[(.0180,.0032),(.0290,.0032),(.0290,.0062),(.0310,.0070),(.0400,.0070),(.0420,.0055),(.0420,.0002)],.0680,axis='x',z=.1000,seg=3,half=False,sides='l',far=(0,3,6),farseg=3)
    g.part('Magazine'); s2=[]
    for y,z,b,w in((.028,.1075,.0175,.0112),(-.010,.1085,.0175,.0112),(-.050,.1115,.0175,.0112),(-.092,.1165,.0175,.0112),(-.132,.1230,.0175,.0112)): s2.append((z,y,b,w,7.,7.))
    g.loft('mag',s2,seg=6,dir=(.995,.09),far=(0,2,4),farcols=(0,2,4,6),dens=.85); g.plate('magfoot',round_poly([(.1025,-.1330),(.1035,-.1420),(.1440,-.1475),(.1450,-.1385),(.1420,-.1310)],.002,1),.0140,.0014)
    casing(g,.0050,.0190)
    return common(g,muzzle=(0,.058,.352),eject=((.0200,.0680,.0700),(1,.30,-.05),(0,1,0)),left=((0,.0315,.198),(.80,.02,.60),(0,1,0)),sight=(0,.1000,-.045),butt=(0,.022,-.295),slideBack=(0,0,-.058),magazineOut=(0,-.170,.022),magazineHold=(-.002,-.100,.117),chargeHold=(-.040,.076,.100))
def paint_smg(s):
    z,y,x=s.z,s.y,s.x; t=np.tan(np.radians(15)); a=z-y*t; side=np.abs(s.N[:,0])>.55
    k=s.on('receiver','well','guard','trigger','hinge','rear','ear','post','rearbase'); s.steel(k,(50,52,57),.50,seed=4,brown=.28); s.steel(s.on('barrel','strut','brace'),(62,63,68),.62,seed=5,brown=.3); k=s.on('barrel')
    for i in range(3): s.pocket(k&(np.abs(x)>.004),sd_box(z,y,.3110+i*.0125,.058,.0032,.0052,.002),.0014,.0003,.95)
    inn=k&(z>.334)&(np.hypot(x,y-.058)<.0065); s.c[inn]=lin(7,7,8); s.m[inn]=0; s.s[inn]=.1
    k=s.on('receiver'); f=k&side; q=s.pocket(f,sd_box(z,y,.0720,.0680,.0560,.0046,.0044),.0020,.0003); b=q>.5; s.c[b]=mix(lin(120,121,126),lin(60,61,66),fbm(s.P[b],(120,120,30),2)); s.s[b]=.6; s.m[b]=1; bd=sd_box(z,y,.0720,.0680,.0560,.0046,.0044); s.dirt=np.maximum(s.dirt,f*np.exp(-(bd/.0007)**2)*.9); s.cut(f&(q>.5),np.minimum(np.abs(z-.040),np.abs(z-.094)),.0008,.0005,.9)
    s.cut(f,np.abs(y-.0470),.0005,.0005,.5); s.pocket(f,sd_box(z,y,-.0350,.0605,.0300,.0070,.003),.0007,.0006); s.pocket(f,sd_box(z,y,.0400,.0405,.0480,.0030,.0025),.0006,.0005)
    for a1,b1 in((-.0640,.0400),(.0180,.0415),(.0700,.0415),(.1280,.0400),(-.0640,.0740)): s.screw(f,z,y,a1,b1,.0024,a1*300)
    d=np.hypot(z+.004,y-.0400); s.cut(f,np.abs(d-.0050),.0005,.0004,.7); s.cut(f,sd_line(z,y,(-.004,.0400),(.0065,.0440)),.0007,.0009,.3)
    top=k&(s.N[:,1]>.6); s.h-=top*np.exp(-((((z+.3)%.0100)-.005)/.0016)**2)*.0006*(z<.132)*(z>-.020)
    k=s.on('well')&side; s.pocket(k,sd_box(z,y,.1050,.0185,.0170,.0085,.003),.0007,.0005)
    k=s.on('fore'); s.rubber(k,(34,34,33),.34,seed=3); f=k&side
    for i in range(5): bd=sd_box(z,y,.1615+i*.0190,.0640,.0062,.0052,.005); s.pocket(f,bd,.0026,.0004,.95)
    for i in range(7): s.cut(f&(y<.0540)&(y>.0370),np.abs(z-.1560-i*.0140),.0010,.0014,.35)
    s.cut(k,np.abs(z-.1410),.0006,.0006,.8); s.screw(f,z,y,.2470,.0440,.0026,.5)
    k=s.on('grip'); s.rubber(k,(30,30,31),.30,seed=6); f=k&(np.abs(x)>.0075); d=sd_box(a,y,-.0005,-.0140,.0165,.0370,.007); s.cut(k,np.abs(d),.0006,.0005,.6); u,v=a+y*.6,a-y*.6; pat=np.minimum(np.abs(((u/.0026)%1)-.5)*2,np.abs(((v/.0026)%1)-.5)*2); ch=f&(d<-.001); s.h+=ch*(step(0,.7,pat)-.6)*.0006; s.dirt=np.maximum(s.dirt,ch*(1-step(0,.4,pat))*.35); s.screw(f,a,y,-.0005,.0300,.0026,.9)
    bk=k&(np.abs(x)<.0075); s.h-=bk*np.exp(-((((y+.2)%.0046)-.0023)/.0007)**2)*.0006*(np.abs(y+.014)<.040)
    k=s.on('butt'); s.rubber(k,(28,28,29),.28,seed=7); s.h-=(k&(s.N[:,2]<-.5))*np.exp(-((((y+.2)%.0056)-.0028)/.0009)**2)*.0010
    s.steel(s.on('knob'),(120,121,126),.62,seed=8); k=s.on('knob')&(np.abs(x)>.0305)&(np.abs(x)<.0405); s.h-=k*np.exp(-((((np.arctan2(y-.068,z-.100)/(2*PI)*18)%1)-.5)/.16)**2)*.0006
    s.steel(s.on('mag'),(58,59,63),.55,seed=12,brown=.25); s.rubber(s.on('magfoot'),(26,26,27),.33); k=s.on('mag')&side; c=.1075+step(.03,-.135,y)*0+np.interp(-y,[-.028,.010,.050,.092,.132],[.1075,.1085,.1115,.1165,.1230])
    for o in(-.0085,.0015): s.h+=k*np.exp(-((z-c-o)/.0019)**2)*.0008*(y<.004)*(y>-.128)
    for i in range(6): d=np.hypot(z-c-.0105,y+.012+i*.0190); s.h-=k*(d<.0024)*.0006; s.dirt=np.maximum(s.dirt,k*(d<.0024)*.95)
    k=s.on('post')&(y>.094); s.c[k]=lin(224,214,186); s.m[k]=0; s.s[k]=.35; s.keep[k]=1
# ================================================================================================ stocks of the long guns
def stock(g,name,zs,top,bot,half,sq_t,sq_b,far,seg=6,dens=1.,farcols=(0,2,4,6)):
    z=np.asarray(zs,float); T,B,W=sm(z,top),sm(z,bot),sm(z,half); g.loft(name,np.c_[z,(T+B)/2,(T-B)/2,W,sm(z,sq_t),sm(z,sq_b)],seg=seg,far=far,farcols=farcols,dens=dens); return T,B,W
def butt_ring(z,T,B,W,st,sb,seg=6): th=np.linspace(0,PI,seg+1); e=np.where(th<=PI/2,2/st,2/sb); c=np.cos(th); y=(T+B)/2+(T-B)/2*np.sign(c)*np.abs(c)**e; x=W*np.abs(np.sin(th))**e; x[[0,-1]]=0; return np.c_[-x,y,np.full(len(th),z)]
TOP=[(-.372,.0160),(-.352,.0170),(-.200,.0245),(-.130,.0285),(-.105,.0290),(-.088,.0275),(-.070,.0215),(-.050,.0175),(-.030,.0200),(-.012,.0280),(.006,.0390),(.022,.0480),(.030,.0500)]
BOT=[(-.372,-.1080),(-.352,-.1045),(-.200,-.0610),(-.120,-.0400),(-.090,-.0385),(-.070,-.0455),(-.054,-.0500),(-.040,-.0450),(-.022,-.0270),(-.004,-.0080),(.012,.0060),(.030,.0120)]
HALF=[(-.372,.0195),(-.352,.0205),(-.220,.0225),(-.120,.0205),(-.085,.0180),(-.050,.0175),(-.020,.0170),(.010,.0175),(.030,.0185)]
def paint_wood(s,name,seed,dark,light,smooth=.55):
    z,y,x=s.z,s.y,s.x; k=s.on(name); s.walnut(k,dark,light,smooth,seed=seed); pad=k&(z<-.3535); s.rubber(pad,(44,26,22),.25,seed=seed); s.cut(k,np.abs(z+.3535),.0010,.0007,.9); pl=k&(z<-.3520)&(z>-.3535); s.c[pl]=lin(12,12,12)
    s.h-=pad*np.exp(-((((y+.3)%.0075)-.00375)/.0012)**2)*.0008
    # checkering where the right hand holds the wrist
    ax=(z+.028)*.80-(y+.010)*.60; ay=(z+.028)*.60+(y+.010)*.80; d=sd_box(ax,ay,-.004,-.004,.0255,.0135,.006); f=k&(np.abs(x)>.0085)&(z>-.075)&(z<.012); s.cut(f,np.abs(d),.0006,.0005,.8); s.cut(f,np.abs(d+.0022),.0004,.0004,.5); ch=f&(d<-.0032); u,v=ax+ay*.62,ax-ay*.62; pat=np.minimum(np.abs(((u/.0023)%1)-.5)*2,np.abs(((v/.0023)%1)-.5)*2); s.h+=ch*(step(0,.7,pat)-.6)*.00045; s.dirt=np.maximum(s.dirt,ch*(1-step(0,.45,pat))*.5); s.s-=ch*.10
    cap=k&(y<-.0455)&(z>-.075)&(z<-.030); s.rubber(cap&(s.N[:,1]<-.75),(24,22,21),.4,seed=seed)
# ================================================================================================ pump shotgun
def shotgun():
    g=Gun('shotgun'); g.scale=.92; g.part('Body'); zs=[-.372,-.353,-.200,-.128,-.104,-.088,-.074,-.062,-.050,-.038,-.022,-.004,.014,.030]
    T,B,W=stock(g,'stock',zs,TOP,BOT,HALF,[(-.372,3.0),(-.12,2.4),(-.03,2.3),(.03,4.5)],[(-.372,2.6),(-.09,2.2),(-.03,2.3),(.03,4.5)],(0,2,4,6,8,10,13)); g.cap('buttend',butt_ring(-.372,T[0],B[0],W[0],3.0,2.6),(0,0,-1),dens=.5)
    rc=round_poly([(.0290,.0130),(.0290,.0520),(.0420,.0740),(.0560,.0795),(.2080,.0795),(.2080,.0180),(.1960,.0110),(.0420,.0100)],[.000,.000,.008,.010,.000,.000,.006,.000],1); g.plate('receiver',rc,.0188,.0042,smooth=34,rimdens=.75)
    guard(g,'guard',.0330,.0930,.0125,.0245,w=.0066,t=.0036); trigger(g,.0480,.0110)
    g.turn('barrel',[(.2040,.0132),(.2300,.0122),(.2300,.0110),(.4500,.0105),(.7420,.0102),(.7440,.0094),(.7440,.0082),(.7200,.0078),(.7198,.0002)],.0665,seg=5,far=(0,3,4,7),dens=.8); g.plate('rib',[(.2060,.0755),(.2060,.0815),(.7300,.0805),(.7300,.0755)],.0036,.0006,dens=.6,tol=.004); g.plate('bead',[(.7180,.0800),(.7190,.0850),(.7240,.0850),(.7250,.0800)],.0019,.0006,far=False)
    g.turn('tube',[(.2060,.0116),(.6060,.0116),(.6060,.0132),(.6090,.0142),(.6300,.0142),(.6360,.0120),(.6380,.0002)],.0385,seg=5,far=(0,1,4,6),dens=.8); g.plate('ring',[(.5900,.0360),(.5900,.0700),(.6020,.0700),(.6020,.0360)],.0128,.0012)
    # ---- pump
    g.part('Slide'); pr=[]
    for z,r in((.268,.0150),(.274,.0205),(.284,.0225),(.300,.0219),(.352,.0223),(.408,.0219),(.424,.0222),(.436,.0195),(.442,.0140)): pr.append((z,.0370,r*1.04,r,2.7,2.4))
    g.loft('pump',pr,seg=6,far=(0,2,4,6,8))
    hull(g,'Magazine',.0230,.1220); hull(g,'Shell')
    return common(g,muzzle=(0,.0665,.746),eject=((.0190,.0560,.1280),(1,.25,0),(0,1,0)),left=((0,.0135,.352),(.80,.02,.60),(0,1,0)),sight=(0,.0838,.050),butt=(0,-.046,-.373),slideBack=(0,0,-.082),magazineOut=(0,-.060,-.020),magazineHold=(0,-.002,.122),chargeHold=(0,.0135,.352))
def engrave(s,f,z,y,cz,cy,r):
    """a round ornament cut into steel, like on old doors: star in a ring"""
    R=np.hypot(z-cz,y-cy); s.cut(f,np.abs(R-r),.0003,.0004,.7); s.cut(f,np.abs(R-r*.86),.0002,.0003,.5); q=f&(R<r*.85); s.cut(q,star(z-cz,y-cy,r*.80,8,.60),.0003,.0004,.7); s.cut(q,star(z-cz,y-cy,r*.44,8,.62),.0003,.00035,.7)
def paint_shotgun(s):
    z,y,x=s.z,s.y,s.x; side=np.abs(s.N[:,0])>.55; paint_wood(s,'stock',41,(56,32,22),(128,80,50)); s.rubber(s.on('buttend'),(44,26,22),.22,seed=3); k=s.on('buttend'); s.h-=k*np.exp(-((((y+.3)%.0075)-.00375)/.0012)**2)*.0008
    s.steel(s.on('receiver','guard','trigger'),(84,86,92),.62,seed=14,brown=.22); s.steel(s.on('barrel','rib','tube','ring','bead'),(40,42,49),.70,seed=15,brown=.2); k=s.on('receiver'); f=k&side; bd=sd_box(z,y,.1280,.0560,.0370,.0105,.004); q=s.pocket(f&(x>0)|f,bd,.0024,.0003); b=q>.5; s.c[b]=mix(lin(150,151,156),lin(92,93,98),fbm(s.P[b],(140,140,30),2)); s.s[b]=.7; s.m[b]=1; s.dirt=np.maximum(s.dirt,f*np.exp(-(bd/.0008)**2)*.9)
    s.cut(f,np.abs(sd_box(z,y,.1180,.0450,.0830,.0300,.008)),.00035,.0004,.6); s.cut(f,np.abs(sd_box(z,y,.1180,.0450,.0812,.0282,.007)),.00025,.0003,.45); engrave(s,f,z,y,.0640,.0440,.0130); engrave(s,f,z,y,.1860,.0330,.0095)
    for a,b in((.0760,.0215),(.1060,.0215)): s.screw(f,z,y,a,b,.0028,a*90)
    un=k&(s.N[:,1]<-.6); s.pocket(un,sd_box(z,x*0,.1220,0,.0330,1,.0)*1.+0*x,.0020,.0005,.9); 
    k=s.on('barrel'); inn=k&(z>.70)&(np.hypot(x,y-.0665)<.0088)&(s.N[:,2]<.5); s.c[inn]=lin(7,7,8); s.m[inn]=0; s.s[inn]=.1; k=s.on('tube')&(z>.606); s.h-=k*np.exp(-((((np.arctan2(y-.0385,x)/(2*PI)*36)%1)-.5)/.16)**2)*.0004*(z>.610)*(z<.628)
    k=s.on('rib')&(s.N[:,1]>.7); s.h-=k*np.exp(-((((z+.3)%.0040)-.002)/.0007)**2)*.0004; s.dirt=np.maximum(s.dirt,k*np.exp(-((((z+.3)%.0040)-.002)/.0007)**2)*.35)
    s.steel(s.on('bead'),(196,150,70),.7,seed=2,brown=0); k=s.on('pump'); s.walnut(k,(56,32,22),(128,80,50),.50,seed=47); g=np.exp(-((((z-.2900)%.0125)-.00625)/.0022)**2)*(z>.2905)*(z<.4150); s.h-=k*g*.0018; s.dirt=np.maximum(s.dirt,k*g*.45); s.edge=np.maximum(s.edge,k*(z>.288)*(z<.418)*(1-g)*.35)
# ================================================================================================ hunting rifle
def rifle():
    g=Gun('rifle'); g.scale=.90; g.part('Body'); zs=[-.372,-.353,-.200,-.128,-.104,-.088,-.074,-.062,-.050,-.038,-.022,-.004,.014,.030]
    T,B,W=stock(g,'stock',zs,TOP,BOT,HALF,[(-.372,3.0),(-.12,2.4),(-.03,2.3),(.03,3.5)],[(-.372,2.6),(-.09,2.2),(-.03,2.3),(.03,3.0)],(0,2,4,6,8,10,13)); g.cap('buttend',butt_ring(-.372,T[0],B[0],W[0],3.0,2.6),(0,0,-1),dens=.5)
    zf=[.030,.060,.160,.260,.340,.388,.402,.410]; stock(g,'forend',zf,[(.030,.0500),(.200,.0520),(.402,.0540),(.410,.0510)],[(.030,.0120),(.060,.0080),(.160,.0070),(.300,.0150),(.385,.0230),(.402,.0270),(.410,.0360)],[(.030,.0185),(.120,.0205),(.250,.0190),(.385,.0155),(.402,.0140),(.410,.0070)],[(.03,3.5),(.2,5.),(.41,4.)],[(.03,3.0),(.2,2.5),(.41,2.2)],(0,2,4,5,7),dens=.95)
    g.loft('receiver',[(.0060,.0640,.0090,.0090,2.6,3.),(.0180,.0635,.0150,.0150,2.6,3.5),(.0240,.0630,.0170,.0166,2.6,4.),(.1950,.0630,.0170,.0166,2.6,4.),(.2050,.0640,.0145,.0145,2.2,2.6),(.2120,.0645,.0125,.0125,2.,2.)],seg=6,far=(0,2,3,5),dens=.95)
    g.turn('barrel',[(.2040,.0128),(.2500,.0118),(.4200,.0098),(.7900,.0082),(.8080,.0082),(.8080,.0094),(.8250,.0094),(.8270,.0084),(.8270,.0052),(.8120,.0045),(.8118,.0002)],.0645,seg=5,far=(0,2,3,7,9),dens=.8)
    g.plate('band',round_poly([(.3300,.0230),(.3300,.0760),(.3440,.0760),(.3440,.0230)],.001,1),.0182,.0014,far=False) if False else None
    g.plate('rear',round_poly([(.0300,.0775),(.0290,.0900),(.0330,.0935),(.0400,.0925),(.0560,.0775)],.0014,1),.0100,.0010,x0=.0021); g.plate('rearbase',[(.0310,.0775),(.0310,.0885),(.0400,.0885),(.0480,.0775)],.0023,.0,far=False)
    g.plate('ramp',[(.7540,.0715),(.7680,.0800),(.7900,.0800),(.7940,.0715)],.0046,.0008); g.plate('post',[(.7760,.0795),(.7772,.0915),(.7802,.0918),(.7840,.0795)],.0012,.0003)
    guard(g,'guard',.0330,.0950,.0105,.0235,w=.0066,t=.0036); trigger(g,.0480,.0095)
    # ---- bolt with its handle on the right
    g.part('Slide'); g.turn('bolt',[(-.0060,.0060),(-.0040,.0078),(.0100,.0080),(.0300,.0080)],.0640,seg=4,far=False); g.turn('arm',[(.0060,.0042),(.0290,.0040),(.0300,.0062),(.0340,.0086),(.0400,.0086),(.0440,.0060),(.0452,.0002)],.0600,axis='x',z=.0560,seg=3,half=False,sides='r',far=(0,3,6),farseg=3)
    g.part('Magazine'); g.plate('mag',[(.1010,.0200),(.0990,-.0440),(.1640,-.0400),(.1640,.0200)],.0125,.0022,dens=.9); g.plate('magfoot',[(.0960,-.0430),(.0960,-.0490),(.1670,-.0450),(.1670,-.0390)],.0142,.0014)
    casing(g,.0062,.0520,.0042)
    return common(g,muzzle=(0,.0645,.829),eject=((.0170,.0700,.1000),(1,.35,0),(0,1,0)),left=((0,.0100,.292),(.80,.02,.60),(0,1,0)),sight=(0,.0915,.034),butt=(0,-.046,-.373),slideBack=(0,0,-.070),magazineOut=(0,-.110,-.012),magazineHold=(0,-.047,.130),chargeHold=(.030,.062,.052))
def paint_rifle(s):
    z,y,x=s.z,s.y,s.x; side=np.abs(s.N[:,0])>.55; paint_wood(s,'stock',61,(50,34,24),(116,82,55)); s.rubber(s.on('buttend'),(44,26,22),.22,seed=3); k=s.on('buttend'); s.h-=k*np.exp(-((((y+.3)%.0075)-.00375)/.0012)**2)*.0008
    k=s.on('forend'); s.walnut(k,(50,34,24),(116,82,55),.55,seed=61); s.walnut(k&(z>.388),(34,20,14),(52,30,20),.6,seed=66); s.cut(k,np.abs(z-.388),.0006,.0005,.8); f=k&(np.abs(x)>.007)&(z>.2)&(z<.352); d=np.maximum(np.abs(z-.275)-.062,np.abs(y-(.0290+(z-.275)*.06))-.0100); s.cut(f,np.abs(d),.0006,.0005,.8); ch=f&(d<-.0016); u,v=z+y*.62,z-y*.62; pat=np.minimum(np.abs(((u/.0024)%1)-.5)*2,np.abs(((v/.0024)%1)-.5)*2); s.h+=ch*(step(0,.7,pat)-.6)*.00045; s.dirt=np.maximum(s.dirt,ch*(1-step(0,.45,pat))*.5)
    s.cut(s.on('forend')&(y<.0300)&(z<.098),np.abs(z-.0975),.0008,.0005,.9)
    s.steel(s.on('receiver','barrel','ramp','rear','post','rearbase'),(38,40,46),.70,seed=17,brown=.2); s.steel(s.on('guard','trigger'),(44,46,51),.64,seed=18); k=s.on('receiver'); f=k&(np.abs(x)>.004); bd=sd_box(z,y,.1050,.0715,.0400,.0072,.003); q=s.pocket(f,bd,.0022,.0003); b=q>.5; s.c[b]=mix(lin(158,159,164),lin(104,105,110),fbm(s.P[b],(140,140,30),2)); s.s[b]=.74; s.m[b]=1; s.dirt=np.maximum(s.dirt,f*np.exp(-(bd/.0008)**2)*.9)
    engrave(s,k&(np.abs(x)>.006),z,y,.1760,.0610,.0098); s.cut(f,np.abs(y-.0530),.0003,.0004,.4); s.cut(k,np.abs(z-.1950),.0006,.0006,.7)
    k=s.on('barrel'); inn=k&(z>.805)&(np.hypot(x,y-.0645)<.0056); s.c[inn]=lin(7,7,8); s.m[inn]=0; s.s[inn]=.1
    s.steel(s.on('bolt','arm'),(146,147,152),.74,seed=19,brown=.08); k=s.on('arm')&(np.abs(x)>.031)&(np.abs(x)<.041); s.h-=k*np.exp(-((((np.arctan2(y-.060,z-.056)/(2*PI)*16)%1)-.5)/.16)**2)*.0005
    s.steel(s.on('mag'),(52,53,58),.58,seed=20); s.steel(s.on('magfoot'),(40,41,45),.5,seed=21); k=s.on('mag')&side
    for i in range(3): s.h+=k*np.exp(-((z-.118-i*.0150)/.0020)**2)*.0008*(y<.004)*(y>-.034)
    k=s.on('post')&(y>.0865); s.c[k]=lin(232,222,190); s.m[k]=0; s.s[k]=.35; s.keep[k]=1
    k=s.on('ramp')&(s.N[:,1]>.6); s.h-=k*np.exp(-((((z+.3)%.0024)-.0012)/.0005)**2)*.0003
def paint_shells(s):
    k=s.on('casing','hull'); s.steel(k,(178,136,66),.66,seed=33,brown=.12); q=s.on('hull')&(((s.z>-.0178)&(s.z<.05))|(s.z>.1042)); s.rubber(q,(150,24,20),.42,seed=34,grain=.00002); s.cut(k,np.abs(np.hypot(s.x,s.y-np.where(s.z>.06,.023,0))-.0030)+(np.abs(s.N[:,2])<.7)*1.,.0004,.0004,.8)
ALL=((pistol,paint_pistol),(smg,paint_smg),(shotgun,paint_shotgun),(rifle,paint_rifle))
