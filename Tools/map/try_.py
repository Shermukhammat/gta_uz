import net,height,lanes,check,area,look,time,sys
t=time.time(); T=lambda s:print(round(time.time()-t,1),s)
E=net.streets(); G=height.Ground(); Z,g,want=height.solve(E,G); js,L=lanes.build(E,Z,G); T('lanes')
bad=check.run(L,js); print({k:len(v) for k,v in bad.items()})
A=area.make(E,js,Z); T('areas')
import pickle,collections; print(collections.Counter(s.t for s in A['strips']))
if __name__=='__main__':
    for n,a in enumerate(sys.argv[1:]): x,y,s=map(float,a.split(',')); look.draw(f'/tmp/map/l{n}.jpg',x,y,s,A,L,js)
    T('pictures')
