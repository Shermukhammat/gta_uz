"""Looks for the places where a car is filled: fuel cap and charging socket on the side and at the end where the real car has them (table SIDE), the gas valve
under the front edge of the bonnet. Flat painted sheet of the body, no door, no lamp, no gap in it.
   python3 filler.py <Assets> <id> [<id> ...]      writes "fill, fillOut, plug, plugOut, valve" into Cars/Models/<id>.json (read by CarAssembler)
x below 0 = left. Cars without a fuel cap or without a socket do not get one."""
import bpy,sys,json,numpy as np
from doors import U
A=sys.argv[1]+'/Cars/Models/'
REST=(0,15)
# Real cars, from photos (docs/superpowers/plans/2027-01-02-filler-sides.md): L left, R right, r rear quarter, f front wing. First the fuel cap, then the charging socket.
SIDE=dict(tico='Lr -',matiz='Rr -',spark='Rr -',damas='Rr -',nexia1='Rr -',nexia2='Rr -',nexia3='Rr -',cobalt='Rr -',lacetti='Rr -',gentra='Rr -',onix='Lr -',tracker='Lr -',equinox='Lr -',malibu1='Rr -',malibu2='Lr -',
    k5='Lr -',e34='Rr -',x5='Rr -',f90='Rr -',gklass='Rr -',tesla='- Lr',zeekr='- Lr',yuanup='- Rf',han='- Rr',chazor='Lr Rr',s07='Rr Lr',l07='Lr Rr',l9='Rr Lr')
FLAP=dict(l9=(1.04,-1.685),f90=(.87,-1.68),e34=(.69,-1.845),chazor=(.90,-1.54),s07=(1.025,-1.55),l07=(.95,-1.607),zeekr=(.93,-1.73))      # the model has a flap of its own: y, z

def sheet(i):
    """corners of the near body in Unity axes, part number and "is it paint" of every triangle"""
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=A+i+'.fbx');o=bpy.data.objects['Body_LOD0'];bpy.context.view_layer.update();m=o.data;m.calc_loop_triangles();n=len(m.loop_triangles)
    V=np.array([o.matrix_world@q.co for q in m.vertices]);tv=np.array([t.vertices for t in m.loop_triangles]);tl=np.array([t.loops for t in m.loop_triangles]);P=U(V[tv])
    c=np.zeros(len(m.loops)*4);m.color_attributes[0].data.foreach_get('color_srgb' if False else 'color',c);a=c.reshape(-1,4)[tl,3].mean(1)*255;t=np.zeros(len(m.loops)*2);m.uv_layers[0].data.foreach_get('uv',t);t=t.reshape(-1,2)[tl].mean(1)
    im=bpy.data.images.load(A+i+'_mask.png');w,h=im.size;M=np.array(im.pixels[:],np.float32).reshape(h,w,4);x=np.clip((t[:,0]%1*w).astype(int),0,w-1);y=np.clip((t[:,1]%1*h).astype(int),0,h-1)
    return P,np.round((a-8)/16).astype(int),M[y,x,0]>.5

def skin(P,part,paint,ys,zs):
    """for every point of the grid the outermost x of the left side and the triangle it lies on (-1 = none)"""
    Y,Z=np.meshgrid(ys,zs,indexing='ij');X=np.full(Y.shape,9.);T=np.full(Y.shape,-1)
    near=(P[...,0].mean(1)<0)&(P[...,1].max(1)>ys[0])&(P[...,1].min(1)<ys[-1])&(P[...,2].max(1)>zs[0])&(P[...,2].min(1)<zs[-1])
    for k in np.where(near)[0]:
        a,b,c=P[k][:,[1,2]];d=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
        if abs(d)<1e-9:continue
        u=((b[0]-Y)*(c[1]-Z)-(c[0]-Y)*(b[1]-Z))/d;v=((c[0]-Y)*(a[1]-Z)-(a[0]-Y)*(c[1]-Z))/d;w=1-u-v;m=(u>=-1e-6)&(v>=-1e-6)&(w>=-1e-6);x=u*P[k,0,0]+v*P[k,1,0]+w*P[k,2,0];m&=x<X;X[m]=x[m];T[m]=k
    return X,T

def place(P,part,paint,y0,z0,dy,dz,half=.075,any=False):
    """the flattest spot near y0,z0. -> point, outward direction, unevenness"""
    s=.015;n=int(round(half/s));ys=np.arange(y0-dy-half,y0+dy+half+1e-6,s);zs=np.arange(z0-dz-half,z0+dz+half+1e-6,s);X,T=skin(P,part,paint,ys,zs);good=(T>=0)&(any|paint[T]&np.isin(part[T],REST));best=None
    g=np.array([(i,j) for i in range(-n,n+1) for j in range(-n,n+1)])*s;M=np.c_[g,np.ones(len(g))];I=np.linalg.pinv(M)
    for i in range(n,len(ys)-n):
        for j in range(n,len(zs)-n):
            b=(slice(i-n,i+n+1),slice(j-n,j+n+1))
            if not good[b].all():continue
            x=X[b].ravel();f=I@x;dev=np.abs(M@f-x).max();cost=((ys[i]-y0)/.16)**2+((zs[j]-z0)/.30)**2+(dev/.006)**2+max(0,np.hypot(*f[:2])-.25)*8
            if best is None or cost<best[0]:o=np.array([-1,f[0],f[1]]);best=(cost,np.array([f[2],ys[i],zs[j]]),o/np.linalg.norm(o),dev)
    return best[1:] if best else None

v3=lambda v:dict(zip('xyz',(round(float(c),4) for c in v)))
for i in sys.argv[2:]:
    J=json.load(open(A+i+'.json'));P,part,paint=sheet(i);lo,hi=P.reshape(-1,3).min(0),P.reshape(-1,3).max(0);L,H=hi[2]-lo[2],hi[1];wf,wr=J['wheels'][0]['z'],J['wheels'][2]['z'];out=[]
    mirror=P*np.array([-1,1,1])
    for name,where in zip(('fill','plug'),SIDE[i].split()):
        J.pop(name,None);J.pop(name+'Out',None)
        if where=='-':continue
        right,rear=where[0]=='R',where[1]=='r';Q=mirror if right else P;own=FLAP.get(i) if rear else None
        y0,z0,dy,dz=(min(1.02,max(.80,.57*H)),wr-.12,.20,.42) if rear else (min(1.0,max(.78,.54*H)),wf-.12,.20,.34)
        b=(place(Q,part,paint,*own,.008,.008,.06,True) if own else None) or place(Q,part,paint,y0,z0,dy,dz) or place(Q,part,paint,y0,z0,dy,dz,.045)
        if not b:out.append(name+' NOT FOUND');continue
        f=np.array([-1 if right else 1,1,1]);J[name]=v3(b[0]*f);J[name+'Out']=v3(b[1]*f);out.append(f'{name} {where} {np.round(b[0]*f,3)} out {np.round(b[1]*f,2)} uneven {b[2]*1000:.1f} mm')
    h=P[part==3].reshape(-1,3);J.pop('valve',None)
    if len(h):
        z=h[:,2].max()-.13;m=(np.abs(np.abs(h[:,0])-.35)<.16)&(np.abs(h[:,2]-z)<.09)
        if not m.any():m=np.abs(h[:,2]-z)<.09
        J['valve']=v3((-.35,h[m,1].max()-.085,z));out.append(f"valve {np.round((-.35,h[m,1].max()-.085,z),2)}")
    json.dump(J,open(A+i+'.json','w'));print(f'{i:8s}',' | '.join(out))
