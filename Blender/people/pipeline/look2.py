import sys; sys.path.insert(0,'/home/claude/work/life/src')
import numpy as np, cv2, mh, rast, body
from body import *
c=mh.catalog()
def head(hair,male,mode,W=250,H=250,skin=None,age=.5,race=(.5,.5,0),brow='eyebrow001'):
    p=shape(macro(1 if male else 0,age,.5,.5,.5,.6,race)); hr=Proxy(f'proxies/hair_{hair}.pack'); ey=Proxy('proxies/eyes_low-poly.pack'); br=Proxy(f'proxies/eyebrows_{brow}.pack'); la=Proxy('proxies/eyelashes_eyelashes01.pack')
    hy=joint(p,'head____head')[1] if 'head____head' in B.joints else 6.5
    v=rast.View(W*2,H,(0,hy+.9,17),(0,hy+.75,0),17)
    F,U=body_faces([hr.kill]); uv=B.a['uvs'].reshape(-1,2); sk=tex(skin or ('skin_young_caucasian_male.jpg' if male else 'skin_young_caucasian_female.jpg'),2048)
    for k,ang in enumerate((0.45,2.7)):
        ca,sa=np.cos(ang),np.sin(ang); R=np.array([[ca,0,sa],[0,1,0],[-sa,0,ca]]); T=np.array([(-1 if k==0 else 1)*1.28,0,0]); g=lambda q:q@R.T+T
        v.draw(g(p),F,uv,U,sk)
        v.draw(g(ey.fit(p)),ey.F,ey.uv,ey.FU,tex('eyes_brown.png'),alpha=.3)
        for x,al in ((br,.35),(la,.35)): v.draw(g(x.fit(p)),x.F,x.uv,x.FU,tex(x.mat['diffuse']),alpha=al,two=True)
        t=tex(hr.mat['diffuse'])
        if mode: t=t.copy(); 
        v.draw(g(hr.fit(p)),hr.F,hr.uv,hr.FU,t,alpha=0 if mode else .45,two=True)
    im=v.out().copy(); cv2.putText(im,f"{hair[:22]} {len(hr.F)}",(4,14),0,.4,(20,20,20),1,cv2.LINE_AA); return im
if __name__=='__main__':
    m=['short01','short02','short03','short04','afro01','culturalibre_hair_05']; w=['bob01','bob02','braid01','long01','ponytail01','culturalibre_hair_01','culturalibre_hair_02','elvs_double_mh_braid','elvs_french_braid_variation','elvs_reverse_french_braid_bun','rehmanpolanski_hair_bun_brown','toigo_blunt_bob','toigo_curled_under_bob_with_bangs']
    A=[head(h,True,0) for h in m]+[head(h,False,0) for h in w]
    n=4; rows=[np.hstack((A[i:i+n]+[np.full_like(A[0],150)]*n)[:n]) for i in range(0,len(A),n)]
    cv2.imwrite('/tmp/hair.jpg',np.vstack(rows)[:,:,::-1],[1,88])
