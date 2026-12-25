"""Builds the final clip set from motion capture and from hand-made poses. Output: cast/clips.pkl"""
import sys; sys.path.insert(0,'/home/claude/work/life/src')
from motion import *
def face(c,ang=0.,at=None):
    """hips look along +z (mean over the clip, or at one frame), centred on the spot"""
    R=q2mat(c.q[:,0]); f=R[:,:,2]; f=f.mean(0) if at is None else f[at]; turn(c,-np.arctan2(f[0],f[2])+np.radians(ang)); c.p=c.p-[*([c.p[:,0].mean() if at is None else c.p[at,0]]),0,c.p[:,2].mean() if at is None else c.p[at,2]]; return c
def seg(name,a,b,**k): c=retarget(name,**k); return cut(c,int(a*FPS),int(b*FPS))
def still_loop(name,a,b,lo,hi,blend=.5,ang=0.):
    """best repeating piece of somebody standing on the spot"""
    c=seg(name,a,b); F=feat(c); n=len(F); m=int(blend*FPS); best=(1e9,0,0)
    for i in range(m,n-int(lo*FPS)):
        for L in range(int(lo*FPS),min(int(hi*FPS),n-i-1)+1):
            d=np.linalg.norm(F[i]-F[i+L])
            if d<best[0]: best=(d,i,L)
    d,i,L=best; q=c.q[i:i+L].copy(); p=c.p[i:i+L].copy()
    for t in range(L-m,L):
        w=(t-(L-m)+1)/(m+1); w=w*w*(3-2*w); q[t]=slerp(q[t],c.q[i-L+t],w); p[t]=p[t]*(1-w)+c.p[i-L+t]*w
    o=Clip(q,p,name,True); face(o,ang); ground(o); o.err=d; return o
def speed(c,k,rev=False):
    """plays k times faster (resampled), optionally backwards"""
    n=len(c.q); m=max(2,int(round(n/k))); t=np.linspace(0,n-1,m); 
    if rev: t=t[::-1]
    a=np.floor(t).astype(int); b=np.minimum(a+1,n-1); w=(t-a)[:,None]; q=slerp(c.q[a],c.q[b],w[:,:,None]); p=c.p[a]*(1-w)+c.p[b]*w; return Clip(q,p,c.name,c.loop)
def fade(a,b,n):
    """last n frames of a melt into the first n of b"""
    w=((np.arange(n)+1)/(n+1))[:,None]; q=slerp(a.q[-n:],b.q[:n],w[:,:,None]); p=a.p[-n:]*(1-w)+b.p[:n]*w; return Clip(np.concatenate([a.q[:-n],q,b.q[n:]]),np.concatenate([a.p[:-n],p,b.p[n:]]),a.name)
def curl(c,deg):
    """closes the hands a little more"""
    for s,k in(('L',1),('R',-1)): q=mat2q(rot([0,0,1],np.radians(-deg*k))[None]); c.q[:,ID['Fingers'+s]]=qmul(c.q[:,ID['Fingers'+s]],np.repeat(q,len(c.q),0))
    return c
# ------------------------------------------------------------------ hand-made poses
J=ref()['J']
def frame(d,pole): d=d/np.linalg.norm(d); f=pole-(pole@d)*d; f/=np.linalg.norm(f); return np.stack([np.cross(d,f),d,f],1)
def two_bone(Rw,Pw,up,mid,end,target,pole,rest_pole):
    a=J[ID[mid]]-J[ID[up]]; b=J[ID[end]]-J[ID[mid]]; la,lb=np.linalg.norm(a),np.linalg.norm(b); H=Pw[ID[up]]; t=np.asarray(target,float)-H; d=min(np.linalg.norm(t),(la+lb)*.999); t=t/np.linalg.norm(t); pole=np.asarray(pole,float); f=pole-(pole@t)*t; f/=np.linalg.norm(f); ca=(la*la+d*d-lb*lb)/(2*la*d); k=H+t*la*ca+f*la*np.sqrt(max(0,1-ca*ca)); e=H+t*d
    rp=np.asarray(rest_pole,float); Rw[ID[up]]=frame(k-H,f)@frame(a,rp).T; Rw[ID[mid]]=frame(e-k,f)@frame(b,rp).T; Pw[ID[mid]]=k; Pw[ID[end]]=e
