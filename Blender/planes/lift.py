"""What the F-35 needs to stand in the air: a door over the fan behind its cockpit and two behind it, two doors below the fan, the fan, two doors under the tail, and its
nozzle on two pieces of pipe that bend it down.
  python3 Blender/planes/lift.py <Assets> [f35] [--open]
Takes the near level of Planes/Models/<id>.kmesh, cuts the doors out of its skin and puts dark rooms behind them, takes its nozzle away, and writes all that moves into
<id>_lift.kmesh, every shape from its own hinge, and the numbers of the movement into "lift" of <id>.json: "leaves" in the order of the shapes with the hinge ("at"), the axis, the
degrees, the share of the whole change in which each one moves ("from", "to"), and the leaf that carries it ("under", -1 = the plane); "fan" = the shape that spins, "nozzle" = the
leaf that carries the flame. Comes after gear.py, levels.py and roof.py. The skin is cut once: for another go take the kmesh of before. Unity space: x right, y up, z to the nose."""
import sys,os,json,math,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import gear as G
from roof import corners,split,part,level,add,count,flat
from levels import thin
V=G.V
WHITE,DARK,BLACK,PIPE,RING,BLADE,HUB=(.0100,.6284),(.6641,.0156),(.7073,.0483),(.6956,.0190),(.6018,.0190),(.6750,.0483),(.6282,.0483)            # plain spots of f35_albedo.png
GAP=.005                                                          # m between a door and its hole
# ---------- the skin as a height over the ground plan
class Skin:
    """the outermost skin above (up=1) or below (up=-1): its height at a place"""
    def __init__(s,Q,up): s.q=Q[:,:,:3]; s.up=up; a,b,c=s.q[:,0],s.q[:,1],s.q[:,2]; s.d=(b[:,0]-a[:,0])*(c[:,2]-a[:,2])-(c[:,0]-a[:,0])*(b[:,2]-a[:,2]); s.q=s.q[abs(s.d)>1e-9]; s.d=s.d[abs(s.d)>1e-9]
    def all(s,x,z):
        a,b,c=s.q[:,0],s.q[:,1],s.q[:,2]; v=((x-a[:,0])*(c[:,2]-a[:,2])-(c[:,0]-a[:,0])*(z-a[:,2]))/s.d; w=((b[:,0]-a[:,0])*(z-a[:,2])-(x-a[:,0])*(b[:,2]-a[:,2]))/s.d; k=(v>=-1e-5)&(w>=-1e-5)&(v+w<=1+1e-5); return (a[k,1]+v[k]*(b[k,1]-a[k,1])+w[k]*(c[k,1]-a[k,1]))*s.up
    def at(s,x,z):
        for e in(0,.01,.03):
            for dx,dz in((0,0),(-e,0),(e,0),(0,-e),(0,e)):
                h=s.all(x+dx,z+dz)
                if len(h): return h.max()*s.up
        raise SystemExit(f'no skin at {x:.2f} {z:.2f}')
    def on(s,x,z):
        """the place on the skin; behind its end (the tail is cut in teeth) the last one before it"""
        for k in range(60):
            if len(s.all(x,z+.01*k)): return V(x,s.at(x,z+.01*k),z+.01*k)
        return V(x,s.at(x,z),z)
def prism(poly,inset=0.):
    """a convex outline [(x, z)] as planes (n, d) with n.p >= d inside"""
    P=np.array(poly,float); m=P.mean(0); R=[]
    for a,b in zip(P,np.roll(P,-1,0)): e=(b-a)/np.linalg.norm(b-a); n=V(-e[1],0,e[0]); n=n if n[0]*(m-a)[0]+n[2]*(m-a)[1]>0 else -n; R.append((tuple(n),n[0]*a[0]+n[2]*a[1]+inset))
    return R
def along(poly,step=.13,inset=0.):
    """points on an outline, one after the other, its corners among them"""
    P=np.array(poly,float); m=P.mean(0); P=m+(P-m)*(1-inset/np.abs(P-m).max()); R=[]
    for a,b in zip(P,np.roll(P,-1,0)): n=max(1,math.ceil(np.linalg.norm(b-a)/step)); R+=[a+(b-a)*k/n for k in range(n)]
    return np.array(R)
def deep(Q,skin):
    """how far a polygon lies behind the outermost skin: two skins cross in some places, and the one behind belongs to the door as well"""
    c=Q[:,:3].mean(0); h=skin.all(c[0],c[2]); return h.max()-c[1]*skin.up if len(h) else 0.
