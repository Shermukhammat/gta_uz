"""Everything from the real data to the squares: python3 make.py [x,y,metres …] makes only the squares round these places"""
import sys,time,pickle,warnings,numpy as np; warnings.filterwarnings('ignore')
import net,height,lanes,check,area,land,mesh
t=time.time(); T=lambda s:print(round(time.time()-t,1),s,flush=True)
def world():
    E=net.streets(); G=height.Ground(); Z,g,want=height.solve(E,G); js,L=lanes.build(E,Z,G); print({k:len(v) for k,v in check.run(L,js).items()}); A=area.make(E,js,Z); T('areas'); w=mesh.prepare(E,Z,G,js,L,A,land.parks(),land.water()); T('ready'); w.E,w.js,w.L,w.G,w.Z=E,js,L,G,Z; return w
if __name__=='__main__':
    w=world(); keys=None
    if len(sys.argv)>1:
        keys=set()
        for a in sys.argv[1:]: x,y,s=map(float,a.split(',')); keys|={k for k in w.keys if abs(w.x0+(k[0]+.5)*256-x)<s/2+128 and abs(w.y0+(k[1]+.5)*256-y)<s/2+128}
        keys=sorted(keys)
    R=mesh.build(w,keys); T('meshes'); R={k:v for k,v in R.items() if v}; V=sum(len(v[0]) for v in R.values()); I=sum(len(v[1]) for v in R.values()); print(len(R),'squares',V,'vertices',I,'triangles')
    pickle.dump((w.x0,w.y0,R),open('/tmp/map/mesh.pkl','wb'))
