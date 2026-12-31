"""Cars whose gaps are drawn as thin dark strips on the skin (parts.py, seams): cuts the driver's door exactly along its gap, as the right door is.
   python3 gaps.py <Assets> <id> [<id> ...]      changes Body_LOD0 and Door_LOD0 of Cars/Models/<id>.fbx
Skin of the wing that swings out with the door goes back to the body, skin of the door that stays on the body goes to the door. Run it before doors.py."""
import bpy,sys,os,json,numpy as np
from PIL import Image
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import parts as K,fbx
from scipy.spatial import cKDTree
from doors import U,read,write,join
def main(A,ids):
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx'; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; J=json.load(open(f[:-3]+'json')); pv=J['doorPivot']
        for n in('Door_LOD0','Door_LOD1','DoorGlass'):
            if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update(); u=lambda n: (lambda X:(U(X[0]),U(X[1]),X[2],X[3]))(read(O[n])); w=lambda X:(K.back(X[0]),K.back(X[1]),X[2],X[3]); M=np.array(Image.open(f[:-4]+'_mask.png').convert('RGBA')).astype(float)
        painted=lambda X: (lambda t: M[((1-t[:,1])*1024).astype(int).clip(0,1023),(t[:,0]*1024).astype(int).clip(0,1023),0]>128)(X[2].mean(1))
        B,D,G,DG=u('Body_LOD0'),u('Door_LOD0'),u('Glass')[0],u('DoorGlass')[0]
        for q,v in((B,0),(D,1)): q[3][...,3]=v                                                       # whose triangle it is
        belt=DG[...,1].min(); X,S=K.seams(join(B,D),painted(join(B,D))); at,low=K.leaf(S,D[0],D[1],belt,-1); z=X[0].mean(1); X=K.split(X,(z[:,0]<-.6)&(X[1].mean(1)[:,0]<-.2)&(z[:,2]>-.5)&(z[:,2]<1.1)&(X[3][:,0,3]<.5)&~painted(X),np.array([0,low,0]),np.array([0,1.,0]))
        
        for sd in(-1,1):                                                                              # above the end of the drawn gap the skin is cut along its continuation
            r=at if sd<0 else K.leaf(S,D[0],D[1],belt,1)[0]; z=X[0].mean(1); X=K.split(X,(z[:,0]*sd>.6)&(z[:,1]>r.top-.012)&(z[:,1]<belt+.05)&(abs(z[:,2]-r.tip[0][2])<.14)&painted(X),*r.tip)
        P=X[0]; own=X[3][:,0,3]>.5; c=P.mean(1); n=X[1].mean(1); L=np.linalg.norm(P-P[:,[1,2,0]],axis=2).max(1); a=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1); thin=a/np.maximum(L,1e-9)<.0105; paint=painted(X); k=X[3][:,0,2]*255//16
        skin=(c[:,0]<-.6)&(abs(n[:,0])>.2)&(c[:,1]<belt)&((k==0)|(k==10)); q=at(c); e=np.concatenate([s[1]+s[2]*np.linspace(0,s[3],9)[:,None] for s in S if s[1][0]<0]); line=skin&~paint&thin&(cKDTree(e).query(c)[0]<.007)&own&(c[:,1]<at.top+.012)&(~at(c+[0,0,.012])|~at(c-[0,0,.012]))          # the strips stay on the body where they lie on the gap
        up=c[:,1]>at.top-.01; go=((skin&(paint|~up))|((c[:,0]<-.6)&paint&(c[:,1]>belt-.05)&(c[:,1]<belt+.035)&(c[:,2]>c[skin&own][:,2].max()-.15)&((k==0)|(k==10))))&own&~q; come=skin&~own&q&(n[:,0]<-.2)&(paint|(c[:,0]<-.80))&~(thin&~paint); new=np.where(go|line,False,np.where(come,True,own)); C=X[3].copy(); C[...,3]=1; X=(X[0],X[1],X[2],C); a/=2
        write(O['Body_LOD0'],w(tuple(q[~new] for q in X))); write(O['Door_LOD0'],w(tuple(q[new] for q in X))); J['gaps']=[[[round(float(v),5) for v in s[1]],[round(float(v),5) for v in s[2]],round(float(s[3]),5),[round(float(v),5) for v in s[4]]] for s in S]; J['tris'].update({k:len(O[k].data.polygons) for k in('Body_LOD0','Door_LOD0')}); fbx.save(f); json.dump(J,open(f[:-3]+'json','w'))
        print('GAPS',i,'to the body',int(go.sum()),f'{a[go].sum()*1e4:.0f} cm2','to the door',int(come.sum()),f'{a[come].sum()*1e4:.0f} cm2','borders',len(S),'strips',int(line.sum()),'triangles',len(B[0])+len(D[0]),'to',len(P),flush=True)
if __name__=='__main__': main(sys.argv[1],sys.argv[2:])
