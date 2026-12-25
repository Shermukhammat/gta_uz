"""The shared 23-bone skeleton of all people and the skin weights for it, taken from the MakeHuman rig."""
import numpy as np, re, sys
sys.path.insert(0,'/home/claude/work/life/src')
from body import B, joint
BONES=['Hips','Spine','Chest','Neck','Head']+[n+s for s in 'LR' for n in ('Shoulder','UpperArm','ForeArm','Hand','Fingers','Thigh','Shin','Foot','Toes')]
PARENT={'Hips':None,'Spine':'Hips','Chest':'Spine','Neck':'Chest','Head':'Neck'}
for s in 'LR': PARENT.update({'Shoulder'+s:'Chest','UpperArm'+s:'Shoulder'+s,'ForeArm'+s:'UpperArm'+s,'Hand'+s:'ForeArm'+s,'Fingers'+s:'Hand'+s,'Thigh'+s:'Hips','Shin'+s:'Thigh'+s,'Foot'+s:'Shin'+s,'Toes'+s:'Foot'+s})
ID={b:i for i,b in enumerate(BONES)}; PI=np.array([-1 if PARENT[b] is None else ID[PARENT[b]] for b in BONES])
def owner(mh):
    s=mh[-1] if mh[-2:] in ('.L','.R') else ''; n=mh[:-2] if s else mh
    if n in('root','pelvis','spine05'): return 'Hips'
    if n in('spine04','spine03'): return 'Spine'
    if n in('spine02','spine01','breast'): return 'Chest'
    if n.startswith('neck'): return 'Neck'
    if n in('clavicle','shoulder01'): return 'Shoulder'+s
    if n.startswith('upperarm'): return 'UpperArm'+s
    if n.startswith('lowerarm'): return 'ForeArm'+s
    if n=='wrist' or n.startswith('metacarpal') or n.startswith('finger1'): return 'Hand'+s
    if n.startswith('finger'): return 'Fingers'+s
    if n.startswith('upperleg'): return 'Thigh'+s
    if n.startswith('lowerleg'): return 'Shin'+s
    if n=='foot': return 'Foot'+s
    if n.startswith('toe'): return 'Toes'+s
    return 'Head'
MH=[b['name'] for b in B.bones]; MHP={b['name']:b['parent'] for b in B.bones}
def dense():
    n=len(B.pos); W=np.zeros((n,len(MH))); o=B.a['wOff'].astype(int); r=np.repeat(np.arange(n),np.diff(o)); np.add.at(W,(r,B.a['wBone'].astype(int)),B.a['wVal']); s=W.sum(1,keepdims=True); W=np.where(s>0,W/np.maximum(s,1e-9),0); W[s[:,0]==0,MH.index('root')]=1; return W
WMH=dense()
W23=np.zeros((len(WMH),len(BONES)))
for i,b in enumerate(MH): W23[:,ID[owner(b)]]+=WMH[:,i]
HEAD={'Hips':('spine05',.35),'Spine':('spine04',.2),'Chest':('spine02',0),'Neck':('neck01',0),'Head':('head',0)}
def joints(p):
    """Bone heads for a morphed body, same units as p."""
    h=lambda b:joint(p,b+'____head'); t=lambda b:joint(p,b+'____tail'); J={}
    J['Hips']=(h('upperleg01.L')+h('upperleg01.R'))*.5+np.array([0,.25,0]); J['Hips'][0]=0
    J['Spine']=h('spine04'); J['Chest']=h('spine02'); J['Neck']=h('neck01'); J['Head']=h('head')
    for s in 'LR':
        J['Shoulder'+s]=h('clavicle.'+s); J['UpperArm'+s]=h('upperarm01.'+s); J['ForeArm'+s]=h('lowerarm01.'+s); J['Hand'+s]=h('wrist.'+s)
        J['Fingers'+s]=np.mean([h(f'finger{k}-1.{s}') for k in(2,3,4,5)],0); J['Thigh'+s]=h('upperleg01.'+s); J['Shin'+s]=h('lowerleg01.'+s); J['Foot'+s]=h('foot.'+s); J['Toes'+s]=np.mean([h(f'toe{k}-1.{s}') for k in(1,2,3,4,5)],0)
    return np.array([J[b] for b in BONES])
