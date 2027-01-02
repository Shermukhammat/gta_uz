"""Gives every lamp of a car its job and its light: what shines with the headlights, what when braking, turning and reversing, and where it is brightest.
   python3 lamps.py <Assets> <id> [<id> ...]      changes Body_LOD0 and Door_LOD0 in Cars/Models/<id>.fbx, the places of the lamps in <id>.json and, where a lens has no glow, <id>_mask.png
Run it after mirrors.py, before plates.py and levels.py. It wants the near model as it came: a file that went through it is refused.
The table CARS is written in metres as one sees the car straight from the front or from behind: x away from the middle (both sides the same), y up. Later lines win.
Vertex colour B = job * 16 + level. Level 1 is dark, 8 is usual, 14 is nearly twice that (UZCarPaint.shader); so a lens gets a bright core and a soft edge without a picture."""
import bpy,sys,os,json,numpy as np
from PIL import Image,ImageDraw
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import fbx
from doors import U,read,write
NO,LOW,HIGH,RED,TAIL,STOP,BACK,TURN,HEAD,DAY,FLASH,CORNER=0,1,2,3,4,5,6,7,9,11,12,13
# LOW low beam, stays on with the high one. HIGH high beam, a little light with the low one. HEAD both in one lamp. DAY daytime light. FLASH daytime light that is the turn light too
# RED tail light, brighter when braking. TAIL only tail light. STOP only when braking. BACK reversing. TURN turn light (left or right by its place). CORNER tail, brake and turn light in one
CELL=dict(black=2,matt=3,chrome=5,silver=6,glass=10,white=12,red=13,amber=14,reflector=20)        # plain colours in the lowest row of every picture
def box(a,b,c,d): return [(a,c),(b,c),(b,d),(a,d)]
def ball(x,y,r,h=None,n=14): return [(x+r*np.cos(t),y+(h or r)*np.sin(t)) for t in np.arange(n)*2*np.pi/n]
def line(p,w):
    """a band of this width along the points"""
    p=np.array(p,float); d=np.diff(p,axis=0); d/=np.linalg.norm(d,axis=1)[:,None]; n=np.stack([-d[:,1],d[:,0]],1); m=np.concatenate([n[:1],(n[1:]+n[:-1])/2,n[-1:]]); m/=np.maximum((m**2).sum(1),.25)[:,None]; return [tuple(q) for q in np.concatenate([p+m*w/2,(p-m*w/2)[::-1]])]
def L(job,shape=None,level=8,spots=(),look=None,only='lamp',deep=None,glow=None,cut=True):
    """job of everything inside the shape (None = everywhere on this side). spots: [(points, radius, strength)], points one place or a line, radius one number or (across, up).
    look: plain colour instead of the picture. only: 'lamp' what has been a lamp, 'any' (but never painted metal), or a tuple of jobs it had. deep: (from, to) metres along the car. glow: how much the picture lets through there (0 to 1)"""
    return dict(job=job,shape=shape,level=level,spots=[(np.array(p,float).reshape(-1,2),np.broadcast_to(r,2).astype(float),s) for p,r,s in spots],look=look,only=only,deep=deep,glow=glow,cut=cut)
def level(r,q):
    """how bright the places q (n,2) are in the lamp r"""
    b=np.full(len(q),float(r['level']))
    for p,w,s in r['spots']:
        e=q[:,None]/w; a=p/w
        if len(a)==1: d=np.linalg.norm(e[:,0]-a[0],axis=1)
        else: u=a[1:]-a[:-1]; t=np.clip(((e-a[:-1])*u).sum(2)/np.maximum((u*u).sum(1),1e-9),0,1); d=np.linalg.norm(e-a[:-1]-t[...,None]*u,axis=2).min(1)
        b=b+s*np.exp(-d*d)
    return np.clip(b,1,14)
def inside(c,shape):
    q=np.array(shape); r=np.zeros(len(c),bool)
    for (x0,y0),(x1,y1) in zip(q,np.roll(q,-1,0)): r^=((y0>c[:,1])!=(y1>c[:,1]))&(c[:,0]<(x1-x0)*(c[:,1]-y0)/(y1-y0+1e-12)+x0)
    return r