def outward(Q,up,tail):
    """a face of the skin, and not the side of a plate or the inner side that the model has at the open end of its round tail"""
    n=np.cross(Q[1,:3]-Q[0,:3],Q[2,:3]-Q[0,:3]); c=Q[:,:3].mean(0); return n[0]*c[0]+n[1]*c[1]>.5*np.linalg.norm(n)*math.hypot(c[0],c[1]) if tail else n[1]*up>-.02*np.linalg.norm(n)
def lining(s,leaf,skin,th,end,u,nx=6,step=.28):
    """the inner side of a door: an even plate th behind its skin"""
    P=np.array(leaf,float); z0,z1=max(P[:,1].min()+GAP,end),P[:,1].max()-GAP; zs=np.linspace(z0,z1,max(2,math.ceil((z1-z0)/step)+1)); L=[]
    for z in zs:
        x=[a[0]+(b[0]-a[0])*(z-a[1])/(b[1]-a[1]) for a,b in zip(P,np.roll(P,-1,0)) if (a[1]-z)*(b[1]-z)<=0 and abs(a[1]-b[1])>1e-9]; L.append(np.array([skin.on(q,z) for q in np.linspace(min(x)+GAP,max(x)-GAP,nx+1)])-V(0,skin.up*th,0))
    for A,B in zip(L,L[1:]): strip(s,A,B,u,lambda m:V(0,-skin.up,0),False)
# ---------- faces between two lines
def strip(s,A,B,u,inside,closed=True):
    """a wall between the line A and the line B (as many points each); inside = a point, or a function of a place, that the wall looks at"""
    n=len(A)
    for i in range(n if closed else n-1):
        j=(i+1)%n; q=np.array([A[i],A[j],B[j],B[i]]); m=q.mean(0); k=np.cross(q[2]-q[0],q[3]-q[1])
        if np.linalg.norm(k)<1e-7: continue
        look=(inside(m) if callable(inside) else V(*inside)-m)
        good=[x for x in range(4) if np.linalg.norm(q[x]-q[(x+1)%4])>1e-5]; q=q[good]
        if len(q)>=3: s.face(q,u,look)
def rod(s,pts,w,h,u):
    for a,b in zip(pts,pts[1:]): s.beam(a,b,w,h,u)
def bore(s,c,prof,u,n=24):
    """the inside of a round shaft about the y axis: prof = [(y, radius)] from above"""
    a=np.arange(n)*2*math.pi/n; L=[np.stack([c[0]+np.cos(a)*r,np.full(n,y),c[1]+np.sin(a)*r],1) for y,r in prof]
    for A,B in zip(L,L[1:]): strip(s,A,B,u,lambda m:V(c[0]-m[0],.0 if abs(A[0,1]-B[0,1])>.02 else 1.,c[1]-m[2]))
def plate(s,poly,y,c,r,u,up,n=24):
    """a flat plate with the outline poly and a round hole"""
    P=np.array(poly,float); ang=sorted(set(np.round(np.r_[np.arange(n)*2*math.pi/n,np.arctan2(P[:,1]-c[1],P[:,0]-c[0])%(2*math.pi)],6))); O=[];I=[]
    for a in ang:
        d=np.array([math.cos(a),math.sin(a)]); far=1e9
        for p,q in zip(P,np.roll(P,-1,0)):
            e=q-p; D=d[0]*e[1]-d[1]*e[0]
            if abs(D)<1e-9: continue
            w=p-np.array(c); t=(w[0]*e[1]-w[1]*e[0])/D; k=(w[0]*d[1]-w[1]*d[0])/D
            if t>0 and -1e-6<=k<=1+1e-6: far=min(far,t)
        O.append(V(c[0]+d[0]*far,y,c[1]+d[1]*far)); I.append(V(c[0]+d[0]*r,y,c[1]+d[1]*r))
    strip(s,np.array(O),np.array(I),u,lambda m:V(0,up,0))