def rot(axis,a):
    x,y,z=np.asarray(axis,float)/np.linalg.norm(axis); c,s=np.cos(a),np.sin(a); C=1-c
    return np.array([[c+x*x*C,x*y*C-z*s,x*z*C+y*s],[y*x*C+z*s,c+y*y*C,y*z*C-x*s],[z*x*C-y*s,z*y*C+x*s,c+z*z*C]])
def relax_hands(p,amount=1.):
    """MakeHuman hands are flat and stiff: curl the fingers like on a hanging arm."""
    p=p.copy(); T=np.tile(np.eye(4),(len(MH),1,1)); idx={b:i for i,b in enumerate(MH)}
    for s in 'LR':
        a=joint(p,f'finger2-1.{s}____head'); b=joint(p,f'finger5-1.{s}____head'); knuckle=b-a; knuckle/=np.linalg.norm(knuckle)
        w=joint(p,f'wrist.{s}____head'); m=(a+b)/2; along=(m-w)/np.linalg.norm(m-w); palm=np.cross(along,knuckle)*(1 if s=='L' else -1)
        thumb=joint(p,f'finger1-2.{s}____head')-m
        # flexion bends finger tips towards the palm side; the thumb lies on the palm side
        sign=1.
        test=rot(knuckle,.3)@along
        if np.dot(test-along,thumb-np.dot(thumb,along)*along-np.dot(thumb,knuckle)*knuckle)<0: sign=-1.
        for f,base in((2,14),(3,20),(4,25),(5,28)):
            M=np.eye(4)
            for k,g in((1,1.),(2,1.35),(3,.8)):
                n=f'finger{f}-{k}.{s}'; c=(M@np.append(joint(p,n+'____head'),1))[:3]; R=np.eye(4); R[:3,:3]=rot(knuckle,sign*np.radians(base*g*amount)); A=np.eye(4); A[:3,3]=c; I=np.eye(4); I[:3,3]=-c; M=A@R@I@M; T[idx[n]]=M
        # fingers a bit closer together
        # thumb towards the fingers
        c=joint(p,f'finger1-1.{s}____head'); ax=along; R=np.eye(4); d=rot(ax,.22)@thumb-thumb; sg=1. if np.dot(d,m-joint(p,f'finger1-3.{s}____tail'))>0 else -1.
        R[:3,:3]=rot(ax,sg*.22*amount); A=np.eye(4); A[:3,3]=c; I=np.eye(4); I[:3,3]=-c; M=A@R@I
        for k in(1,2,3): T[idx[f'finger1-{k}.{s}']]=M
    hp=np.c_[p,np.ones(len(p))]; out=np.einsum('vb,bij,vj->vi',WMH,T,hp)[:,:3]
    # joint helper cubes have no weights: move them with their bone
    for b in MH:
        if b.startswith('finger'):
            for e in('head','tail'):
                k=f'{b}____{e}'
                if k in B.joints:
                    v=np.array(B.joints[k]); src=MHP[b] if e=='head' and MHP[b] in idx else b; out[v]=(hp[v]@T[idx[src]].T)[:,:3]
    return out
if __name__=='__main__':
    from body import *; import cv2
    p=shape(macro(1,.5,.5,.5,.5,.6,(.5,.5,0))); q=relax_hands(p); F,U=body_faces(); uv=B.a['uvs'].reshape(-1,2); sk=tex('skin_young_caucasian_male.jpg',2048); J=joints(q)
    out=[]
    for P in(p,q):
        for eye,look in(((9,1.5,7),(5,.2,.8)),((6.5,-.5,8),(4.9,-.1,.9))): v=rast.View(420,380,eye,look,24); v.draw(P,F,uv,U,sk); out.append(v.out())
    v=rast.View(420,760,(0,0,60),(0,0,0),18); v.draw(q,F,uv,U,sk); im=v.out().copy()
    for j,b in zip(J,BONES):
        c=(j-v.eye)@v.R.T; x,y=int(210+c[0]/c[2]*v.f),int(380-c[1]/c[2]*v.f); cv2.circle(im,(x,y),3,(255,0,0),-1); cv2.putText(im,b,(x+4,y),0,.3,(0,0,0),1)
    cv2.imwrite('/tmp/rig.jpg',np.hstack([np.vstack([np.hstack(out[:2]),np.hstack(out[2:])]),im])[:,:,::-1],[1,88]); print(np.round(W23.sum(0)).astype(int)); print(np.round(J*.1,3)[:6])
