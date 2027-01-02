"""Windows and signs that shine at night: writes into every kit mesh which window is which, and the same for the houses of the distance.
   python3 windows.py <Assets folder>                            (needs numpy, Pillow, UnityPy; 15 seconds; running it again changes nothing)
   python3 windows.py <Assets folder> only=<model>               (one new file of Planes/Hangar: nothing else is touched)
   After Kit Builder or the city builder have made their files again this has to run again (CityNightTests says so).

Where the numbers live: in the three lowest bits of red, green and blue of the corner colours (the paint keeps the upper five, nobody sees it).
   blue   kind: 0 nothing, 1 window of a home, 2 of an office, 3 shop front or lobby, 4 sign, 5 lamp, 6 far house (its number comes from where it
          stands), 7 far house in a merged mesh (its number is in red and green)
   red, green   number of the window, 0 to 63, from its place in the house: the same in every detail level, so nothing changes when the model does
KitBuilding.shader reads them. Kit/Textures/Kit_far_I.png says for the sheet of the far houses which window every dot belongs to.
Files: Kit/Meshes/*.asset (text, changed in place), Planes/Hangar/*.bytes, World/Meshes/Far.asset (binary, only bytes of colours are replaced)."""
import json,os,re,struct,sys,glob,numpy as np
from PIL import Image
Image.MAX_IMAGE_PIXELS=None
HOME,OFFICE,SHOP,SIGN,LAMP,FAR,MERGED=1,2,3,4,5,6,7
# what glass means on each sheet: default, then places that differ (x0,y0,x1,y1 from the top left corner)
SHEETS=dict(
 homes=(HOME,[]),
 civic=(HOME,[(0,(.37,.705,.48,.815)),                                                    # water of the fountain
   (SHOP,(.12,0,.50,.23)),(SHOP,(.49,0,.60,.19)),(SHOP,(.71,0,.81,.185)),(SHOP,(.31,.205,.44,.365)),(SHOP,(.87,.585,.98,.82)),(SHOP,(.47,.705,.575,.82))]),
 modern=(OFFICE,[(SHOP,(0,0,.175,.39)),(SHOP,(.30,0,.49,.18)),(SHOP,(.40,.165,.665,.32)),(SHOP,(.70,.16,.93,.315)),(SHOP,(.74,.78,.93,.88)),
   (HOME,(.515,.565,.625,.70)),(HOME,(0,.635,.235,.77)),(HOME,(.22,.69,.33,.80)),(HOME,(.47,.685,.58,.80))]),
 props=(HOME,[(SHOP,(0,0,.33,.165)),(SHOP,(.545,0,.935,.135)),(SHOP,(.545,.14,.795,.262))]),
)
SIGNS=dict(
 props=[(.49,0,.55,.137),(.43,.738,.636,.784),(.724,.738,.97,.790),(.184,.778,.378,.820),(.372,.778,.566,.820),(.724,.784,.916,.827),(0,.814,.19,.858),(.184,.814,.378,.858),(.372,.814,.566,.858),
   (.560,.820,.753,.862),(.747,.820,.941,.862),(0,.852,.19,.895),(.184,.852,.378,.895),(.372,.852,.566,.895),(.560,.857,.753,.902),(0,.889,.19,.920),(.247,.889,.365,.920),(.533,.896,.671,.923),
   (0,.285,.225,.405),(.222,.385,.448,.505),(.500,.372,.728,.488),(.726,.372,.953,.488),(.648,.480,.795,.592),(.387,.498,.447,.598)],
 modern=[(0,.936,.156,.978),(.150,.955,.308,.993),(.160,.907,.406,.962),(.402,.930,.658,.978)],
 civic=[(.683,.928,.854,.968),(.847,.928,.993,.966)],
)
LAMPS=dict(props=[(.085,.598,.122,.684)])
inside=lambda u,r,m=.004:(u[...,0]>r[0]-m)&(u[...,0]<r[2]+m)&(u[...,1]>r[1]-m)&(u[...,1]<r[3]+m)
def number(c): a=np.round(np.asarray(c)*2).astype(np.int64); return int(((a[0]*73856093)^(a[1]*19349663)^(a[2]*83492791))%8191*2654435761%(1<<32)>>26)
def house(x,z): return int(np.floor((x*.1371+z*.2917)%1.*64))&63              # the same line stands in KitBuilding.shader

