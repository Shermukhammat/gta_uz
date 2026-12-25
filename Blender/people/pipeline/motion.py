"""CMU motion capture (BVH) -> clips for the shared skeleton. Rotations are local, rest pose = identity on every bone."""
import numpy as np, sys, re, pickle, os
sys.path.insert(0,'/home/claude/work/life/src')
from rig import BONES, PARENT, ID, PI, rot
D='/home/claude/work/life/bvh/'; FPS=30
def qmul(a,b): w,x,y,z=np.moveaxis(a,-1,0); W,X,Y,Z=np.moveaxis(b,-1,0); return np.stack([w*W-x*X-y*Y-z*Z,w*X+x*W+y*Z-z*Y,w*Y-x*Z+y*W+z*X,w*Z+x*Y-y*X+z*W],-1)
def mat2q(R):
    t=np.trace(R,axis1=-2,axis2=-1); q=np.empty(R.shape[:-2]+(4,)); m=np.stack([t,R[...,0,0],R[...,1,1],R[...,2,2]],-1); k=m.argmax(-1)
    for i in range(4):
        s=k==i; r=R[s]
        if not s.any(): continue
        if i==0: w=np.sqrt(np.maximum(1+t[s],1e-12))*2; v=np.stack([w/4,(r[:,2,1]-r[:,1,2])/w,(r[:,0,2]-r[:,2,0])/w,(r[:,1,0]-r[:,0,1])/w],-1)
        else:
            a=i-1;b=(a+1)%3;c=(a+2)%3; w=np.sqrt(np.maximum(1+r[:,a,a]-r[:,b,b]-r[:,c,c],1e-12))*2; v=np.empty((len(r),4)); v[:,0]=(r[:,c,b]-r[:,b,c])/w; v[:,1+a]=w/4; v[:,1+b]=(r[:,b,a]+r[:,a,b])/w; v[:,1+c]=(r[:,c,a]+r[:,a,c])/w
        q[s]=v
    return q/np.linalg.norm(q,axis=-1,keepdims=True)
def q2mat(q): w,x,y,z=np.moveaxis(q,-1,0); return np.stack([np.stack([1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],-1),np.stack([2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],-1),np.stack([2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)],-1)],-2)
def slerp(a,b,t):
    d=(a*b).sum(-1,keepdims=True); b=np.where(d<0,-b,b); r=a*(1-t)+b*t; return r/np.linalg.norm(r,axis=-1,keepdims=True)
def axisR(ax,deg):
    a=np.radians(deg); c,s=np.cos(a),np.sin(a); o=np.ones_like(c); z=np.zeros_like(c); m={'X':[[o,z,z],[z,c,-s],[z,s,c]],'Y':[[c,z,s],[z,o,z],[-s,z,c]],'Z':[[c,-s,z],[s,c,z],[z,z,o]]}[ax]; return np.stack([np.stack(r,-1) for r in m],-2)
class Bvh:
    def __init__(s,name):
        L=open(D+name+'.bvh').read().split('\n'); s.names=[];s.par=[];s.off=[];s.ch=[]; st=[]; i=0; cur=-1
        while True:
            w=L[i].split(); i+=1
            if not w: continue
            if w[0]in('ROOT','JOINT'): s.names.append(w[1]); s.par.append(cur); cur=len(s.names)-1; s.off.append(None); s.ch.append([])
            elif w[0]=='End': st.append('E'); i+=3; st.pop()
            elif w[0]=='OFFSET': s.off[cur]=[float(v) for v in w[1:4]]
            elif w[0]=='CHANNELS': s.ch[cur]=w[2:]
            elif w[0]=='}': cur=s.par[cur]
            elif w[0]=='MOTION': break
        n=int(L[i].split()[1]); s.dt=float(L[i+1].split()[-1]); M=np.array([[float(v) for v in l.split()] for l in L[i+2:i+2+n]]); s.off=np.array(s.off); s.n=n; k=0; T=len(M); s.R=np.empty((T,len(s.names),3,3)); s.P=np.empty((T,len(s.names),3))
        for j in range(len(s.names)):
            R=np.tile(np.eye(3),(T,1,1)); p=np.tile(s.off[j],(T,1))
            for c in s.ch[j]:
                v=M[:,k];k+=1
                if c.endswith('position'): p[:,'XYZ'.index(c[0])]=v+ (0 if s.par[j]<0 else s.off[j]['XYZ'.index(c[0])])
                else: R=R@axisR(c[0],v)
            if s.par[j]<0: s.R[:,j]=R; s.P[:,j]=p
            else: q=s.par[j]; s.R[:,j]=s.R[:,q]@R; s.P[:,j]=s.P[:,q]+np.einsum('tij,tj->ti',s.R[:,q],p)
        s.i={n:k for k,n in enumerate(s.names)}