def pose(hips,lean=0,yaw=0,bend=0,head=0,hands=None,feet=None,elbow=((.6,-.8,-.5),(-.6,-.8,-.5)),knee=((.15,.5,1),(-.15,.5,1)),foot=(0,0),grip=20,roll=0,tilt=0,palm=None):
    """lean: hips pitch back (+) in degrees, bend: spine forward, hands/feet: targets (left, right) in model space; person's left = +x"""
    Rw=np.tile(np.eye(3),(len(BONES),1,1)); Pw=np.zeros((len(BONES),3)); X=lambda d:rot([1,0,0],np.radians(d)); H=rot([0,1,0],np.radians(yaw))@rot([0,0,1],np.radians(roll))@X(-lean); Rw[0]=H; Pw[0]=hips; b3=bend/3.
    for n,k in(('Spine',1),('Chest',2.2),('Neck',2.8),('Head',2.8)): Rw[ID[n]]=H@X(b3*k)
    Rw[ID['Neck']]=H@X(b3*2.2+head*.4); Rw[ID['Head']]=H@X(b3*2.2+head)
    def place(n): a=PI[ID[n]]; Pw[ID[n]]=Pw[a]+Rw[a]@(J[ID[n]]-J[a])
    for n in('Spine','Chest','Neck','Head'): place(n)
    for i,s in enumerate('LR'):
        Rw[ID['Shoulder'+s]]=Rw[ID['Chest']]; place('Shoulder'+s); place('UpperArm'+s); place('Thigh'+s)
        if hands is None or hands[i] is None:
            d=rot([0,0,1],np.radians(-38 if s=='L' else 38)); 
            for n in('UpperArm','ForeArm','Hand','Fingers'): Rw[ID[n+s]]=Rw[ID['Chest']]@d
            for n in('ForeArm','Hand','Fingers'): place(n+s)
        else:
            two_bone(Rw,Pw,'UpperArm'+s,'ForeArm'+s,'Hand'+s,hands[i],elbow[i],(0,-.3,-1)); Rw[ID['Hand'+s]]=Rw[ID['ForeArm'+s]] if palm is None else Rw[ID['ForeArm'+s]]@rot(J[ID['Hand'+s]]-J[ID['ForeArm'+s]],np.radians(palm[i])); place('Fingers'+s); kn=np.array([0,0,1.]); Rw[ID['Fingers'+s]]=Rw[ID['Hand'+s]]@rot(kn,np.radians(-grip if s=='L' else grip))
        two_bone(Rw,Pw,'Thigh'+s,'Shin'+s,'Foot'+s,feet[i],knee[i],(0,.05,1)); f=foot[i] if np.ndim(foot[i]) else (foot[i],0); Rw[ID['Foot'+s]]=rot([0,1,0],np.radians(f[1]+yaw))@X(f[0]); place('Toes'+s); Rw[ID['Toes'+s]]=Rw[ID['Foot'+s]]
    L=Rw.copy()
    for b in range(len(BONES)):
        if PI[b]>=0: L[b]=Rw[PI[b]].T@Rw[b]
    return mat2q(L[None])[0],np.array(hips,float)
def keys(ks,seconds):
    """ks: [(time 0..1, (q,p))] -> smooth clip"""
    n=int(round(seconds*FPS))+1; T=np.linspace(0,1,n); q=[];p=[]
    for t in T:
        i=max(k for k in range(len(ks)) if ks[k][0]<=t+1e-9); j=min(i+1,len(ks)-1); a,b=ks[i],ks[j]; w=0 if a[0]==b[0] else (t-a[0])/(b[0]-a[0]); w=w*w*(3-2*w); q.append(slerp(a[1][0],b[1][0],w)); p.append(a[1][1]*(1-w)+b[1][1]*w)
    return Clip(np.array(q),np.array(p))
ANK=J[ID['FootL']][1]; HIP=J[0][1]
# ------------------------------------------------------------------ poses from numbers that change over time
from scipy.interpolate import PchipInterpolator, CubicSpline
def track(ks,loop=False):
    """ks: {time 0..1: value or tuple} -> function(t). Loops run through the first value again."""
    T=sorted(ks); V=np.array([np.atleast_1d(np.asarray(ks[t],float)) for t in T])
    if loop: return CubicSpline(np.r_[T,T[0]+1],np.r_[V,V[:1]],bc_type='periodic')
    if len(T)==1: return lambda t,v=V[0]:v
    f=PchipInterpolator(T,V); return lambda t:f(np.clip(t,T[0],T[-1]))