class Text:
    """A mesh that Unity saved as text."""
    def __init__(s,path):
        s.path=path; s.t=open(path,encoding='utf-8',newline='').read(); t=s.t; n=int(re.search(r'm_VertexCount: (\d+)',t)[1])
        s.a=t.index('_typelessdata: ')+15; s.b=t.index('\n',s.a); s.raw=np.frombuffer(bytes.fromhex(t[s.a:s.b].strip()),'u1').reshape(n,-1).copy(); assert s.raw.shape[1]==28,path
        i=t.index('m_IndexBuffer: ')+15; ib=bytes.fromhex(t[i:t.index('\n',i)].strip()); wide='<u4' if re.search(r'm_IndexFormat: (\d)',t)[1]=='1' else '<u2'
        sub=t[t.index('m_SubMeshes:'):t.index('m_Shapes:')]; s.tri=[np.frombuffer(ib,wide,int(c),int(f)).astype(int).reshape(-1,3) for f,c in re.findall(r'firstByte: (\d+)\n\s+indexCount: (\d+)',sub)]
        s.p=s.raw[:,:12].copy().view('<f4').reshape(-1,3); s.n=s.raw[:,12:15].view('i1')/127.; s.c=s.raw[:,16:20]; s.u=s.raw[:,20:28].copy().view('<f4').reshape(-1,2)
    def save(s):
        h=s.raw.tobytes().hex()
        if h==s.t[s.a:s.b].strip(): return 0
        open(s.path,'w',encoding='utf-8',newline='').write(s.t[:s.a]+h+s.t[s.b:]); return 1
class Source(Text):
    """One detail level of a source file that the game's builder reads itself (the hangar)."""
    def __init__(s,path,data,o):
        s.path=path; n,sb=struct.unpack('<ii',data[o:o+8]); o+=8; g=lambda t,k,at:np.frombuffer(bytes(data),t,n*k,at).reshape(n,k).copy(); s.p=g('<f4',3,o); s.n=g('i1',4,o+12*n)[:,:3]/127.; s.u=g('<f4',2,o+16*n); s.at=o+24*n
        s.raw=np.zeros((n,28),'u1'); s.raw[:,16:20]=g('u1',4,s.at); s.c=s.raw[:,16:20]; s.tri=[]; s.sheets=[]; o+=28*n
        for _ in range(sb): k=struct.unpack('<i',data[o:o+4])[0]; s.sheets.append(bytes(data[o+4:o+4+k]).decode()); o+=4+k; k=struct.unpack('<i',data[o:o+4])[0]; s.tri.append(np.frombuffer(bytes(data),'<u4',k,o+4).astype(int).reshape(-1,3)); o+=4+4*k
        s.data=data; s.end=o
    def save(s): c=s.raw[:,16:20].tobytes(); old=bytes(s.data[s.at:s.at+len(c)]); s.data[s.at:s.at+len(c)]=c; return int(old!=c)
def names(path):
    """Sheets of the submeshes of every detail level, from the source file of the model."""
    b=open(path,'rb').read(); o=12; L=[]
    for _ in range(struct.unpack('<i',b[8:12])[0]):
        vc,sb=struct.unpack('<ii',b[o:o+8]); o+=8+vc*28; S=[]
        for _ in range(sb): k=struct.unpack('<i',b[o:o+4])[0]; S.append(b[o+4:o+4+k].decode()); o+=4+k; k=struct.unpack('<i',b[o:o+4])[0]; o+=4+4*k
        L.append([x for x in S if x!='lamp'])
    return L
def code(c,kind,num):
    """Paint to five bits, the numbers below it."""
    k=np.clip(np.round((c[...,:3].astype(float)-3.5)/8),0,31).astype(int)*8; num=np.asarray(num); c[...,0]=k[...,0]+(num&7); c[...,1]=k[...,1]+(num>>3&7); c[...,2]=k[...,2]+kind
