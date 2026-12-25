"""Do the colliders cover what a car can hit, and are the ways through open? python3 -I check_colliders.py kit_folder"""
import json, struct, sys, math
import numpy as np
K=sys.argv[1].rstrip('/')+'/'
T=json.load(open(K+'kit_table.json'))['items']
def verts(n):
    b=open(f'{K}Models/{n}.bytes','rb').read(); vc,sb=struct.unpack('<ii',b[12:20]); return np.frombuffer(b,'<f4',vc*3,20).reshape(-1,3)
def inside(c,P,e):
    q=P-np.array(c['c'],float)
    if c['kind']=='capsule': r,h=c['s'][:2]; y=np.clip(q[:,1],-max(0,h/2-r),max(0,h/2-r)); d=np.sqrt(q[:,0]**2+(q[:,1]-y)**2+q[:,2]**2); return d<=r+e
    # Unity Euler (z, x, y order): v' = Ry Rx Rz v ; inverse on q
    a,b,g=(math.radians(c.get(k,0) or 0) for k in ('yaw','pitch','roll'))
    Ry=np.array([[math.cos(a),0,math.sin(a)],[0,1,0],[-math.sin(a),0,math.cos(a)]]); Rx=np.array([[1,0,0],[0,math.cos(b),-math.sin(b)],[0,math.sin(b),math.cos(b)]]); Rz=np.array([[math.cos(g),-math.sin(g),0],[math.sin(g),math.cos(g),0],[0,0,1]])
    q=q@(Ry@Rx@Rz); s=np.array(c['s'],float)/2+e; return (np.abs(q)<=s).all(1)
low=[]
for it in T:
    if it['name'][-2:] in ('_b','_c','_d') and it['name'] not in ('panel9b','office_b','office_c','shop_b','shop_c','shop_d','house_b','house_c','house_d','chinar_b','city_tower_b'): continue
    P=verts(it['name']); P=P[(P[:,1]>.35)&(P[:,1]<2.2)]
    if not len(P) or not it['colliders']: low.append((it['name'],'no colliders' if not it['colliders'] else 'nothing low')); continue
    m=np.zeros(len(P),bool)
    for c in it['colliders']: m|=inside(c,P,.30)
    f=m.mean()
    if f<.9: bad=P[~m]; low.append((it['name'],round(float(f),2),'missing near',np.round(np.unique(np.round(bad/1.0),axis=0)[:6],1).tolist()))
print(*low,sep='\n')
free=dict(home_garage=[(x,1,z) for x in (-10,-6.25,-2.5) for z in np.arange(-8.0,8.4,.5)]+[(x,2.3,-1.9) for x in (-11.4,-10,-8.6,-7.6,-6.25,-4.9,-3.9,-2.5,-1.2)]+[(3,1,z) for z in np.arange(1.0,8.4,.5)],fuel_station=[(x,1.4,z) for x in (-10,-3.4,0,3.4,10) for z in np.arange(-3,10.8,.5)],oldsoviet5=[(x,1.5,z) for x in (-2,0,2) for z in np.arange(-6.4,6.4,.5)],ezgulik_arch=[(x,1.5,z) for x in (0,-11.5,11.5,-21.7,21.7) for z in np.arange(-3,3.1,.5)],bus_stop=[(x,1.2,.1) for x in np.arange(-1.5,1.6,.5)],minor_mosque=[(0,2,z) for z in np.arange(16,24,.5)],navoi_theatre=[(x,2,z) for x in (0,-12,12) for z in np.arange(33,41,.5)],choyxona=[(x,1.4,z) for x in (-6,-1.5,1.5) for z in np.arange(.2,7,.5)],tv_tower=[(16,1.5,5)],metro_entrance=[(x,1.2,z) for x in (-1.5,1.5) for z in np.arange(0,6,.5)],oliy_majlis=[(33,5,0)],house_b=[(2,1.4,3)],
    shop_ovchi=[(0,1,3.75)],avtosalon=[(x,1,z) for x in (1.6,4.4,7.2,10.0) for z in np.arange(2.4,10.9,.5)]+[(-5.4,1,z) for z in np.arange(2.3,10.9,.5)],patrul_post=[(x+q,1,z) for x in (-2.0,-4.8) for q in (-.9,0,.9) for z in np.arange(-4.0,4.4,.4)]+[(2.1,1,.8)],shifoxona=[(-1.5,1,z) for z in np.arange(3.9,6.4,.3)])
for n,pts in free.items():
    it=next(i for i in T if i['name']==n); P=np.array(pts,float); hit=[]
    for k,c in enumerate(it['colliders']):
        m=inside(c,P,0.0)
        if m.any(): hit.append((k,c['c'],c['s'],P[m][:2].tolist()))
    print(n,'open' if not hit else f'BLOCKED {hit}')