RY=lambda d:rot([0,1,0],np.radians(d)); RX=lambda d:rot([1,0,0],np.radians(d)); RZ=lambda d:rot([0,0,1],np.radians(d))
def blendR(a,b,w): return q2mat(slerp(mat2q(a[None]),mat2q(b[None]),w))[0]
def figure(hips,pel=(0,0,0),chest=(0,0,0),head=(0,0,0),hl=None,hr=None,fl=None,fr=None,rl=(0,0),rr=(0,0),el=(.45,-.5,-1.),er=(-.45,-.5,-1.),kl=(.18,.1,1),kr=(-.18,.1,1),grip=(22,22),palm=(0,0),root=(0,0,0)):
    """One pose. Angles in degrees: (forward, to the person's left, lean to the left). hips, hands and feet in the space of the scene,
    root = (x,z,yaw) of the person in that scene; everything is written relative to it."""
    Rr=RY(root[2]); o=np.array([root[0],0,root[1]]); L=lambda p:None if p is None else Rr.T@(np.asarray(p,float)-o); h=L(hips); E=lambda a:Rr.T@RY(a[1])@RX(a[0])@RZ(-a[2])
    H,Cc,Hd=E(pel),E(chest),E(head); yaw=RY(pel[1]-root[2]); Rw=np.tile(np.eye(3),(len(BONES),1,1)); Pw=np.zeros((len(BONES),3)); Rw[0]=H; Pw[0]=h
    Rw[ID['Spine']]=blendR(H,Cc,.45); Rw[ID['Chest']]=Cc; Rw[ID['Neck']]=blendR(Cc,Hd,.45); Rw[ID['Head']]=Hd
    def place(n): a=PI[ID[n]]; Pw[ID[n]]=Pw[a]+Rw[a]@(J[ID[n]]-J[a])
    for n in('Spine','Chest','Neck','Head'): place(n)
    for i,sd in enumerate('LR'):
        Rw[ID['Shoulder'+sd]]=Cc; place('Shoulder'+sd); place('UpperArm'+sd); place('Thigh'+sd); t=L((hl,hr)[i])
        two_bone(Rw,Pw,'UpperArm'+sd,'ForeArm'+sd,'Hand'+sd,t,yaw@np.asarray((el,er)[i],float),(0,-.3,-1)); Rw[ID['Hand'+sd]]=Rw[ID['ForeArm'+sd]]@rot(J[ID['Hand'+sd]]-J[ID['ForeArm'+sd]],np.radians(palm[i])); place('Fingers'+sd); Rw[ID['Fingers'+sd]]=Rw[ID['Hand'+sd]]@RZ(-grip[0] if sd=='L' else grip[1])
        f=(rl,rr)[i]; two_bone(Rw,Pw,'Thigh'+sd,'Shin'+sd,'Foot'+sd,L((fl,fr)[i]),yaw@np.asarray((kl,kr)[i],float),(0,.05,1)); Rw[ID['Foot'+sd]]=Rr.T@RY(f[1])@RX(f[0]); place('Toes'+sd); Rw[ID['Toes'+sd]]=Rw[ID['Foot'+sd]] if len(f)<3 else Rw[ID['Foot'+sd]]@RX(f[2])
    Lq=Rw.copy()
    for b in range(len(BONES)):
        if PI[b]>=0: Lq[b]=Rw[PI[b]].T@Rw[b]
    return mat2q(Lq[None])[0],h
def film(seconds,loop=False,root=None,**tr):
    """tr: name -> {time: value}; every frame is solved on its own, so planted feet stay planted"""
    n=int(round(seconds*FPS)); T=np.arange(n)/n if loop else np.linspace(0,1,n+1); F={k:track(v if isinstance(v,dict) else {0:v},loop and isinstance(v,dict) and len(v)>1) for k,v in tr.items()}; q=[];p=[]
    for t in T:
        k={n_:tuple(np.atleast_1d(f(t))) for n_,f in F.items()}
        if root: k['root']=root(t)
        a,b=figure(**k); q.append(a); p.append(b)
    q=np.array(q)
    for t in range(1,len(q)): f=(q[t]*q[t-1]).sum(-1)<0; q[t][f]*=-1
    return Clip(q,np.array(p),loop=loop)
