"""Puts the street lamps into a pack of city.py, after ../sim/sim.sh lamps <pack>: the light map as a picture and one mesh of glowing squares ("LampGlow").
   python3 lamps.py <pack folder>"""
import json,sys,numpy as np
from PIL import Image
D=sys.argv[1]; p=np.fromfile(D+'/Lamps.raw','u1').reshape(2048,2048,4); Image.fromarray(p[::-1].copy()).save(D+'/Lamps.png',compress_level=1)
p=np.fromfile(D+'/Near.raw','u1').reshape(512,512,4); Image.fromarray(p[::-1].copy()).save(D+'/Near.png')
h=np.fromfile(D+'/Heads.raw','<f4').reshape(-1,7); n=len(h); q=np.zeros((n,4),dtype=[('p','<f4',3),('c','u1',4),('u','<f4',2)])
q['p']=h[:,None,:3]; q['c'][...,:3]=np.round(np.sqrt(h[:,None,3:6])*255); q['c'][...,3]=np.round(h[:,None,6]/4*255); q['u']=np.array([[-1,-1],[1,-1],[1,1],[-1,1]])
i=(np.arange(n)[:,None]*4+np.array([0,1,2,0,2,3])).astype('<u4'); J=json.load(open(D+'/pack.json')); b=open(D+'/pack.bin','rb').read(); old=J['meshes'].get('LampGlow'); last=old and old['i']+old['sub'][0][1]*old['wide']==len(b); at=old['v'] if last else len(b); v=q.tobytes()      # a model of place.py may stand behind the old ones
J['meshes']['LampGlow']=dict(v=at,count=n*4,stride=24,at=dict(position=[3,'f',0],color=[4,'u',12],uv=[2,'f',16]),i=at+len(v),wide=4,sub=[[0,n*6]])
open(D+'/pack.bin','wb').write(b[:at]+v+i.tobytes()); json.dump(J,open(D+'/pack.json','w')); print(n,'lamps')
