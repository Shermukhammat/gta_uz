#!/usr/bin/env python3
"""What the player sees while driving: a street of the city, his car and the buttons, from the game's own camera (ChaseCamera).
   python3 drive.py <out folder> pack=<folder of city.py and lamps.py> meshes=<folder of mesh.py> [at=x,z] [hour=15] [size=1218x540] [hud=drive/gps] [set=distance:6,height:2.3] <car>[:<view>[:<km/h>[:<swipe>]]] ...
   Writes <out>/<car>_<view>_<km/h>.jpg and prints how big the car is in the picture."""
import json,os,subprocess,sys,shutil,tempfile
HERE=os.path.dirname(os.path.abspath(__file__)); out=os.path.abspath(sys.argv[1]); os.makedirs(out,exist_ok=True)
opt=dict(a.split('=',1) for a in sys.argv[2:] if '=' in a); jobs=[a for a in sys.argv[2:] if '=' not in a]; tmp=tempfile.mkdtemp(prefix='drive')
size=[int(x) for x in opt.get('size','1218x540').split('x')]; hour=opt.get('hour','15'); sim=HERE+'/../sim/sim.sh'
print(subprocess.run([sim,'measure','view',tmp+'/v.json',opt.get('at','4.4,150'),*[x.replace(':','=') for x in opt.get('set','').split(',') if x],*jobs],capture_output=True,text=True,check=True).stdout,end='')
look=json.loads(subprocess.run([sim,'look',hour],capture_output=True,text=True,check=True).stdout)[hour]
J=json.load(open(tmp+'/v.json'))
for j in J: j.update(size=size,look=look)
ps=[]
for i in range(2):
    part=J[i::2]
    if part: json.dump(part,open(f'{tmp}/{i}.json','w')); ps.append(subprocess.Popen(['node',HERE+'/city.js',opt['pack'],f'{tmp}/{i}.json',tmp,opt['meshes']],stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True))
for p in ps: print(p.communicate()[0].replace('page: Failed to load resource: the server responded with a status of 404 (Not Found)\n',''),end='')
if opt.get('hud')!='no':
    cars=sorted({j['cars'][0]['id'] for j in J})
    for j in J:
        page=f"{opt.get('hud','drive/gps')}/in_{j['cars'][0]['id']}"+('/eyes' if 'Driver' in j['name'] else ''); ui=tempfile.mkdtemp(prefix='ui')
        subprocess.run([sim,'ui',ui,page],capture_output=True,text=True,check=True)
        subprocess.run(['python3',HERE+'/../ui/look.py',ui,f"back={tmp}/{j['name']}.png",f'wide={size[0]}'],capture_output=True,text=True,check=True)
        f=[x for x in os.listdir(ui) if x.endswith('.png')]; shutil.copy(f'{ui}/{f[0]}',f"{out}/{j['name']}.png"); shutil.rmtree(ui)
else:
    for j in J: shutil.copy(f"{tmp}/{j['name']}.png",out)
shutil.rmtree(tmp)
