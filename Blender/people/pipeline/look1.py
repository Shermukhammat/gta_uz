import sys; sys.path.insert(0,'/home/claude/work/life/src')
import numpy as np, cv2, mh, rast, body
from body import *
c=mh.catalog(); men=[o for o in c['outfits'] if 'male_' in o['id'] and 'female' not in o['id'] or 'suit_with' in o['id'] or 'kimono' in o['id'] or 'tunic' in o['id']]
wom=[o for o in c['outfits'] if o not in men]
def show(o,male,shoe,hair,W=230,H=430):
    p=shape(macro(1 if male else 0,.5,.5,.45,.5,.6)); px=Proxy(o['file']); sh=Proxy(f'proxies/shoes_{shoe}.pack'); hr=Proxy(f'proxies/hair_{hair}.pack')
    v=rast.View(W*2,H,(0,-.2,62),(0,-.2,0),17)
    skin=tex('skin_young_caucasian_male.jpg' if male else 'skin_young_caucasian_female.jpg'); F,U=body_faces([px.kill,sh.kill]); uv=B.a['uvs'].reshape(-1,2)
    for k,ang in enumerate((0.5,3.6)):
        ca,sa=np.cos(ang),np.sin(ang); R=np.array([[ca,0,sa],[0,1,0],[-sa,0,ca]]); T=np.array([(-1 if k==0 else 1)*5.2,0,0])
        g=lambda q:q@R.T+T
        v.draw(g(p),F,uv,U,skin)
        for x,al in ((px,0),(sh,0),(hr,.4)):
            m=x.mat; t=tex(m['diffuse']); v.draw(g(x.fit(p)),x.F,x.uv,x.FU,t,alpha=al,two=True)
    im=v.out().copy(); cv2.putText(im,o['id'].replace('toigo_','')[:26]+f" {len(px.F)}",(4,14),0,.42,(20,20,20),1,cv2.LINE_AA); return im
if __name__=='__main__':
    A=[show(o,True,'shoes01','short02') for o in men]+[show(o,False,'shoes02','ponytail01') for o in wom]
    n=5; rows=[np.hstack((A[i:i+n]+[np.full_like(A[0],150)]*n)[:n]) for i in range(0,len(A),n)]
    im=np.vstack(rows); cv2.imwrite('/tmp/outfits.jpg',im[:,:,::-1],[1,85]); print(im.shape,len(A))
