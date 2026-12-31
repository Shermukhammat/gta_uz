"""Takes the levels of a car out of its files for bench.js.   python3 mesh.py <Assets> <out folder> <id>...      (needs the Python module bpy)"""
import bpy,sys,os,re,json,shutil,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE+'/../../Blender/cars')
from doors import U,read
def main(A,out,ids):
    os.makedirs(out,exist_ok=True); M=A+'/Cars/Models/'
    for i in ids:
        J=json.load(open(M+i+'.json')); blob=[]; L=[]; n=0
        for f in(i,i+'_cabin'):
            if not os.path.exists(M+f+'.fbx'): continue
            bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=M+f+'.fbx'); O=bpy.data.objects; pv=J['doorPivot']
            for d in('Door_LOD0','Door_LOD1','DoorGlass'):
                if d in O and O[d].location.length<1e-4: O[d].location=(-pv['x'],-pv['z'],pv['y'])
            bpy.context.view_layer.update()
            for o in O:
                k=o.name
                if o.type!='MESH' or not(k in('Glass','DoorGlass','Interior','DoorCard','SteeringWheel') or re.match(r'(Body|Door|Wheel_..)_LOD\d$',k)): continue
                if k in('Interior','DoorCard') and f==i and os.path.exists(M+i+'_cabin.fbx'): continue
                P,N,T,C=read(o); P,N=U(P)[:,::-1],U(N)[:,::-1]; T,C=T[:,::-1],C[:,::-1]                     # the other way round: Unity's axes are a mirror picture
                if k.startswith('Wheel_') and abs(P.reshape(-1,3).mean(0)).max()<.3: w=J['wheels'][('FL','FR','RL','RR').index(k[6:8])]; P=P+np.array([w[a] for a in 'xyz'])
                if k=='SteeringWheel' and abs(P.reshape(-1,3).mean(0)).max()<.1:
                    h,t=J['wheelHub'],np.radians(J['wheelTilt']); c,s=np.cos(t),np.sin(t); R=np.array([[1,0,0],[0,c,-s],[0,s,c]]); P=P@R.T+np.array([h[a] for a in 'xyz']); N=N@R.T
                q=np.zeros(P.shape[0]*3,dtype=[('p','<f4',3),('n','<f4',3),('t','<f4',2),('c','u1',4)]); q['p']=P.reshape(-1,3); q['n']=N.reshape(-1,3); q['t']=T.reshape(-1,2); q['c']=np.clip(np.round(C.reshape(-1,4)*255),0,255); blob.append(q.tobytes()); L.append(dict(name=k,first=n,count=len(q))); n+=len(q)
        open(f'{out}/{i}.bin','wb').write(b''.join(blob)); json.dump(dict(meshes=L,info=J),open(f'{out}/{i}.json','w'))
        own=[i+'_cabin'] if os.path.exists(M+i+'_cabin_albedo.png') else []                   # a car with its own picture for the inside
        for f in(i,'cabin',*own):
            for t in('albedo','mask'): shutil.copy(f'{M}{f}_{t}.png' if os.path.exists(f'{M}{f}_{t}.png') else f'{HERE}/../../Game/Assets/Cars/Models/{f}_{t}.png',f'{out}/{f}_{t}.png')
        print('MESH',i,n//3,[x['name'] for x in L],flush=True)
if __name__=='__main__': main(sys.argv[1],sys.argv[2],sys.argv[3:])