# ---------- cutting
def opening(l,poly,up,leaves,band,th=.03,inner=WHITE,ribs=(),end=-99.,behind=.12):
    """cuts an outline out of the skin above or below -> (level with the hole, [every leaf as a level, not yet moved to its hinge], skin, rim of the hole); end = z where the skin ends, behind = m that a second skin may lie behind the first"""
    T,m=flat(l); q=l['p'][T]; P=np.array(poly); a,b=P.min(0),P.max(0); near=(q[:,:,0].max(1)>a[0])&(q[:,:,0].min(1)<b[0])&(q[:,:,2].max(1)>a[1])&(q[:,:,2].min(1)<b[1])&(m!='glass')&(q[:,:,1].mean(1)*up>band*up)
    skin=Skin(corners(l,T[near]),up); hole=prism(poly); rest=[]; made=[]; R=along(poly,.055); line=lambda R:np.array([skin.on(x,max(z,end)) for x,z in R]); rim=line(R)-V(0,up*.004,0)
    for t in T[near]: rest+=part(corners(l,t),hole,None)[1]
    for leaf in leaves:
        H=prism(leaf,GAP); good=[]
        for t in T[near]:
            for Q in part(corners(l,t),H,None)[0]: good+=[Q] if outward(Q,up,end>-99) and deep(Q,skin)<behind else []
        outer=level({'body':good}); back=V(0,-up*th,0); s=G.Shape(); lining(s,leaf,skin,th,end,inner)
        A=line(along(leaf,.06,inset=GAP)); mid=A.mean(0); strip(s,A+back*.15,A+back,inner,lambda m:(m-mid)*V(1,0,1))
        for w in ribs: L=[V(x,skin.at(x,z)-up*(th+.02),z) for x,z in zip(np.linspace(w[0][0],w[1][0],4),np.linspace(w[0][1],w[1][1],4))]; rod(s,L,.045,.045,inner)
        made.append(add(outer,s.level()))
    K=np.ones(len(T),bool); K[np.where(near)[0]]=False; return add(G.kept(l,K),level({'body':rest})),made,skin,rim