def standing(seconds,wide=.105,sway=.020,turn_=(0,9),hands=.0,chin=0.,toe=9,back=.0,hx=.245):
    """Breathing, slow change of the leg that carries the weight, eyes that wander. Feet never move."""
    S=lambda k,a=1.,ph=0.:a*np.sin(2*np.pi*(k+ph)); T=np.linspace(0,1,24,endpoint=False); sw={};pe={};ch={};he={};hl={};hr={}
    for t in T:
        w=np.tanh(1.6*np.sin(2*np.pi*t))/np.tanh(1.6); br=np.sin(2*np.pi*(2*t+.1)); x=w*sway; sw[t]=(x,HIP-.012-.004*abs(w),-.012+back); pe[t]=(-1.5,w*3.0,w*2.2); ch[t]=(2.2+br*.7,-w*2.2,-w*1.6); y=turn_[0]+turn_[1]*(np.sin(2*np.pi*(t+.18))+.45*np.sin(2*np.pi*(2*t+.4))); he[t]=(chin+1.6*np.sin(2*np.pi*(t+.6)),y,-w*.8)
        z=.035+.006*np.sin(2*np.pi*(t+.3)); hl[t]=(hx+x*.7,HIP-.105+hands+.003*br,z); hr[t]=(-hx+x*.7,HIP-.100+hands+.003*br,z+.012)
    c=film(seconds,True,hips=sw,pel=pe,chest=ch,head=he,hl=hl,hr=hr,fl=(wide,ANK,.015),fr=(-wide,ANK,-.02),rl=(0,toe),rr=(0,-toe-2),el=(.30,-.2,-1.),er=(-.30,-.2,-1.),grip=(34,34)); return c
def plant(c,feet='LR',flat=True,tame=None,head=None):
    """Puts the feet of a recorded person firmly on the ground. tame: {bone: how much of its movement stays}, head: degrees to lift the chin"""
    R,P=c.fk(); q=c.q.copy()
    for b,k in (tame or {}).items():
        for n in ([b] if b in ID else [b+'L',b+'R']):
            m=q[:,ID[n]]; m=m*np.sign((m*m[:1]).sum(-1,keepdims=True)); a=m.mean(0); a/=np.linalg.norm(a); q[:,ID[n]]=slerp(np.repeat(a[None],len(m),0),m,k)
    c=Clip(q,c.p.copy(),c.name,c.loop)
    if head: 
        for n,k in(('Neck',.45),('Head',.55)): c.q[:,ID[n]]=qmul(c.q[:,ID[n]],np.repeat(mat2q(RX(-head*k)[None]),len(q),0))
    R,P=c.fk(); T={s:P[:,ID['Foot'+s]].copy() for s in'LR'}; F={s:R[:,ID['Foot'+s]].copy() for s in'LR'}
    for s in feet:
        m=T[s].mean(0); T[s][:]=(m[0],ANK,m[2]); f=F[s][:,:,2].mean(0); F[s][:]=RY(np.degrees(np.arctan2(f[0],f[2])))
    for t in range(len(q)):
        Rw=R[t].copy(); Pw=P[t].copy()
        for s in'LR':
            u=ID['Thigh'+s]; k=ID['Shin'+s]; e=ID['Foot'+s]; pole=Pw[k]-(Pw[u]+Pw[e])/2; pole=pole+Rw[0][:,2]*.10
            two_bone(Rw,Pw,'Thigh'+s,'Shin'+s,'Foot'+s,T[s][t],pole,(0,.05,1)); Rw[e]=F[s][t]; Rw[ID['Toes'+s]]=F[s][t] if s in feet else Rw[ID['Toes'+s]]
        for s in'LR':
            for n in('Thigh','Shin','Foot','Toes'): b=ID[n+s]; c.q[t,b]=mat2q((Rw[PI[b]].T@Rw[b])[None])[0]
    for t in range(1,len(q)): f=(c.q[t]*c.q[t-1]).sum(-1)<0; c.q[t][f]*=-1
    return c
