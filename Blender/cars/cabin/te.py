"""Tesla Model 3: bare dashboard with a dark air slot and a strip of light wood from door to door, one big screen in the middle, round wheel with two scroll balls, no lever, glass roof"""
from co import *
from on import place,lower
from atlas import BOX
import cars
from cabin import tree
def header(sh,bars,w=.60):
    """lining under the glass roof: over the windscreen and across the middle, as in the real car. bars = [(front z, rear z)]"""
    from mathutils import Vector
    new=[]
    for z1,z0 in bars:
        X=np.linspace(-w,w,13);Z=np.linspace(z1,z0,5);P=np.array([[(x,3-(sh.tg.ray_cast(Vector((x,3,z)),Vector((0,-1,0)),4)[3] or 1.6)-.022,z) for z in Z] for x in X]);new.append(quads(P).reshape(-1,3,3))
    sh.body=np.concatenate([sh.body,*new]);sh.all=np.concatenate([sh.body,sh.door]);sh.tb=tree(sh.all)
def woodstrip(B,outline,zf,box,per=1.45):
    T=sheet(outline,[],.04);B.add(lift(T,zf),uv=wooduv(T,box,per),face=(0,1.,-2),crease=40);q=offset(outline,.002);P=np.stack([lift(outline,zf),lift(q,zf)+V3(0,0,.002),lift(q,zf)+V3(0,0,.012)],1);P=np.concatenate([P,P[:1]]);B.add(quads(P),spread([41]*2,len(P)),away=lift(outline.mean(0)[None],zf)[0]+V3(0,0,.02),crease=50)
def tesla(sh):
    header(sh,[(.235,.02),(-.50,-.60)]);C=cars.onix0(sh);hx=-.37;C.update(eye=(hx,1.190,-.070),hub=(hx,.868,.420),tilt=24,seat=(hx,.545,-.150),floor=.300,sill=.370,wall=1.00,back=-1.15,cowl=.62,rear=(.520,-1.00,1.30),rooftop=1.40,wmax=.84,mirror=(0,1.292),cowlclean=True,pillar=29,cloth=None,insert=27,plain=41,seatback=41,concell=27,armcell=27,pocket=27,carpet=34,
        belt=line([-1.,-.7,-.4,-.2,.1,.3,.5,.7,.9],[1.058,1.030,1.008,.988,.968,.958,.948,.938,.94]),stackend=(.560,.640),contop=.500,gear=.26,conback=-.34,floorw=.70,tunnel=(.10,.06),lever='none',conw=.19,surround=27,visx=.33)
    C['doorz']=(.740,-.310,-1.08);C['cardfront']=.86;C['liner']=lambda m,n:29;C.pop('linerline',None)
    C['dash']=dict(C['dash'],top=.945,z=.665,wall=1.00,low=.60,sweep=.030,bump=lambda x:0.,cells=[27]*8+[27]*4+[6]);C['dash'].pop('hz',None)
    C['wheel']=dict(rim=.181,rimcell=41,pad=(.066,.056),square=2.4,wide=.10,spokes=[(90,.056,.040,27),(270,.056,.040,27),(180,.052,.040,33)],padcell=27,mark=.004,switches=False,balls=True)
    L=tilt(11);sc=V3(0,.858,.560);g=lambda x,y,z=0.:sc+L@V3(x,y,z);W_,H_=.350,.2074
    C['needles']=[dict(kind='digits',at=tuple(g(-.128,.070,-.0040)),tilt=11,size=.030)]
    def make(I,D,sh,C):
        d=common(I,D,sh,C);B=I;W=.730;zf=lambda x,y:np.interp(y,[.55,.70,.83,.90,.95],[.600,.612,.628,.634,.642])+.10*np.maximum(0,np.abs(x)-.35)**2
        # padded top edge, dark slot for the air, wood, bright line
        panel(B,S([(-W,.914,.006),(-W,.946,.012),(W,.946,.012),(W,.914,.006)],4),[],lambda x,y:zf(x,y)-.012+.6*np.maximum(0,y-.934)**1.0,27,back=.09,edge=.006)
        panel(B,S([(-W,.884,.002),(-W,.918,.002),(W,.918,.002),(W,.884,.002)],2),[],lambda x,y:zf(x,y)+.022,6,back=.01,edge=.001)
        for y in(.906,.896): rbox_line(B,W-.01,y,zf,.012,41)
        woodstrip(B,S([(-W,.838,.003),(-W,.886,.003),(W,.886,.003),(W,.838,.003)],2),lambda x,y:zf(x,y)-.008,BOX['wood_oak'])
        rbox_line(B,W-.004,.834,zf,-.009,33,.0065)
        lower(B,zf,W,.834,[(.118,.832),(.32,.832),(.50,.832),(W,.832)],.600,27)
        panel(B,S([(-.125,.832,.004),(.125,.832,.004),(.118,.600,.02),(-.118,.600,.02)],3),[],lambda x,y:zf(x,y)+.010,27,back=.10,edge=.006)
        # the screen on its arm
        rbox(B,g(0,-.010,.045),(.120,.080,.080),41,.016,L,2)
        P=Bag();o=box(-W_/2-.011,W_/2+.011,-H_/2-.011,H_/2+.011,.012,4);panel(P,o,[],lambda x,y:0*x,36,back=.016,edge=.0035,rim=41,look=(0,0,-3));P.add(lift(sheet(o,[],.2),lambda x,y:0*x+.0165)[:,::-1],41,face=(0,0,3));P.move(L,sc);B.join(P);n=-L[:,2];pic(B,g(0,0,-.0012),n,W_,H_,'screen_map');rbox(B,g(-.128,.070,-.0018),(.078,.044,.0022),36,.001,L,0)
        # console: gloss tray between two bright edges
        y0,z0=C['stackend'];t=C['contop']+.003;zb=C['conback']
        for s in(-1,1): tube(B,[V3(s*.108,y0+.050,z0+.01),V3(s*.092,y0+.004,z0-.06),V3(s*.080,t+.010,z0-.20),V3(s*.076,t+.001,.24),V3(s*.076,t,.02)],[.0042]*5,33,6)
        P=np.array([[(s*.074,y,z) for y,z in((y0+.030,z0),(y0+.002,z0-.06),(t+.010,z0-.20),(t+.003,.24),(t+.002,.02))] for s in(-1,1)]);B.add(quads(P),36,face=(0,3,-.5))
    C['make']=make;return C
def rbox_line(B,W,y,zf,dz,cell,h=.0045):
    """thin bar across the car that follows the front of the dashboard"""
    X=np.linspace(-W,W,15);z=np.array([float(zf(x,y)) for x in X])+dz;P=np.array([[(x,y+h/2,q+.004),(x,y+h/2,q),(x,y-h/2,q),(x,y-h/2,q+.004)] for x,q in zip(X,z)]);B.add(quads(P),cell,face=(0,y,-3),crease=50)
if not hasattr(cars,'onix0'): cars.onix0=cars.CARS['onix']
cars.CARS['tesla']=tesla