def places(P):
    """a number for each place where corners meet"""
    _,i=np.unique(np.round(P.reshape(-1,3)/2e-5).astype(np.int64),axis=0,return_inverse=True); return i.reshape(-1,3)
def split(X,I,at):
    """cuts triangles at the marked edges. at: {(a,b) with a<b: how far from a to b}. Neighbours are cut at the same place, so no gaps open -> new triangles, for each the old one"""
    M=int(I.max())+1; k=np.array([a*M+b for a,b in at],np.int64); t=np.array(list(at.values()),float); o=np.argsort(k); k,t=k[o],t[o]; J=np.roll(I,-1,1); e=np.minimum(I,J)*M+np.maximum(I,J); n=np.clip(np.searchsorted(k,e),0,len(k)-1); m=k[n]==e; w=np.where(I<J,t[n],1-t[n])
    many=m.sum(1); keep=np.flatnonzero(many==0); out=[[a[keep]] for a in X]; old=[keep]
    for c in(1,2,3):
        g=np.flatnonzero(many==c)
        if not len(g): continue
        first=(m[g].argmax(1) if c==1 else (np.argmin(m[g],1)+1)%3 if c==2 else np.zeros(len(g),int)); r=(first[:,None]+np.arange(3))%3; s=np.take_along_axis(w[g],r,1)[...,None]; new=[]
        for a in X:
            q=np.take_along_axis(a[g],np.repeat(r[...,None],a.shape[2],2),1); A,B,C=q[:,0],q[:,1],q[:,2]; D=A+(B-A)*s[:,0]; E=B+(C-B)*s[:,1]; F=C+(A-C)*s[:,2]; T=lambda *v: np.stack(v,1)
            new.append([T(A,D,C),T(D,B,C)] if c==1 else [T(D,B,E),T(A,D,E),T(A,E,C)] if c==2 else [T(A,D,F),T(D,B,E),T(F,E,C),T(D,E,F)])
        for z in range(len(new[0])):
            for h in range(len(X)): out[h].append(new[h][z])
            old.append(g)
    X=[np.concatenate(a) for a in out]; X[1]/=np.maximum(np.linalg.norm(X[1],axis=2,keepdims=True),1e-9); return tuple(X),np.concatenate(old)
def seen(X,z,s):
    """the triangles in the straight view: places (n,3,2), and which ones look this way. z 1 from the front, -1 from behind; s the side of the car, -1 the driver's"""
    P=U(X[0]); n=-np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); return np.stack([P[...,0]*s,P[...,1]],2),n[:,2]*z>1e-10,P[...,2].mean(1)*z
def cut(X,own,z,s,r,keep):
    """cuts along the outline of a lamp"""
    q=np.array(r['shape'],float); pad=.004
    for a,b in zip(q,np.roll(q,-1,0)):
        V,front,far=seen(X,z,s); I=places(X[0]); d=b-a; l=np.linalg.norm(d)
        if l<1e-5: continue
        d/=l; h=(V-a)@np.array([-d[1],d[0]]); u=(V-a)@d; h=np.where(abs(h)<2.5e-4,0,h); c=front&(h.min(1)<0)&(h.max(1)>0)&keep(X,own,far); g=np.flatnonzero(c)
        if not len(g): continue
        hi,hj=h[g],np.roll(h[g],-1,1); cross=hi*hj<0; t=np.where(cross,hi/np.where(cross,hi-hj,1),0); ui=u[g]; uj=np.roll(ui,-1,1); at=np.where(cross,ui+(uj-ui)*t,np.where(hi==0,ui,np.nan)); ok=(np.nanmax(at,1)>-pad)&(np.nanmin(at,1)<l+pad); g,cross,t=g[ok],cross[ok],t[ok]
        i=I[g]; j=np.roll(i,-1,1); E={}
        for k,e in np.argwhere(cross):
            x,y,w=int(i[k,e]),int(j[k,e]),float(t[k,e]); E[(x,y) if x<y else (y,x)]=w if x<y else 1-w
        if E: X,o=split(X,I,E); own=own[o]
    return X,own