def hung(l,at): return dict(l,p=l['p']-at)
# ---------- the F-35
def f35(l,say=print):
    shapes=[]; J=[]; fixed=G.Shape()
    def leaf(l,at,axis,angle,a,b,under=-1): ax=V(*axis); ax=ax/np.linalg.norm(ax); shapes.append(hung(l,V(*at))); J.append(dict(at=V(*at),axis=ax,angle=angle,a=a,b=b,under=under)); return len(J)-1
    # its nozzle: the loose petals at the end
    c,lo,hi=G.loose(l); petals=((lo>V(-.67,-.67,-5.62))&(hi<V(.67,.67,-4.78))).all(1); nozzle=G.kept(l,petals[c]); l=G.kept(l,~petals[c]); was=count(nozzle); nozzle=thin(nozzle,dict(body=2800),.02,6.,False); say('nozzle',was,'->',count(nozzle))
    # over the fan, with its hinge behind
    c0=(0.,2.50); top=[(-.62,1.72),(.62,1.72),(.62,2.90),(.40,3.25),(-.40,3.25),(-.62,2.90)]; r=.55
    l,(lid,),sk,rim=opening(l,top,1,[top],.5,th=.045,ribs=[((-.55,2.05),(.55,2.05)),((-.55,2.50),(.55,2.50)),((-.50,2.92),(.50,2.92)),((-.30,1.80),(-.30,3.15)),((.30,1.80),(.30,3.15))]); leaf(lid,(0,sk.at(0,1.73)+.004,1.72+GAP),(1,0,0),-65,0.,.42)
    low=rim.copy(); low[:,1]=.60; mid=V(0,.7,c0[1]); strip(fixed,rim,low,DARK,lambda m:mid*V(1,0,1)-m*V(1,0,1)); plate(fixed,top,.60,c0,r+.05,DARK,1); bore(fixed,c0,[(.60,r+.05),(.575,r+.015),(.52,r),(-.44,r)],BLACK)
    # two behind it for more air, with their hinges at the sides
    aux=[(-.46,.66),(.46,.66),(.46,1.58),(-.46,1.58)]; l,two,sk,rim=opening(l,aux,1,[[(-.46,.66),(0,.66),(0,1.58),(-.46,1.58)],[(0,.66),(.46,.66),(.46,1.58),(0,1.58)]],.5,th=.03)
    for q,k in zip(two,(-1,1)): leaf(q,(k*(.46-GAP),sk.at(k*.455,1.12)+.002,0),(0,0,1),-k*82,.05,.45)
    low=rim.copy(); low[:,1]=.48; mid=V(0,.7,1.12); strip(fixed,rim,low,DARK,lambda m:mid*V(1,0,1)-m*V(1,0,1)); fixed.face([V(-.46,.48,.66),V(.46,.48,.66),V(.46,.48,1.58),V(-.46,.48,1.58)],BLACK,V(0,1,0))
    for z in np.arange(.78,1.5,.12): fixed.beam((-.46,.66,z),(.46,.66,z),.02,.10,PIPE)
    # below the fan
    bel=[(-.54,1.95),(.54,1.95),(.54,3.05),(-.54,3.05)]; l,two,sk,rim=opening(l,bel,-1,[[(-.54,1.95),(0,1.95),(0,3.05),(-.54,3.05)],[(0,1.95),(.54,1.95),(.54,3.05),(0,3.05)]],-.3,th=.03,behind=.16)
    for q,k in zip(two,(-1,1)): a,b=V(k*(.54-GAP),sk.at(k*.53,1.97),1.95),V(k*(.54-GAP),sk.at(k*.53,3.03),3.05); leaf(q,(a+b)/2-V(0,.002,0),b-a,k*96,.08,.45)
    high=rim.copy(); high[:,1]=-.50; mid=V(0,0,c0[1]); strip(fixed,rim,high,DARK,lambda m:mid-m*V(1,0,1)); plate(fixed,bel,-.50,c0,r-.03,DARK,-1); bore(fixed,c0,[(-.44,r),(-.50,r-.03)],BLACK)
    for z in np.linspace(-.40,.40,5)+c0[1]: fixed.beam((-.53,-.58,z),(.53,-.58,z),.016,.13,PIPE)
    # under the tail: open to the end of the hull, whose teeth stay above
    Z0,Z1,Ze,X=-3.42,-5.10,-4.93,.64; tail=[(-X,Z1),(X,Z1),(X,Z0),(-X,Z0)]; l,two,sk,rim=opening(l,tail,-1,[[(-X,Ze),(0,Ze),(0,Z0),(-X,Z0)],[(0,Ze),(X,Ze),(X,Z0),(0,Z0)]],-.05,th=.025,end=Ze)
    for q,k in zip(two,(-1,1)): a,b=V(k*(X-GAP),sk.at(k*(X-.01),-4.90),-4.90),V(k*(X-GAP),sk.at(k*(X-.01),Z0),Z0); leaf(q,(a+b)/2,b-a,k*104,0.,.35)
    def section(z):
        R=float(np.interp(z,[Ze,-4.75],[.60,.65])); y=sk.at(X-.01,max(z,-4.90)); a=np.linspace(math.pi,0,15); return np.array([V(-X,y,z),V(-X,min(-.1,y+.05),z)]+[V(math.cos(t)*R,math.sin(t)*R,z) for t in a]+[V(X,min(-.1,y+.05),z),V(X,y,z)])
    zs=[Z0,-3.9,-4.4,-4.75,Ze]; S=[section(z) for z in zs]
    for A,B in zip(S,S[1:]): strip(fixed,A,B,BLACK,lambda m:V(0,-.05,m[2])-m,False)
    for a,b in zip(S[0],S[0][1:]): fixed.face([V(0,-.1,Z0),a,b],BLACK,V(0,0,-1))
    flat0=[V(-X,sk.at(-X+.01,Z0),Z0)]+[V(x,sk.at(x,Z0),Z0) for x in np.linspace(-.5,.5,9)]+[V(X,sk.at(X-.01,Z0),Z0)]
    for a,b in zip(flat0,flat0[1:]): fixed.face([V(0,-.1,Z0),a,b],BLACK,V(0,0,-1))
    # the pipe: two bends before the nozzle; a ball at every joint keeps it shut while it turns
    P=[-4.15,-4.45,-4.75]; R=.54; ball=lambda s,r:s.turned(V(0,0,0),(0,0,-1),[(math.sin(t)*r,math.cos(t)*r) for t in np.linspace(-1.1,.9,7)],PIPE,20); last=-1
    for k in range(3):
        s=G.Shape(); ball(s,R-.008*(k==0)); at=V(0,0,P[k]-(P[k-1] if k else 0))
        if k<2: L=P[k]-P[k+1]; s.turned(V(0,0,0),(0,0,-1),[(0,R),(L-.07,R,1),(L-.07,R+.03,1),(L-.01,R+.03,1),(L-.01,R,1)],RING,20)
        else: s.turned(V(0,0,0),(0,0,-1),[(0,R),(.06,R+.04),(.12,R+.05)],RING,20)
        if k==2:                                                     # what one sees in the nozzle from behind: the end of the engine, with the ring that holds the flame
            a=np.arange(25)*2*math.pi/24; E=np.stack([np.cos(a),np.sin(a),0*a],1); z=lambda d:V(0,0,d)
            for r0,r1,d0,d1,u in((.60,.44,-.10,-.02,DARK),(.44,.41,-.02,-.02,RING),(.41,.20,-.02,-.02,BLACK),(.20,.0,-.02,-.16,DARK)):
                for m in range(24): f=np.array([E[m]*r0+z(d0),E[m+1]*r0+z(d0),E[m+1]*r1+z(d1),E[m]*r1+z(d1)]); s.face(f if r1 else f[:3],u,V(0,0,-1))
            for m in range(12): b=2*math.pi*(m+.5)/12; e,t=V(math.cos(b),math.sin(b),0),V(-math.sin(b),math.cos(b),0)*.014; s.face([e*.19+t+z(-.06),e*.43+t+z(-.06),e*.43-t+z(-.06),e*.19-t+z(-.06)],RING,V(0,0,-1))
        q=s.level(); last=leaf(q if k<2 else add(q,hung(nozzle,V(0,0,P[2]))),(0,0,0),(1,0,0),-95/3,.30,1.,last); J[last]['at']=at
    # the fan: blades that stand across, seen from both sides
    s=G.Shape(); n=18
    for i in range(n):
        a=2*math.pi*i/n; e,t=V(math.cos(a),0,math.sin(a)),V(-math.sin(a),0,math.cos(a)); q=[]
        for rr,ch,tw in((.15,.075,62),(.35,.085,48),(r-.012,.095,36)): d=t*math.cos(math.radians(tw))+V(0,1,0)*math.sin(math.radians(tw)); q.append((e*rr-d*ch/2*1.6,e*rr+d*ch/2*1.6))
        for (a0,a1),(b0,b1) in zip(q,q[1:]):
            f=np.array([a0,a1,b1,b0]); w=np.cross(f[2]-f[0],f[3]-f[1])
            s.face(f,BLADE,w); s.face(f,BLADE,-w)
    s.turned(V(0,-.07,0),(0,1,0),[(0,0),(0,.17,1),(.07,.17),(.15,.145),(.21,.09),(.24,0)],HUB,20)
    for k in range(3): a=2*math.pi*k/3; s.beam(V(math.cos(a)*.06,.155,math.sin(a)*.06),V(math.cos(a+.5)*.13,.10,math.sin(a+.5)*.13),.02,.02,WHITE)     # so that one sees it turn
    shapes.append(s.level()); body=add(l,fixed.level()); say('rooms',count(fixed.level()),'body',count(body),'shapes',[count(x) for x in shapes]); return body,shapes,J,dict(fan=len(shapes)-1,spin=V(c0[0],.34,c0[1]),nozzle=last)