def look_ahead(c,chest=None,keep=.8):
    """Recorded walkers look to the side or lean back. Mean direction of head (and chest) goes straight ahead, the movement stays."""
    def level(R,pitch):      # rotation that brings the mean attitude to: forward = +z, up = +y, leaning by pitch degrees
        m=R.mean(0); u,_,v=np.linalg.svd(m); m=u@v; return RX(pitch)@m.T
    R,P=c.fk(); q=c.q.copy()
    if chest is not None:
        D=level(R[:,ID['Chest']],chest); half=blendR(np.eye(3),D,.5); W=R.copy()
        for t in range(len(q)):
            Sp=half@R[t,ID['Spine']]; Ch=D@R[t,ID['Chest']]; q[t,ID['Spine']]=mat2q((R[t,0].T@Sp)[None])[0]; q[t,ID['Chest']]=mat2q((Sp.T@Ch)[None])[0]
        c=Clip(q,c.p,c.name,c.loop); R,P=c.fk(); q=c.q.copy()
    D=level(R[:,ID['Head']],1.5); half=blendR(np.eye(3),D,.5)
    for t in range(len(q)):
        Nk=half@R[t,ID['Neck']]; Hd=D@R[t,ID['Head']]; Hd=blendR(RX(1.5),Hd,keep); q[t,ID['Neck']]=mat2q((R[t,ID['Chest']].T@Nk)[None])[0]; q[t,ID['Head']]=mat2q((Nk.T@Hd)[None])[0]
    for t in range(1,len(q)): f=(q[t]*q[t-1]).sum(-1)<0; q[t][f]*=-1
    return Clip(q,c.p,c.name,c.loop)