SRC={'Hips':'Hips','Spine':'LowerBack','Chest':'Spine1','Neck':'Neck1','Head':'Head'}
for a,b in(('L','Left'),('R','Right')): SRC.update({'Shoulder'+a:b+'Shoulder','UpperArm'+a:b+'Arm','ForeArm'+a:b+'ForeArm','Hand'+a:b+'Hand','Fingers'+a:b+'Hand','Thigh'+a:b+'UpLeg','Shin'+a:b+'Leg','Foot'+a:b+'Foot','Toes'+a:b+'ToeBase'})
CHILD={'UpperArm':'ForeArm','ForeArm':'Hand','Thigh':'Shin','Shin':'Foot'}
def align(a,b):
    a=a/np.linalg.norm(a); b=b/np.linalg.norm(b); c=np.cross(a,b); n=np.linalg.norm(c); return np.eye(3) if n<1e-6 else rot(c,np.arctan2(n,a@b))
REF=None
def ref():
    global REF
    if REF is None: d=pickle.load(open('/home/claude/work/life/cast/bolta.pkl','rb')); REF=dict(J=d['J'],lod=d['lods'])
    return REF
class Clip:
    """q: (frames, bones, wxyz) local rotations; p: (frames,3) hip position in metres of the reference body; fps 30"""
    def __init__(s,q,p,name='',loop=False): s.q,s.p,s.name,s.loop=q,p,name,loop
    def copy(s): return Clip(s.q.copy(),s.p.copy(),s.name,s.loop)
    def fk(s,J=None):
        J=ref()['J'] if J is None else J; T=len(s.q); L=q2mat(s.q); R=np.empty((T,len(BONES),3,3)); P=np.empty((T,len(BONES),3))
        for b in range(len(BONES)):
            a=PI[b]
            if a<0: R[:,b]=L[:,b]; P[:,b]=s.p
            else: R[:,b]=R[:,a]@L[:,b]; P[:,b]=P[:,a]+np.einsum('tij,j->ti',R[:,a],J[b]-J[a])
        return R,P
def from_world(R,p):
    L=R.copy()
    for b in range(len(BONES)):
        if PI[b]>=0: L[:,b]=np.swapaxes(R[:,PI[b]],-1,-2)@R[:,b]
    q=mat2q(L)
    for t in range(1,len(q)): f=(q[t]*q[t-1]).sum(-1)<0; q[t][f]*=-1
    return Clip(q,p)
SOLE=None
def soles(R,P):
    """height of heel and ball of both feet"""
    J=ref()['J']; out=[]
    for s in'LR': f=ID['Foot'+s]; t=ID['Toes'+s]; out+=[(P[:,f]+np.einsum('tij,j->ti',R[:,f],np.array([J[f][0],0.,J[f][2]-.045])-J[f]))[:,1],(P[:,t]+np.einsum('tij,j->ti',R[:,t],np.array([J[t][0],0.,J[t][2]+.03])-J[t]))[:,1]]
    return np.stack(out,1)