def turned(J,shapes,o,share):
    """all leaves where they are at a share of the change (0 shut, 1 open) -> levels in the space of the plane"""
    M=[]; out=[]
    for j,l in zip(J,shapes):
        k=min(1,max(0,(share-j['a'])/(j['b']-j['a']))); k=k*k*(3-2*k); R=G.rot(j['axis'],j['angle']*k); at=j['at']
        if j['under']>=0: R0,t0=M[j['under']]; R,at=R0@R,R0@at+t0
        M.append((R,at)); q=dict(l); q['p']=l['p']@R.T+at; q['n']=l['n']@R.T; out.append(q)
    q=dict(shapes[o['fan']]); q['p']=q['p']+o['spin']; return out+[q]
if __name__=='__main__':
    A=sys.argv[1]+'/Planes/Models/'; i=([x for x in sys.argv[2:] if x[0]!='-'] or ['f35'])[0]; J=json.load(open(A+i+'.json'))
    if 'lift' in J: raise SystemExit(i+' is done already, see the top of this file')
    L=G.read(A+i+'.kmesh'); was=count(L[0]); L[0],shapes,leaves,o=f35(L[0]); print(i,'near level',was,'->',count(L[0]))
    J['lift']=dict(leaves=[{'at':G.xyz(j['at']),'axis':G.xyz(j['axis']),'angle':round(j['angle'],2),'from':j['a'],'to':j['b'],'under':j['under']} for j in leaves],fan=o['fan'],spin=G.xyz(o['spin']),nozzle=o['nozzle'])
    for s in shapes: s['c']=np.tile(np.array([255,0,0,255],'u1'),(len(s['p']),1))
    G.write(A+i+'.kmesh',L); G.write(A+i+'_lift.kmesh',shapes); json.dump(J,open(A+i+'.json','w'),indent=1,ensure_ascii=False)