def ease(a,b,x): x=np.clip((x-a)/(b-a),0,1); return x*x*(3-2*x)
# ---- the way of the person's root next to the car, seen from the seat (x = outwards, z = forward). CarEntry.cs uses the same numbers.
OUT_X=.78
def root_in(t): return (OUT_X*(1-ease(.10,.70,t)),0.,-55*(1-ease(.10,.62,t)))
def root_out(t): return (OUT_X*ease(.24,.90,t),0.,60*ease(.08,.72,t))
def build_all():
    C={}
    w=lambda n,lo,hi,sp:ground(phase(loop(retarget(n),lo,hi,speed=sp)))
    C['Walk']=w('104_19',1.0,1.3,(1.,1.9)); C['WalkF']=w('113_25',1.1,1.35,(.95,1.6)); C['WalkOld']=w('91_27',1.4,1.8,(.5,1.)); C['Run']=w('09_01',.6,.85,(3,5))
    for n,lean_ in(('Walk',3),('WalkF',3),('WalkOld',11),('Run',9)): v=C[n].speed; C[n]=look_ahead(C[n],lean_); C[n].speed=v
    C['Idle']=standing(7.); C['IdleF']=standing(6.4,wide=.078,sway=.026,turn_=(3,8),toe=11,hx=.215,chin=-1)
    calm={'Head':.75,'Neck':.7,'Spine':.6,'Chest':.6}
    C['LookAround']=plant(still_loop('77_02',.2,7.8,4.5,7.),tame=calm,head=13); C['WaitBus']=plant(still_loop('111_28',8.6,15.9,4.,6.5),tame={'Head':.8,'Neck':.8}); C['Phone']=plant(still_loop('80_25',2.75,7.3,2.5,4.2,.35),tame={'Head':.6,'Neck':.6,'Spine':.7}); C['Chat']=plant(still_loop('18_08',7.0,16.2,4.5,8.),tame={'UpperArm':.72,'Head':.8}); C['Wave']=still_loop('141_16',.35,1.62,.55,.95,.12)
    # falls: on the back from a pulled rug, on the face = getting up backwards in time
    f=seg('90_18',.48,2.0); face(f,at=0); C['FallBack']=speed(f,1.15); up=seg('77_16',.8,4.4); face(up,at=-1); C['Fall']=speed(cut(up,0,int(3.0*FPS)),2.3,True); C['GetUp']=speed(up,1.55)
    ub=seg('77_18',1.0,5.4); face(ub,at=-1); C['GetUpBack']=speed(ub,1.9)
    d=cut(seg('90_18',.42,.80),0,11); face(d,at=0); C['Dodge']=fade(Clip(d.q,d.p*[.4,1,.4]),speed(Clip(d.q[::-1].copy(),d.p[::-1]*[.4,1,.4]),.55),3); ground(C['Dodge'],0)
    j=retarget('118_03'); face(j,at=int(2.2*FPS)); a=cut(j,int(1.98*FPS),int(2.30*FPS)); R,P=a.fk(); a.p[:,1]-=np.maximum(0,soles(R,P).min(1)-.0)*.92; a.p[:,[0,2]]*=.3; C['Jump']=a; l=cut(j,int(2.40*FPS),int(3.0*FPS)); R,P=l.fk(); l.p[:,1]-=np.maximum(0,soles(R,P).min(1)); l.p[:,[0,2]]-=l.p[-1,[0,2]]; C['Land']=speed(l,1.3)
    # ---- in the car. origin = under the hip point, hips .46 above it
    S=.46; WL=(.165,S+.335,.375); WR=(-.165,S+.335,.375); PL=(.13,S-.185,.76); PR=(-.10,S-.185,.74); EL,ER=(.9,-1,-.35),(-.9,-1,-.35); KL,KR=(.35,.8,.5),(-.35,.8,.5); lean=-24
    C['Sit']=film(4.,True,hips={0:(0,S,0),.5:(.010,S,0)},pel={0:(lean,0,0),.5:(lean,1,.8)},chest={0:(-19,0,0),.25:(-18.2,0,0),.5:(-19,0,0),.75:(-18.2,0,0)},head={0:(-1,0,0),.3:(1,5,0),.55:(0,-4,0),.8:(-2,0,0)},hl={0:WL,.5:(.168,S+.318,.378)},hr={0:WR,.5:(-.162,S+.350,.373)},fl=PL,fr=PR,rl=(-32,6),rr={0:(-30,-6),.5:(-26,-6)},el=EL,er=ER,kl=KL,kr=KR,grip=(62,62))
    g=(.13+.0,ANK,.0)
    C['GetIn']=film(.95,root=root_in,
        hips={0:(.78,HIP-.012,0),.16:(.76,HIP-.03,.01),.34:(.52,.845,-.03),.54:(.17,.60,-.05),.70:(.0,S+.012,-.005),1:(0,S,0)},
        pel={0:(-1,-55,0),.16:(4,-52,-3),.34:(14,-38,-6),.54:(2,-16,-4),.70:(-16,2,0),.86:(-23,4,0),1:(lean,0,0)},
        chest={0:(3,-55,0),.16:(12,-50,-4),.34:(38,-36,-10),.54:(40,-14,-10),.70:(12,3,-2),.86:(-12,6,0),1:(-19,0,0)},
        head={0:(2,-50,0),.16:(6,-44,0),.34:(22,-26,-12),.54:(24,-10,-12),.70:(8,4,0),1:(-1,0,0)},
        hl={0:(.98,HIP-.09,.16),.16:(.92,1.08,.32),.34:(.74,1.10,.40),.54:(.60,.98,.38),.72:(.46,.80,.34),1:WL}, hr={0:(.62,HIP-.10,-.10),.16:(.50,1.00,.10),.34:(.16,S+.46,.30),.50:(-.10,S+.40,.35),.70:WR,1:WR},
        fl={0:(.84,ANK,.085),.56:(.84,ANK,.085),.70:(.62,.36,.26),.84:(.32,.44,.50),1:PL}, fr={0:(.72,ANK,-.085),.10:(.72,ANK,-.085),.22:(.44,.42,.14),.38:(.02,.40,.46),.52:(-.09,S-.18,.66),1:PR},
        rl={0:(0,-40),.56:(0,-40),.70:(18,-10),.84:(-8,4),1:(-32,6)}, rr={0:(0,-62),.10:(0,-62),.22:(22,-40),.38:(0,-14),.52:(-24,-6),1:(-30,-6)}, el={0:(.5,-.6,-.8),1:EL}, er={0:(-.5,-.6,-.8),1:ER}, kl={0:(.25,.2,1),.6:(.6,.5,.8),1:KL}, kr={0:(-.2,.2,1),.3:(-.1,.8,.7),1:KR}, grip={0:(30,30),.5:(45,62),1:(62,62)})
    C['GetOut']=film(.90,root=root_out,
        hips={0:(0,S,0),.18:(.02,S+.005,0),.36:(.07,S+.03,.01),.55:(.38,.685,.05),.74:(.68,.875,.06),.90:(.78,HIP-.03,.09),1:(.79,HIP-.012,.10)},
        pel={0:(lean,0,0),.18:(-18,12,0),.36:(-2,32,3),.55:(16,48,6),.74:(10,56,4),1:(-1,60,0)},
        chest={0:(-19,0,0),.18:(-2,14,4),.36:(26,34,10),.55:(42,48,10),.74:(22,56,4),1:(3,60,0)},
        head={0:(-1,0,0),.18:(4,24,6),.36:(16,44,12),.55:(20,56,8),.74:(8,60,0),1:(1,58,0)},
        hl={0:WL,.14:(.44,.84,.34),.34:(.62,1.0,.40),.55:(.76,1.06,.42),.76:(.98,1.00,.24),1:(.96,HIP-.10,-.09)}, hr={0:WR,.22:WR,.40:(.06,S+.36,.30),.58:(.32,.86,.34),.78:(.62,.96,.36),1:(.70,HIP-.10,.33)},
        fl={0:PL,.14:(.34,.43,.48),.27:(.70,.30,.24),.36:(.86,ANK,.03),1:(.86,ANK,.03)}, fr={0:PR,.46:(-.08,S-.17,.64),.60:(.20,.45,.52),.74:(.52,.38,.36),.90:(.73,ANK,.18),1:(.73,ANK,.18)},
        rl={0:(-32,6),.14:(-6,20),.27:(-14,46),.36:(0,66),1:(0,66)}, rr={0:(-30,-6),.46:(-10,4),.60:(14,18),.74:(14,36),.90:(0,50),1:(0,50)}, el={0:EL,1:(.5,-.6,-.8)}, er={0:ER,1:(-.5,-.6,-.8)}, kl={0:KL,.3:(.5,.6,.8),1:(.25,.2,1)}, kr={0:KR,.6:(.1,.9,.6),1:(-.2,.2,1)}, grip={0:(62,62),.4:(45,60),1:(30,30)})
    for n in('Walk','WalkF','WalkOld','LookAround'): curl(C[n],14)
    curl(C['Run'],30)
    LOOP=('Walk','WalkF','WalkOld','Run','Idle','IdleF','LookAround','WaitBus','Phone','Chat','Wave','Sit')
    for n,c in C.items(): c.name=n; c.speed=getattr(c,'speed',0) if n in('Walk','WalkF','WalkOld','Run') else 0; c.loop=n in LOOP
    return C
