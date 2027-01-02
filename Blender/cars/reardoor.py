"""Makes the left rear door of a car a part of its own: it can be opened (the police put people in there).
   python3 reardoor.py <Assets> <id> [<id> ...]      changes <id>.fbx, <id>_cabin.fbx (colour A = 11, the number of the window of that door) and <id>.json
Only for models whose rear door is built of sheets of its own (the gaps are real gaps). Run after parts.py, jamb.py and lamps.py. Can run again."""
import bpy,sys,os,json,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from doors import U,read,write,join,parts,boxes
from parts import back,WINL,ALWAYS
import fbx
# box: what belongs to it lies in there completely (x from outside, y, z); not_: sheets in that box that stay with the car (a place inside of their own box and its size)
CAR=dict(malibu2=dict(skin=((-.95,-.63),(.262,1.395),(-1.352,-.228)),not_=[((-.95,-.70),(.28,.98),(-.345,-.22))],lining=((-.91,-.645),(.335,1.38),(-1.335,-.235)),hinge=(-.905,.66,-.262),
 seat=(-.33,.55,-.90)))
def within(P,box):
    lo,hi=boxes(P,parts(P)); return np.all([(lo[:,a]>box[a][0])&(hi[:,a]<box[a][1]) for a in range(3)],0)
def paint(X,k,part): C=X[3].copy(); C[k,:,3]=(part*16+8)/255.; return X[0],X[1],X[2],C
def old(X): return (X[3][:,0,3]*255//16).astype(int)==WINL
def main(A,ids):
    for i in ids:
        K=CAR[i]; f=A+'/Cars/Models/'+i; J=json.load(open(f+'.json')); n_={}
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f+'.fbx'); O=bpy.data.objects; pv=J['doorPivot']
        for n in('Door_LOD0','Door_LOD1','DoorGlass'):
            if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update(); all_=[]
        for n in('Body_LOD0','Body_LOD1'):
            X=read(O[n]); P=U(X[0]); k=within(P,K['skin']); 
            for b in K['not_']: k&=~within(P,b)
            X=paint(X,old(X),ALWAYS); write(O[n],paint(X,k,WINL)); n_[n]=int(k.sum())
            if n=='Body_LOD0': all_.append(P[k].reshape(-1,3))
        X=read(O['Glass']); k=(X[3][:,0,3]*255//16).astype(int)==WINL; G=U(X[0]); m=k&(G.mean(1)[:,2]<K['skin'][2][0]+.16)      # the small window behind the door does not open
        write(O['Glass'],paint(X,m,ALWAYS)); all_.append(G[k&~m].reshape(-1,3)); q=np.concatenate(all_); lo,hi=q.min(0),q.max(0); v=lambda a: dict(zip('xyz',[round(float(z),3) for z in a]))
        e=dict(part=WINL,center=v((lo+hi)/2),size=v(hi-lo),hinge=v(K['hinge']),axis=v((0,1,0)),door=True); J['parts']=[e if p['part']==WINL else p for p in J['parts']]; J['backSeat']=v(K['seat'])
        fbx.save(f+'.fbx')
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f+'_cabin.fbx'); O=bpy.data.objects; X=read(O['Interior']); k=within(U(X[0]),K['lining']); X=paint(X,old(X),ALWAYS); write(O['Interior'],paint(X,k,WINL)); n_['Interior']=int(k.sum())
        fbx.save(f+'_cabin.fbx'); json.dump(J,open(f+'.json','w')); print('REARDOOR',i,n_,e,flush=True)
if __name__=='__main__': main(sys.argv[1],sys.argv[2:])
