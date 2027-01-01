"""Turns one pass of a shader of the game into WebGL shaders, with the stand-ins of URP in stub/.
   python3 glsl.py <file.shader> <pass name> <out>       writes <out>.vert, <out>.frag and <out>.json (uniforms)
Needs glslang-tools and spirv-cross (apt). An error of the shader language shows up here, long before Unity sees it."""
import json,os,re,subprocess,sys,tempfile
HERE=os.path.dirname(os.path.abspath(__file__))
def part(text,name):
    """the HLSL of a pass, with what stands in HLSLINCLUDE in front"""
    inc=re.search(r'HLSLINCLUDE(.*?)ENDHLSL',text,re.S); body=None
    for m in re.finditer(r'Name\s+"([^"]+)".*?HLSLPROGRAM(.*?)ENDHLSL',text,re.S):
        if m.group(1)==name: body=m.group(2)
    if body is None: raise SystemExit('no pass '+name)
    src=(inc.group(1) if inc else '')+body; v=re.search(r'#pragma\s+vertex\s+(\w+)',body).group(1); f=re.search(r'#pragma\s+fragment\s+(\w+)',body).group(1)
    return re.sub(r'#pragma .*','',src.replace('#include_with_pragmas','#include')),v,f
def run(*a):
    r=subprocess.run(a,capture_output=True,text=True)
    if r.returncode: raise SystemExit(' '.join(a[:2])+' says:\n'+(r.stdout+r.stderr)[-3000:])
    return r.stdout
def make(shader,name,out,defines=()):
    if os.environ.get('HALF'): defines=(*defines,*(f'half{n} min16float{n}' for n in('','2','3','4')))
    src,v,f=part(open(shader).read(),name); folder=os.path.dirname(os.path.abspath(shader)); info={}
    with tempfile.TemporaryDirectory() as T:
        for stage,entry in(('vert',v),('frag',f)):
            p=f'{T}/a.{stage}.hlsl'; open(p,'w').write(''.join(f'#define {d}\n' for d in defines)+src)
            run('glslangValidator','-D','-V','-S',stage,'-e',entry,'--auto-map-bindings','--auto-map-locations','--hlsl-offsets','-I'+folder,'-I'+folder.split('/Assets/')[0],'-I'+HERE+'/stub','-o',f'{T}/a.spv',p)
            run('spirv-opt','-O',f'{T}/a.spv','-o',f'{T}/b.spv')
            r=json.loads(run('spirv-cross',f'{T}/b.spv','--reflect')); ren=[]
            for x in r.get('outputs' if stage=='vert' else 'inputs',[]): ren+=['--rename-interface-variable','out' if stage=='vert' else 'in',str(x['location']),'v%d'%x['location']]
            if stage=='vert':
                for x in r.get('inputs',[]): ren+=['--rename-interface-variable','in',str(x['location']),'a%d'%x['location']]; info.setdefault('attributes',{})[x['name']]=x['location']
            g=run('spirv-cross',f'{T}/b.spv','--es','--version','300','--flatten-ubo','--combined-samplers-inherit-bindings',*(['--force-temporary'] if os.environ.get('HALF') and stage=='frag' else []),*ren)
            g=re.sub(r'#if defined\(GL_AMD_gpu_shader_half_float\).*?#endif\n','',g,flags=re.S).replace('float16_t','float')        # browsers have no such type
            open(f'{out}.{stage}','w').write(g)
            for u in r.get('ubos',[]): info.setdefault('ubo',{})[u['name']]={m['name']:dict(offset=m['offset'],type=m['type']) for m in r['types'][u['type']]['members']}
            info.setdefault('names',{})[stage]=re.findall(r'uniform (?:highp |mediump |lowp )?(\w+) (\w+)',g)
    json.dump(info,open(out+'.json','w'),indent=1); return info
if __name__=='__main__':
    i=make(*sys.argv[1:4]); print(json.dumps(i['names']),i.get('attributes'))