def retarget(name,t0=0,t1=None,step=None,spread=0.,arms_in=0.):
    """arms_in: degrees the upper arms are turned towards the body"""
    b=Bvh(name); J=ref()['J']; k=max(1,int(round(1/(b.dt*FPS)))) if step is None else step; a=max(1,int(t0/b.dt)); e=b.n if t1 is None else min(b.n,int(t1/b.dt)); ix=np.arange(a,e,k); T=0; Rw=np.empty((len(ix),len(BONES),3,3))
    for n in BONES:
        s=b.i[SRC[n]] if SRC[n] in b.i else b.i[SRC[n].replace('Neck1','Neck')]; Dl=b.R[ix,s]@b.R[T,s].T; A=np.eye(3)
        if n[:-1] in CHILD:
            c=CHILD[n[:-1]]+n[-1]; A=align(J[ID[c]]-J[ID[n]],b.P[T,b.i[SRC[c]]]-b.P[T,s])
        if n[:-1] in('Hand','Fingers'): f='Fore'; A=align(J[ID['Fingers'+n[-1]]]-J[ID['Hand'+n[-1]]],np.array([1. if n[-1]=='L' else -1.,-.05,0]))
        if arms_in and n[:-1] in('UpperArm','ForeArm','Hand','Fingers'): Dl=rot([0,0,1],np.radians(arms_in*(-1 if n[-1]=='L' else 1)))[None]@Dl if False else Dl
        Rw[:,ID[n]]=Dl@A
    leg=lambda P,h,kn,f:np.linalg.norm(P[h]-P[kn])+np.linalg.norm(P[kn]-P[f]); sc=leg(J,ID['ThighL'],ID['ShinL'],ID['FootL'])/leg(b.P[0],b.i['LeftUpLeg'],b.i['LeftLeg'],b.i['LeftFoot'])
    # the hips joint of the source sits between its legs; ours a little above
    p=b.P[ix,b.i['Hips']]*sc; c=from_world(Rw,p); c.name=name; R,P=c.fk(); g=np.percentile(soles(R,P).min(1),4); c.p=c.p-[0,g,0]; c.scale=sc; return c
def yaw_of(R): f=R[...,:,2]; return np.arctan2(f[...,0],f[...,2])
def turn(c,ang):
    """turn the whole clip around the vertical axis (radians)"""
    r=rot([0,1,0],ang); c.p=c.p@r.T; q=mat2q(r[None]); c.q[:,0]=qmul(np.repeat(q,len(c.q),0),c.q[:,0]); return c
def cut(c,a,b): return Clip(c.q[a:b].copy(),c.p[a:b].copy(),c.name,c.loop)
def feat(c): R,P=c.fk(); X=(P-c.p[:,None])[:,[ID[n] for n in('Head','HandL','HandR','ForeArmL','ForeArmR','ShinL','ShinR','FootL','FootR','ToesL','ToesR')]]; X=X.reshape(len(X),-1); V=np.gradient(X,axis=0)*4; return np.c_[X,V]
def loop(c,lo,hi,blend=.22,a=None,b=None,straight=True,speed=(0,99)):
    """cuts the best repeating piece lo..hi seconds long and makes it repeat exactly, on the spot, moving along +z. returns clip and its speed"""
    F=feat(c); n=len(F); y=np.unwrap(yaw_of(q2mat(c.q[:,0]))); best=(1e9,0,0); lo_,hi_=int(lo*FPS),int(hi*FPS); m=int(blend*(lo+hi)/2*FPS)+1
    for i in range(m if a is None else a,n-hi_-1 if b is None else b):
        for L in range(lo_,hi_+1):
            if i+L>=n: break
            v=c.p[i+L]-c.p[i]; sp=np.hypot(v[0],v[2])/L*FPS
            if sp<speed[0] or sp>speed[1]: continue
            d=np.linalg.norm(F[i]-F[i+L])+ (abs(y[i+L]-y[i])*1.2 if straight else 0)
            if d<best[0]: best=(d,i,L)
    d,i,L=best; v=(c.p[i+L]-c.p[i])/L; v[1]=0; ang=np.arctan2(v[0],v[2]); q=c.q[i:i+L].copy(); p=c.p[i:i+L].copy(); dy=y[i+L]-y[i]
    for t in range(L):
        w=np.clip((t-(L-m))/m,0,1); w=w*w*(3-2*w)
        if w>0: q[t]=slerp(q[t],c.q[i-L+t] if i-L+t>=0 else c.q[i+t-L+0 if i+t-L>=0 else 0],w); p[t]=p[t]*(1-w)+(c.p[i-L+t]+v*L)*w if i-L+t>=0 else p[t]
    o=Clip(q,p-v*np.arange(L)[:,None],c.name,True); o.p[:,[0,2]]-=o.p[:,[0,2]].mean(0); turn(o,-ang); sp=np.linalg.norm(v)*FPS; o.speed=sp; o.err=d; o.at=(i,L); return o