def main(A,only=None):
    glass={}
    for n in SHEETS: N=np.asarray(Image.open(f'{A}/Kit/Textures/Kit_{n}_N.png').convert('RGBA'))[...,2]; glass[n]=N>190
    bary=np.array([[i+.5,j+.5,7.-i-j] for i in range(7) for j in range(7-i)],float)/8; bary/=bary.sum(1)[:,None]
    changed=0; models={}; count=np.zeros(8,int)
    for f in sorted(glob.glob(A+'/Kit/Models/*.bytes'))+sorted(glob.glob(A+'/Planes/Hangar/*.bytes')):
        name=os.path.basename(f)[:-6]
        if only and name!=only: continue
        first=[]; levels=[]; own='/Hangar/' in f; data=bytearray(open(f,'rb').read()); o=12
        for l,sheets in enumerate(names(f)):
            p=f'{A}/Kit/Meshes/{name}_LOD{l}.asset'
            if not own and not os.path.exists(p): continue
            m=Source(f,data,o) if own else Text(p); o=m.end if own else o; sheets=m.sheets if own else sheets; assert len(m.tri)==len(sheets),(name,l,sheets,len(m.tri)); quads=[]; done=np.zeros(len(m.p),bool)
            for s,F in zip(sheets,m.tri):
                if s=='far': v=np.unique(F); code_(m,v,FAR,0); done[v]=True; continue
                if s not in SHEETS: continue
                v=np.unique(F); code_(m,v,0,0); q=m.u[F]; uv=np.stack([q[...,0]%1.000001,1-q[...,1]%1.000001],-1); mid=uv.mean(1); G=glass[s]; H,W=G.shape
                x=np.einsum('bk,tkd->tbd',bary,uv); g=G[np.clip((x[...,1]*H).astype(int),0,H-1),np.clip((x[...,0]*W).astype(int),0,W-1)].mean(1)
                kind=np.where(g>.06,SHEETS[s][0],0)
                for k,r in SHEETS[s][1]: kind[(g>.06)&inside(mid,r)]=k
                lo,hi=uv.min(1),uv.max(1)                                        # a whole part of the sign, not a strip from its edge
                for K,places in((SIGN,SIGNS),(LAMP,LAMPS)):
                    for r in places.get(s,[]): kind[inside(uv,r).all(1)&(hi-lo>[.012,.4*(r[3]-r[1])]).all(1)]=K
                # triangles that share corners are one window
                boss={}
                def find(i):
                    while boss.setdefault(i,i)!=i: boss[i]=boss[boss[i]]; i=boss[i]
                    return i
                w=np.nonzero(kind)[0]
                for t in w: a,b,c=(find(int(i)) for i in F[t]); boss[b]=a; boss[find(c)]=a
                group={}
                for t in w: group.setdefault((find(int(F[t][0])),int(kind[t])),[]).append(t)
                for (_,k),T in group.items():
                    if os.environ.get('SHOW') and k==SIGN: print(name,l,s,len(T),uv[T].reshape(-1,2).min(0).round(3),uv[T].reshape(-1,2).max(0).round(3))
                    v=np.unique(F[T]); P=m.p[v]; c=(P.min(0)+P.max(0))/2; n=np.cross(m.p[F[T][:,1]]-m.p[F[T][:,0]],m.p[F[T][:,2]]-m.p[F[T][:,0]]).sum(0); n/=np.linalg.norm(n)+1e-12
                    num=63 if k==SIGN else number(c)
                    if l and k!=SIGN:
                        best=min(((np.linalg.norm(q['c']-c),q['num']) for q in first if q['k']==k),default=(9,0))
                        if best[0]<2: num=best[1]
                    quads.append(dict(k=k,num=num,c=c,n=n,v=v,T=T,sheet=s,P=m.p[F[T]],uv=uv[T])); code_(m,v,k,num); count[k]+=1
                # wall that hangs on the corners of one window belongs to it, otherwise the edge of the pane would fade out
                lit=(m.c[:,2]&7)>0; left=np.nonzero(kind==0)[0]
                while len(left):
                    near=[t for t in left if 0<lit[F[t]].sum()<3]; grown=0
                    for t in near:
                        on=[i for i in F[t] if m.c[i,2]&7]; who={(int(m.c[i,2]&7),int(m.c[i,0]&7)+(int(m.c[i,1]&7)<<3)) for i in on}
                        if len(who)==1: (k,num),=who; code_(m,np.array([i for i in F[t] if not m.c[i,2]&7],int),k,num) if len(on)<3 else None; grown+=1
                    lit=(m.c[:,2]&7)>0; left=np.array([t for t in left if not lit[F[t]].all()],int)
                    if not grown: break
            if not l: first=quads
            changed+=m.save(); levels.append((m,sheets))
        models[name]=(levels,first)
        if own: open(f,'wb').write(data)
    print('kit: %d files changed; windows of homes %d, offices %d, shops %d, signs %d, lamps %d'%(changed,*count[1:6]))
    if only: return
    picture(A,models); merged(A,models); sys.stdout.flush(); os._exit(0)
def code_(m,v,kind,num): c=m.c[v]; code(c,kind,num); m.raw[v,16:20]=c; m.c=m.raw[:,16:20]

