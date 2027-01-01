#!/usr/bin/env python3
"""The city at several hours and places on one sheet, drawn with the game's own shaders and the look of DayLook.
   python3 sheet.py <out.jpg> <columns> <hour,hour,...> <view,view,...> pack=<folder of city.py and lamps.py> [size=1000x444] [jobs=2] [glow=LampGlow] [pools=Pools] [cars=<json>] [meshes=<folder of mesh.py>] [values=<json>]
   The places are in views.json: eye and at, in metres of the city."""
import json,subprocess,sys,os,shutil,tempfile
from PIL import Image,ImageDraw
out,cols,hours,views=sys.argv[1],int(sys.argv[2]),sys.argv[3].split(','),sys.argv[4].split(',')
opt=dict(a.split('=',1) for a in sys.argv[5:])
HERE=os.path.dirname(os.path.abspath(__file__)); TMP=tempfile.mkdtemp(prefix='sheet')
V=json.load(open(HERE+'/views.json'))
L=json.loads(subprocess.run([HERE+'/../sim/sim.sh','look',*hours],capture_output=True,text=True,check=True).stdout)
jobs=[]
size=[int(x) for x in opt.get('size','812x360').split('x')]
for v in views:
    for h in hours:
        j=dict(name=f'{v}_{h}',size=size,look=L[h],**V[v]); 
        for k in('glow','pools'):
            if k in opt: j[k]=opt[k]
        if 'cars' in opt: j['cars']=json.load(open(opt['cars']))
        if 'values' in opt: j['values']=json.loads(opt['values'])
        jobs.append(j)
n=int(opt.get('jobs','2')); parts=[jobs[i::n] for i in range(n)]; ps=[]
for i,p in enumerate(parts):
    if not p: continue
    f=f'{TMP}/{i}.json'; json.dump(p,open(f,'w')); ps.append((f,subprocess.Popen(['node',HERE+'/city.js',opt['pack'],f,TMP,*( [opt['meshes']] if 'meshes' in opt else [])],stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True)))
for f,p in ps: print(p.communicate()[0].replace('page: Failed to load resource: the server responded with a status of 404 (Not Found)\n',''),end=''); os.remove(f)
W,H=size; rows=(len(jobs)+cols-1)//cols; s=Image.new('RGB',(W*cols,H*rows))
for i,j in enumerate(jobs):
    im=Image.open(f'{TMP}/{j["name"]}.png').convert('RGB'); ImageDraw.Draw(im).text((6,4),j['name'],fill=(255,80,80)); s.paste(im,((i%cols)*W,(i//cols)*H))
s.save(out,quality=88); print(s.size)
shutil.rmtree(TMP)
