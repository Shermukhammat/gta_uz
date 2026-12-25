"""Writes everything Unity needs: Blender/people/export/people.bin (skeleton, meshes, clips) and one atlas per person.
Axes: MakeHuman is right handed (+x = left of the person), Unity left handed: x is mirrored."""
import numpy as np, pickle, struct, shutil, sys
sys.path.insert(0,'/home/claude/work/life/src')
from rig import BONES, PI, ID
C='/home/claude/work/life/cast/'; R='/mnt/user-data/outputs/gta_uz/.work/life/'; OUT=R+'Blender/people/export/people.bin'
W=(236,238,240)
# id: how common, pace m/s, female, child, walk style, looks [(top, bottom, hair)]
B=(66,52,45); DB=(88,62,47)
CAST={
'bolta':(0,1.4,0,0,'Walk',[((205,)*3,(205,)*3,B)]),
'aziza':(0,1.35,1,0,'WalkF',[((205,)*3,(205,)*3,(78,56,45))]),
'm_office':(1.3,1.38,0,0,'Walk',[(W,(60,64,76),B),((172,196,222),(72,72,80),B),((206,206,204),(92,82,71),DB),((222,206,196),(58,61,73),B)]),
'm_student':(1.3,1.45,0,0,'Walk',[((150,42,44),(66,86,120),B),((228,228,224),(62,74,104),B),((72,75,82),(88,104,130),DB),((62,96,78),(52,56,66),B),((198,152,62),(62,68,88),B)]),
'm_sport':(.9,1.5,0,0,'Walk',[((205,)*3,(205,)*3,B),((112,112,118),(112,112,118),B)]),
'm_worker':(.6,1.25,0,0,'Walk',[((122,126,130),(196,88,30),B),((186,186,180),(46,64,104),B),((96,100,104),(74,86,66),DB)]),
'm_suit':(.6,1.35,0,0,'Walk',[((64,70,90),(0,0,0),(92,87,84)),((92,92,98),(0,0,0),B),((104,88,73),(0,0,0),(110,106,102))]),
'm_elder':(.5,.78,0,0,'WalkOld',[((205,)*3,(205,)*3,(215,212,206))]),
'm_elder2':(.8,.95,0,0,'WalkOld',[((98,89,79),(70,70,78),(168,165,160)),((104,109,117),(68,68,76),(196,194,190)),((72,82,108),(86,80,74),(120,116,112))]),
'f_young':(1.2,1.3,1,0,'WalkF',[((228,206,206),(50,62,90),(82,56,44)),((236,234,228),(58,68,98),B),((158,196,186),(60,72,98),B),((80,80,90),(80,96,122),(70,42,28))]),
'f_office':(1.,1.28,1,0,'WalkF',[((238,236,232),(64,64,82),(94,62,46)),((196,212,230),(78,75,87),B),((150,48,66),(66,66,76),B)]),
'f_atlas':(.8,1.18,1,0,'WalkF',[((205,)*3,(205,)*3,B)]),
'f_mother':(.9,1.12,1,0,'WalkF',[((205,)*3,(205,)*3,B)]),
'f_buvi':(.7,.72,1,0,'WalkOld',[((205,)*3,(205,)*3,(150,146,140))]),
'k_boy':(.7,1.35,0,1,'Walk',[((44,74,130),(0,0,0),B),((130,38,40),(0,0,0),B),((52,96,70),(0,0,0),DB)]),
'k_girl':(.7,1.25,1,1,'WalkF',[((190,60,110),(0,0,0),B),((112,72,150),(0,0,0),DB),((58,104,160),(0,0,0),B)])}
def s(f,t): b=t.encode(); f.write(bytes([len(b)])+b)
def fl(f,a): f.write(np.asarray(a,'<f4').tobytes())
def main():
    ref=pickle.load(open(C+'bolta.pkl','rb'))['J'][0][1]; clips=pickle.load(open(C+'clips.pkl','rb')); f=open(OUT,'wb'); f.write(b'UZP2'); f.write(struct.pack('<i',len(BONES)))
    for i,b in enumerate(BONES): s(f,b); f.write(struct.pack('<i',PI[i]))
    M=np.array([-1.,1,1]); f.write(struct.pack('<i',len(CAST)))
    for n,(share,pace,fem,child,walk,looks) in CAST.items():
        d=pickle.load(open(C+n+'.pkl','rb')); k=d['J'][0][1]/ref; s(f,n); f.write(struct.pack('<4f2B',k,d['height'],share,pace,fem,child)); s(f,walk); f.write(struct.pack('<i',len(looks)))
        for l in looks: fl(f,np.array(l,float).ravel()/255.)
        fl(f,d['J']/k*M); fl(f,(d['eye'] if 'eye' in d else d['J'][ID['Head']]+[0,.075,.085])/k*M); f.write(struct.pack('<i',len(d['lods'])))
        for li,l in enumerate(d['lods']):
            V=l['V']/k*M; N=l['N']*M; F=l['F'][:,[0,2,1]]; g=np.linalg.norm(np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]),axis=1)>1e-9; F=F[g]; split=0
            if li==0 and n in('bolta','aziza'):       # hero: head and hair last, so that they can be hidden in first person
                nm=l['names']; part=l['part'][g]; hw=(np.isin(l['B'],[ID['Head'],ID['Neck']])*l['W']).sum(1); base=d['J'][ID['Neck']][1]/k; c=V[F].mean(1); near=np.hypot(c[:,0],c[:,2]-d['J'][ID['Neck']][2]/k)<.135; hd=np.isin(part,[i for i,x in nm.items() if x in('hair','eyes','tie','braids')])|(hw[F].mean(1)>.45)|(near&(c[:,1]>base-.035)); F=np.r_[F[~hd],F[hd]]; split=int(hd.sum()); print(n,'head triangles',split,'of',len(F))
            f.write(struct.pack('<3i',len(V),len(F)*3,split*3)); fl(f,V); fl(f,N); fl(f,np.c_[l['UV'][:,0],1-l['UV'][:,1]]); f.write((np.clip(l['C'],0,1)*255).astype(np.uint8).tobytes()); f.write(l['B'].astype(np.uint8).tobytes()); fl(f,l['W'][:,0]); f.write(F.astype('<u2').tobytes())
        shutil.copy(C+n+'.png',R+'Game/Assets/People/Textures/'+n+'.png')
    f.write(struct.pack('<i',len(clips)))
    for n,c in clips.items(): s(f,n); f.write(struct.pack('<Bfi',c['loop'],c['speed'],len(c['q']))); q=c['q']; fl(f,np.stack([q[...,1],-q[...,2],-q[...,3],q[...,0]],-1)); fl(f,c['p']*M)
    f.close(); import os; print('people.bin',os.path.getsize(OUT)//1024,'KB',len(CAST),'people',len(clips),'clips')
main()
