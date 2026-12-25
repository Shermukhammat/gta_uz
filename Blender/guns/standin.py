"""Simple box guns with the final names, sizes and places, until the real models are there."""
import numpy as np, sys, os, cv2
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import gunfile
UVS={'metal':(.125,.5),'wood':(.375,.5),'black':(.625,.5),'steel':(.875,.5)}
def box(c,s,m,tilt=0):
    c=np.array(c,float); s=np.array(s,float)/2; V=[];N=[];F=[];T=[]
    for ax in range(3):
        for sg in(-1,1):
            n=np.zeros(3); n[ax]=sg; u=np.zeros(3); u[(ax+1)%3]=1; w=np.cross(n,u); b=len(V)
            for a,d in((-1,-1),(1,-1),(1,1),(-1,1)): V.append(n*s+u*s*a+w*s*d); N.append(n); T.append(np.r_[u,1])
            F+=[[b,b+2,b+1],[b,b+3,b+2]]
    V=np.array(V); N=np.array(N); t=np.radians(tilt); R=np.array([[1,0,0],[0,np.cos(t),-np.sin(t)],[0,np.sin(t),np.cos(t)]]); return V@R.T+c,N@R.T,np.array(T),np.tile(UVS[m],(len(V),1)),np.array(F)
def join(*b):
    V=[];N=[];T=[];U=[];F=[];o=0
    for v,n,t,u,f in b: V.append(v);N.append(n);T.append(t);U.append(u);F.append(f+o);o+=len(v)
    V,N,T,U,F=map(np.concatenate,(V,N,T,U,F)); a,b_,c=V[F[:,0]],V[F[:,1]],V[F[:,2]]; bad=(np.cross(b_-a,c-a)*N[F[:,0]]).sum(1)<0; F[bad]=F[bad][:,[0,2,1]]; return dict(V=V,N=N,T=T,UV=U,F=F)
def far(*p):
    o=0; k=['V','N','T','UV']; r={q:np.concatenate([x[q] for x in p]) for q in k}; F=[]
    for x in p: F.append(x['F']+o); o+=len(x['V'])
    r['F']=np.concatenate(F); return dict(name='Far',**r)
def gun(id,body,slide,mag,**k):
    parts=[dict(name='Body',**body)]
    if slide: parts.append(dict(name='Slide',**slide))
    if mag: parts.append(dict(name='Magazine',**mag))
    parts.append(far(*[p for p in(body,slide,mag) if p])); return dict(id=id,parts=parts,**k)
def main():
    G=[]
    G.append(gun('pistol',join(box((0,-.005,.0),(.030,.095,.046),'black',-12),box((0,.052,.065),(.026,.022,.165),'metal')),join(box((0,.075,.06),(.028,.026,.19),'steel')),join(box((0,-.03,-.004),(.022,.07,.032),'metal',-12)),
        muzzle=(0,.072,.158),eject=((.012,.078,.05),(1,0,0),(0,1,0)),left=((-.026,.004,.030),(0,-.35,.94),(1,0,-.15)),sight=(0,.094,-.028),butt=(0,0,-.05),slideBack=(0,0,-.038),magazineOut=(0,-.13,-.03),magazineHold=(0,-.062,-.012),chargeHold=(0,.086,-.02)))
    G.append(gun('smg',join(box((0,-.01,0),(.032,.10,.045),'black',-12),box((0,.055,.09),(.042,.062,.30),'metal'),box((0,.058,.29),(.022,.022,.14),'steel'),box((0,.055,-.17),(.016,.014,.24),'steel'),box((0,.02,-.285),(.022,.095,.014),'steel'),box((0,.095,-.02),(.012,.02,.02),'metal')),join(box((-.028,.07,.10),(.026,.012,.016),'steel')),join(box((0,-.055,.105),(.026,.18,.036),'metal',6)),
        muzzle=(0,.058,.365),eject=((.022,.066,.07),(1,.25,0),(0,1,0)),left=((0,.022,.175),(.80,.05,.60),(0,1,0)),sight=(0,.112,-.02),butt=(0,.03,-.292),slideBack=(0,0,-.06),magazineOut=(0,-.17,.02),magazineHold=(0,-.12,.11),chargeHold=(-.045,.07,.10)))
    G.append(gun('shotgun',join(box((0,-.012,-.02),(.034,.055,.11),'wood',-28),box((0,-.02,-.20),(.036,.10,.30),'wood',6),box((0,.045,.08),(.036,.065,.20),'metal'),box((0,.062,.45),(.022,.022,.58),'steel'),box((0,.034,.40),(.022,.022,.46),'metal')),join(box((0,.032,.34),(.046,.044,.17),'wood')),None,
        muzzle=(0,.062,.745),eject=((.020,.05,.07),(1,.2,0),(0,1,0)),left=((0,.008,.34),(.80,.05,.60),(0,1,0)),sight=(0,.088,-.0),butt=(0,-.02,-.355),slideBack=(0,0,-.085),magazineOut=(0,-.06,-.01),magazineHold=(0,.004,.09),chargeHold=(0,.02,.34)))
    G.append(gun('rifle',join(box((0,-.012,-.02),(.034,.055,.11),'wood',-28),box((0,-.02,-.20),(.036,.10,.30),'wood',6),box((0,.03,.22),(.040,.05,.42),'wood'),box((0,.058,.08),(.034,.04,.24),'metal'),box((0,.062,.53),(.018,.018,.62),'steel')),join(box((.030,.066,.03),(.036,.012,.014),'steel')),join(box((0,-.035,.10),(.026,.085,.07),'metal')),
        muzzle=(0,.062,.84),eject=((.018,.07,.06),(1,.3,0),(0,1,0)),left=((0,.003,.32),(.80,.05,.60),(0,1,0)),sight=(0,.092,.0),butt=(0,-.02,-.355),slideBack=(0,0,-.075),magazineOut=(0,-.12,-.01),magazineHold=(0,-.078,.10),chargeHold=(.04,.066,.03)))
    gunfile.write(G)
    im=np.zeros((64,256,4),np.uint8); no=np.zeros((64,256,4),np.uint8)
    for i,(c,sm,me) in enumerate((((52,54,58),110,200),((104,62,36),90,0),((30,30,32),70,0),((96,98,102),150,255))): im[:,i*64:(i+1)*64]=(c[2],c[1],c[0],sm); no[:,i*64:(i+1)*64]=(me,128,128,255)
    d=os.path.dirname(os.path.abspath(__file__))+'/export/'; cv2.imwrite(d+'guns_albedo.png',im); cv2.imwrite(d+'guns_shape.png',no); return G
if __name__=='__main__': main()