def phase(c,foot='L'):
    """shift a loop so that it starts when this heel touches down (foot furthest in front)"""
    R,P=c.fk(); z=P[:,ID['Foot'+foot],2]-c.p[:,2]; k=int(np.argmax(z)); c.q=np.roll(c.q,-k,0); c.p=np.roll(c.p,-k,0); return c
def ground(c,pct=4):
    R,P=c.fk(); c.p=c.p-[0,np.percentile(soles(R,P).min(1),pct),0]; return c
def sheet(c,file,n=8,J=None,lod=None,png=None,id='bolta',views=((1,.12,0),(.0,.12,1)),w=170,h=330,times=None,zoom=16.5,look=.88,title=None):
    import rast,build,cv2
    d=pickle.load(open(f'/home/claude/work/life/cast/{id}.pkl','rb')); a8=cv2.imread(f'/home/claude/work/life/cast/{id}.png',-1)[:,:,[2,1,0,3]]; l=d['lods'][0]; J=d['J']; k=J[0][1]/ref()['J'][0][1]; cc=Clip(c.q,c.p*k); R,P=cc.fk(J); ts=np.linspace(0,len(c.q),n,endpoint=False).astype(int) if times is None else times; rows=[]
    for vw in views:
        row=[]
        for t in ts:
            V=build.skinned(l,J,R[t],P[t]); off=np.array([cc.p[t,0],0,cc.p[t,2]]); v=rast.View(w,h,off+np.array(vw)*7+[0,look,0],off+[0,look,0],zoom); build.view_lod(v,l,a8,id,lambda q:q,V); g=v.out().copy()
            c0=(np.array([[off[0]-3,0,off[2]],[off[0]+3,0,off[2]]])-v.eye)@v.R.T; y=int(h*.5-c0[0,1]/c0[0,2]*v.f); cv2.line(g,(0,y),(w,y),(90,100,90),1); row.append(g)
        rows.append(np.hstack(row))
    im=np.vstack(rows); cv2.putText(im,title or c.name,(4,14),0,.45,(20,20,20),1,cv2.LINE_AA)
    if file: cv2.imwrite(file,im[:,:,::-1],[1,88])
    return im
if __name__=='__main__':
    for n in sys.argv[1].split(','):
        try:
            c=retarget(n); r=(1.0,1.9) if len(sys.argv)<3 else tuple(float(v) for v in sys.argv[2].split(',')[:2]); lh=(.85,1.35) if len(sys.argv)<3 else tuple(float(v) for v in sys.argv[2].split(',')[2:4]); l=loop(c,lh[0],lh[1],speed=r); print(n,'%.1f s'%(len(c.q)/FPS),'loop at',l.at,'err %.2f'%l.err,'speed %.2f m/s'%l.speed,'cycle %.2f s'%(len(l.q)/FPS),flush=True)
        except Exception as e: print(n,'failed',e)
