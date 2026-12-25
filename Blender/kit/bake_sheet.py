"""python3 -I bake_sheet.py homes|civic|... work_folder texture_folder kit_folder [ao samples]: dump, render in this machine, finish."""
import sys, os, subprocess, importlib, json, time
here = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, here)
name, work, tex, kit = sys.argv[1:5]; aos = sys.argv[5] if len(sys.argv) > 5 else '96'
m = importlib.import_module('sheet_' + name); t = time.time(); os.makedirs(work, exist_ok=True)
m.R.dump(f'{work}/{name}')
r = subprocess.run([sys.executable, '-I', f'{here}/sheet_render.py', '--', f'{work}/{name}.npz', tex, f'{work}/{name}', str(m.R.A.size), 'cpu', 'col,ao,nrm,msk,hgt', aos], capture_output=True, text=True)
print('\n'.join(l for l in r.stdout.split('\n') if l.startswith(('pass', 'scene', 'done')))); 
if r.returncode: print(r.stderr[-3000:]); sys.exit(1)
from finish import finish
finish(m.R.A, f'{work}/{name}', f'{kit}/Textures', json.load(open(f'{work}/{name}_drips.json')), m.R.S, fixes=getattr(m, 'fixes', None), gt=getattr(m.R, 'gt', None)); print(name, 'ready', round(time.time() - t), 's')