if __name__=='__main__':
    import cv2
    C=build_all(); pickle.dump({n:dict(q=c.q,p=c.p,loop=c.loop,speed=c.speed) for n,c in C.items()},open('/home/claude/work/life/cast/clips.pkl','wb')); A=[]
    who={'Walk':'m_office','WalkF':'f_atlas','WalkOld':'f_buvi','Run':'m_sport','Idle':'bolta','IdleF':'aziza','LookAround':'m_elder2','WaitBus':'m_student','Phone':'f_office','Chat':'m_suit','Wave':'k_girl','FallBack':'m_student','Fall':'m_worker','GetUp':'m_worker','GetUpBack':'m_student'}
    for n,c in C.items():
        k=10; ts=np.linspace(0,len(c.q)-(0 if c.loop else 1),k,endpoint=not c.loop).astype(int); im=sheet(c,None,times=ts,id=who.get(n,'bolta'),views=((.8,.12,.75),),w=150,h=230,zoom=18.,look=.80,title=f"{n} {len(c.q)/FPS:.2f}s"+(f" {c.speed:.2f} m/s" if c.speed else '')+(' loop' if c.loop else '')); A.append(im); print(n,len(c.q),round(getattr(c,'speed',0),2),'err',round(getattr(c,'err',0),2))
    h=(len(A)+1)//2; A+=[np.full_like(A[0],150)]*(2*h-len(A)); cv2.imwrite('/tmp/clips.jpg',np.hstack([np.vstack(A[:h]),np.vstack(A[h:])])[:,:,::-1],[1,82])