def job(X): return np.floor(X[3][:,0,2]*255/16+1e-3).astype(int)
def painted(T,M):
    """triangles in the colour of the car"""
    W=M.shape[1]; c=T.mean(1); return M[np.clip(((1-c[:,1])*W).astype(int),0,W-1),np.clip((c[:,0]*W).astype(int),0,W-1),0]>127
def light(X,table,pictures,name):
    """X = one object (Blender axes). table: {1: lines for the front, -1: for the back}"""
    used=[]
    for z,rows in table.items():
        for s in(-1,1):
            own=np.full(len(X[0]),-1); before=job(X); before[before==10]=0; X=(X[0],X[1],X[2],np.concatenate([X[3],before[:,None,None].repeat(3,1).astype(float)],2)) if X[3].shape[2]==4 else X
            was=lambda X: X[3][:,0,4].astype(int)
            def may(r): return lambda X,own,far: (far>.25)&((was(X)>0) if r['only']=='lamp' else np.ones(len(own),bool) if r['only']=='any' else np.isin(was(X),r['only']))&((far>=r['deep'][0])&(far<=r['deep'][1]) if r['deep'] else True)
            for r in rows:
                if r['shape'] is not None and r['cut']: X,own=cut(X,own,z,s,r,may(r))
            V,front,far=seen(X,z,s); c=V.mean(1); part=np.round(X[3][:,0,3]*255).astype(int)//16; bare=painted(X[2],pictures['mask'])   # the walls of a lamp belong to it too, also those that look up or to the side
            for n,r in enumerate(rows): own[((front&~bare) if r['only']=='any' else front|(was(X)>0))&(part!=14)&may(r)(X,own,far)&(inside(c,r['shape']) if r['shape'] is not None else True)&(c[:,0]>-1e-4 if r['shape'] is None else True)]=n
            for _ in range(7):                                                       # finer where the light changes
                V,front,_=seen(X,z,s); I=places(X[0]); E={}
                for n in np.unique(own[own>=0]):
                    r=rows[n]
                    if not r['spots']: continue
                    g=np.flatnonzero((own==n)&front); a=V[g]; b=np.roll(a,-1,1); f=lambda q: level(r,q.reshape(-1,2)).reshape(-1,3); x,y,m=f(a),f(b),f((a+b)/2); size=np.linalg.norm(a-b,axis=2); bad=(size>.011)&((abs(m-(x+y)/2)>.9)|((size>.02)&(abs(x-y)>3.5)))
                    i=I[g]; j=np.roll(i,-1,1)
                    for k,e in np.argwhere(bad): p,q=int(i[k,e]),int(j[k,e]); E[(min(p,q),max(p,q))]=.5
                if not E: break
                X,o=split(X,I,E); own=own[o]
            V=seen(X,z,s)[0]; C=X[3]; T=X[2]
            for n in np.unique(own[own>=0]):
                r=rows[n]; g=own==n; j=r['job']; j=TURN+(s>0) if j==TURN else j; C[g,:,2]=(j*16+(np.round(level(r,V[g].reshape(-1,2))).reshape(-1,3) if j else 8))/255
                if r['look']: k=CELL[r['look']]; T[g]=((k*32+16)/1024,16/1024)
                elif r['glow'] is not None: used.append((T[g].copy(),r['glow'],n))
        if z<0: third(X)
    for t,g,n in used: shine(pictures,t,g,name,n)
    return (X[0],X[1],X[2],X[3][...,:4]) if X[3].shape[2]>4 else X
def third(X):
    """the brake lamp in the middle above the others is no tail light"""
    P=U(X[0]); c=P.mean(1); j=job(X); red=np.isin(j,(RED,TAIL,CORNER))&(c[:,2]<-.25); side=red&(abs(c[:,0])>.4)
    if side.any(): X[3][red&(abs(c[:,0])<.36)&(c[:,1]>c[side,1].max()+.03),:,2]+=(STOP-RED)*16/255