def picture(A,models):
    """Kit_far_I.png: red = kind * 64 + number of the nearest window, green = how much of the dot is window, blue = how bright it is. 1024 x 512, smaller copies beside it."""
    W,H=1024,512; S=4; far=np.asarray(Image.open(f'{A}/Kit/Textures/Kit_far_A.png').convert('RGBA')).astype(float)/255; fn=np.asarray(Image.open(f'{A}/Kit/Textures/Kit_far_N.png').convert('RGBA'))[...,2]
    assert far.shape[:2]==(H*S,W*S); lum=(far[...,:3]**2.2)@[.25,.65,.10]; gl=(fn>178).astype(float); R=np.zeros((H,W),'u1'); G=np.zeros((H,W)); B=np.zeros((H,W)); put=np.zeros((H,W),bool)
    for name,(levels,first) in sorted(models.items()):
        m,sheets=levels[-1]
        if 'far' not in sheets: continue
        F=m.tri[sheets.index('far')]; Q=[q for q in first if q['k']<LAMP]
        for t in F:
            P=m.p[t]; n=np.cross(P[1]-P[0],P[2]-P[0]); a=np.linalg.norm(n)
            if a<1e-6: continue
            n/=a; u=np.stack([m.u[t][:,0]*W,(1-m.u[t][:,1])*H],-1); x0,y0=np.floor(u.min(0)).astype(int); x1,y1=np.ceil(u.max(0)).astype(int); xs,ys=np.meshgrid(np.arange(max(x0,0),min(x1,W)),np.arange(max(y0,0),min(y1,H)))
            d=(u[1,0]-u[0,0])*(u[2,1]-u[0,1])-(u[2,0]-u[0,0])*(u[1,1]-u[0,1])
            if abs(d)<1e-6 or not xs.size: continue
            px,py=xs+.5-u[0,0],ys+.5-u[0,1]; b=(px*(u[2,1]-u[0,1])-(u[2,0]-u[0,0])*py)/d; c=((u[1,0]-u[0,0])*py-px*(u[1,1]-u[0,1]))/d; e=.06; ok=(b>-e)&(c>-e)&(b+c<1+e)
            if not ok.any(): continue
            xs,ys=xs[ok],ys[ok]; X=P[0]+b[ok][:,None]*(P[1]-P[0])+c[ok][:,None]*(P[2]-P[0]); near=[q for q in Q if q['n']@n>.6]; best=np.full(len(xs),1e9); val=np.zeros(len(xs),int); hit=np.zeros(len(xs),bool); sign=np.zeros(len(xs),bool)
            if near:
                # distance to the box of each window in the plane of the wall; windows behind the wall (loggias) count as on it
                side=np.array([-n[2],0,n[0]]); side=side/np.linalg.norm(side) if np.linalg.norm(side)>.05 else np.array([1.,0,0]); up=np.cross(side,n); s,w=X@side,X@up; z=X@n
                for q in near:
                    K=q['P'].reshape(-1,3); a0,a1=(K@side).min(),(K@side).max(); b0,b1=(K@up).min(),(K@up).max(); deep=abs((K@n).mean()-z.mean())
                    if deep>6: continue
                    o=np.hypot(np.maximum(np.maximum(a0-s,s-a1),0),np.maximum(np.maximum(b0-w,w-b1),0)); D=o+deep*.02; k=D<best; best[k]=D[k]; val[k]=(min(q['k'],SHOP)<<6)|q['num']; hit[k]=o[k]<.08; sign[k]=q['k']==SIGN
            new=~put[ys,xs]; xs,ys,val,hit,sign,best=(q[new] for q in(xs,ys,val,hit,sign,best)); val[best>4]=0
            gb=np.stack([gl[ys*S+j,xs*S+i] for j in range(S) for i in range(S)]); lb=np.stack([lum[ys*S+j,xs*S+i] for j in range(S) for i in range(S)]); wt=np.where(sign,1.,gb); cov=wt.mean(0)
            R[ys,xs]=val; G[ys,xs]=np.where(hit&(val>=64),cov,0); B[ys,xs]=(lb*wt).sum(0)/np.maximum(wt.sum(0),1e-9); put[ys,xs]=True
    out=np.zeros((H,W+W//2,3),'u1'); x,y=0,0; r,g,l=R.astype(int),G,B
    for k in range(5):
        h,w=r.shape; out[y:y+h,x:x+w]=np.stack([r,np.round(g*255),np.round(np.sqrt(np.clip(l,0,1))*255)],-1).astype('u1'); x,y=(W,0) if k==0 else (x,y+h)
        q=lambda a:a.reshape(h//2,2,w//2,2).transpose(0,2,1,3).reshape(h//2,w//2,4); gg,rr,ll=q(g),q(r),q(l); i=(gg+1e-4*np.random.default_rng(k).random(gg.shape)).argmax(-1)[...,None]
        r=np.take_along_axis(rr,i,-1)[...,0]; l=(ll*gg).sum(-1)/np.maximum(gg.sum(-1),1e-9); g=gg.mean(-1)
    Image.fromarray(out).save(f'{A}/Kit/Textures/Kit_far_I.png',optimize=True); print('far sheet: %.0f %% of the dots have a window, mean %.3f'%((G>0).mean()*100,G.mean()),os.path.getsize(f'{A}/Kit/Textures/Kit_far_I.png')//1024,'KB')

def merged(A,models):
    """The houses of each square kilometre in one mesh: every house gets its own number. The bytes of the file stay where they are."""
    import UnityPy
    path=A+'/World/Meshes/Far.asset'; data=bytearray(open(path,'rb').read()); env=UnityPy.load(path); keep=[env,UnityPy.load(A+'/Data/City/City.asset')]; d=next(o for o in keep[1].objects if o.type.name=='MonoBehaviour').read_typetree()
    # first corner of the last level of every model, by sheet
    last={}
    for i,m in enumerate(d['models']):
        L=models.get(m['name']); 
        if L: last[i]=(m['name'],*L[0][-1])
    at={}
    for c in d['copies']:
        if c['model'] not in last: continue
        _,m,sheets=last[c['model']]; a=np.radians(c['yaw']); s,k=np.sin(a),np.cos(a); x,y,z=(c['pos'][q] for q in 'xyz')
        for sh,F in zip(sheets,m.tri):
            v=np.unique(F); p=m.p[0]*c['scale']; w=(x+p[0]*k+p[2]*s,y+p[1],z-p[0]*s+p[2]*k); at.setdefault(tuple(np.round(w,1)),[]).append((c,m,sh,w))
    good=bad=0
    for o in env.objects:
        if o.type.name!='Mesh': continue
        t=o.read_typetree(); name=t['m_Name']; sheet=name[name.index('Kit_')+4:] if 'Kit_' in name else ''
        if sheet!='far' and sheet not in SHEETS: continue
        v=t['m_VertexData']; raw=bytes(v['m_DataSize']); n=v['m_VertexCount']; V=np.frombuffer(raw,'u1').reshape(n,-1).copy(); assert V.shape[1]==24; P=V[:,:12].copy().view('<f4').reshape(-1,3); i=0; C=V[:,16:20].copy()
        big=1.3 if name.startswith('Region') else 1.
        while i<n:
            found=None
            for dx in(0,-.1,.1):
                for dy in(0,-.1,.1):
                    for dz in(0,-.1,.1):
                        for c,m,sh,w in at.get(tuple(np.round((round(float(P[i,0]),1)+dx,round(float(P[i,1]),1)+dy,round(float(P[i,2]),1)+dz),1)),[]):
                            if i+len(m.p)<=n and np.abs(np.array(w)-P[i]).max()<.03:
                                a=np.radians(c['yaw']); s,k=np.sin(a),np.cos(a); q=m.p*c['scale']; w2=np.stack([c['pos']['x']+q[:,0]*k+q[:,2]*s,c['pos']['y']+q[:,1],c['pos']['z']-q[:,0]*s+q[:,2]*k],-1)
                                if np.abs(w2-P[i:i+len(q)]).max()<.03: found=(c,m,sh); break
                        if found: break
                    if found: break
                if found: break
            if not found: bad+=1; code(C[i:i+1],0,0); i+=1; continue
            c,m,sh=found; k=len(m.p); q=m.c.copy(); f=(q[:,2]&7)==FAR
            if f.any(): r=q[f]; code(r,MERGED,house(c['pos']['x'],c['pos']['z'])); q[f]=r
            C[i:i+k]=q; i+=k; good+=1
        j=data.find(raw,o.byte_start,o.byte_start+o.byte_size); assert j>=0,name; V[:,16:20]=C; data[j:j+len(raw)]=V.tobytes()
    if bytes(data)!=open(path,'rb').read(): open(path,'wb').write(data); print('far houses: changed,',end=' ')
    print('far houses:',good,'found,',bad,'corners without a house')
if __name__=='__main__': main(sys.argv[1],*(a[5:] for a in sys.argv[2:] if a.startswith('only=')))