def shine(pictures,T,g,name,n):
    """these places of the picture let the light through"""
    M=pictures['mask']; W=M.shape[1]; low=T[...,1].max(1)<44/1024
    if low.any(): print('   ',name,'line',n,'is a plain colour, its glow stays')
    im=Image.new('L',(W,W)); d=ImageDraw.Draw(im)
    for t in T[~low]: d.polygon([(a*W-.5,(1-b)*W-.5) for a,b in t],fill=255,outline=255)
    M[...,2]=np.where(np.array(im)>0,np.maximum(M[...,2],int(round(g*255))),M[...,2]); pictures['changed']=True
def where(X):
    """middle of the light of each lamp: (jobs) -> for the left and the right side of the car, or None. Only what looks ahead (or back) near the end of the car: flashers in the mirrors and wings don't count"""
    P=U(X[0]); j=job(X); g=np.maximum(X[3][...,2].mean(1)*255-j*16-1,0); n=-np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); a=np.linalg.norm(n,axis=1); c=P.mean(1)
    def f(jobs,z):
        r=[]
        for s in(-1,1):
            for t in(.3,.05,-.5):                                                        # a small lamp at the corner may look more to the side than ahead (Cobalt)
                k=np.isin(j,jobs)&(c[:,2]*z>.3)&(c[:,0]*s>.12)&(g>0)&(n[:,2]*z>t*a)&(a>1e-9)
                if k.any(): break
            else: return None
            k&=c[:,2]*z>(c[k,2]*z).max()-.45; w=(a*g**1.5)[k]; r.append((c[k]*w[:,None]).sum(0)/w.sum()+[0,0,.02*z])
        return [dict(x=round(float(p[0]),4),y=round(float(p[1]),4),z=round(float(p[2]),4)) for p in r]
    return f
CARS={}
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'lamptable.py')).read())
def main(A,ids,again=False):
    for i in ids:
        if i not in CARS: print('LAMPS',i,'has no lines in the table'); continue
        f=A+'/Cars/Models/'+i; info=json.load(open(f+'.json'))
        if info.get('lamps') and not again: raise SystemExit(i+': went through lamps.py already, take the file from before')
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f+'.fbx'); O=bpy.data.objects; pv=info.get('doorPivot')
        if pv:
            for n in('Door_LOD0','Door_LOD1','DoorGlass'):
                if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update(); mask=Image.open(f+'_mask.png').convert('RGBA'); pic=dict(mask=np.array(mask),changed=False); all_=None
        for n in('Body_LOD0','Door_LOD0'):
            if n not in O: continue
            X=read(O[n]); a=len(X[0]); X=light(X,{z:CARS[i][k] for k,z in(('front',1),('rear',-1)) if k in CARS[i]},pic,n); write(O[n],X); print('LAMPS',i,n,a,'->',len(X[0]),'triangles'); all_=X if all_ is None else tuple(np.concatenate(q) for q in zip(all_,X))
        p=where(all_); keep=CARS[i].get('keep',()); had=lambda k,v: info.get(k) if k in keep or not v else v; head,tail=had('headLamps',p((LOW,HEAD),1)),had('tailLamps',p((RED,CORNER),-1)); turns=[p((TURN,TURN+1,FLASH,CORNER),z) for z in(1,-1)]
        if not head or not tail or None in turns: raise SystemExit(f'{i}: lamps are missing: head {head} tail {tail} turn {turns}')
        info['headLamps'],info['tailLamps'],info['turnLamps'],info['lamps']=head,tail,turns[0]+turns[1],1; print('LAMPS',i,'head',*head[1].values(),'tail',*tail[1].values(),'turn',*turns[0][1].values(),'/',*turns[1][1].values())
        fbx.save(f+'.fbx'); json.dump(info,open(f+'.json','w'))
        if pic['changed']: Image.fromarray(pic['mask']).save(f+'_mask.png',optimize=True)
if __name__=='__main__': a=[x for x in sys.argv[1:] if x!='--again']; main(a[0],a[1:],'--again' in sys.argv)
