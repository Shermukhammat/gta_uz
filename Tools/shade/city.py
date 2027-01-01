"""Takes the city out of its Unity files for city.js: ground, houses, trees, lamps, far meshes and their pictures.
   python3 city.py <Assets folder> <out folder> [folder with extra vertex data]        (needs UnityPy, numpy, Pillow)"""
import json,os,re,struct,sys,numpy as np
from PIL import Image
KIND={0:('f',4),1:('e',2),2:('u',1),3:('n',1)}                       # Unity's vertex formats: float, half, 8 bit 0..1, 8 bit -1..1
def text(p,n):
    """A kit mesh as the game has it: text with the corners as hexadecimal numbers, and the sheets of its parts from the source file."""
    t=open(p).read(); f=lambda k:bytes.fromhex(t[t.index(k)+len(k):t.index('\n',t.index(k))].strip()); r=np.frombuffer(f('_typelessdata: '),'u1').reshape(-1,28); wide='<u4' if 'm_IndexFormat: 1' in t else '<u2'; ib=f('m_IndexBuffer: ')
    sub=[np.frombuffer(ib,wide,int(c),int(a)) for a,c in re.findall(r'firstByte: (\d+)\n\s+indexCount: (\d+)',t[t.index('m_SubMeshes:'):t.index('m_Shapes:')])]
    return r[:,:12].copy().view('<f4'),r[:,12:16].copy().view('i1'),r[:,20:28].copy().view('<f4'),r[:,16:20],[(None,s) for s in sub]
def main(A,out,extra=None):
    import UnityPy
    os.makedirs(out,exist_ok=True); blob=[]; size=0; meshes={}
    def put(raw):
        nonlocal size
        raw=raw+b'\0'*(-len(raw)%4); at=size; blob.append(raw); size+=len(raw); return at
    guid={}
    for d,_,fs in os.walk(A):
        for f in fs:
            if f.endswith('.asset.meta') or f.endswith('.mat.meta'):
                t=open(d+'/'+f).read(); guid[t.split('guid: ')[1][:32]]=os.path.relpath(d+'/'+f[:-5],A)
    big={}; keep=[]                                                             # UnityPy crashes when its files are thrown away too early
    for f in('Ground','Far'):
        keep.append(UnityPy.load(f'{A}/World/Meshes/{f}.asset'))
        for o in keep[-1].objects:
            if o.type.name!='Mesh': continue
            t=o.read_typetree(); v=t['m_VertexData']; at={}; name=['position','normal','tangent','color','uv','uv1','uv2','uv3']; st=0
            for i,c in enumerate(v['m_Channels'][:8]):
                if c['dimension']&15: k,w=KIND[c['format']]; at[name[i]]=[c['dimension']&15,k,c['offset']]; st=max(st,c['offset']+w*(c['dimension']&15))
            raw=bytes(v['m_DataSize']); ib=bytes(t['m_IndexBuffer']); w=2 if t['m_IndexFormat']==0 else 4
            big[f'World/Meshes/{f}.asset',o.path_id]=t['m_Name']; meshes[t['m_Name']]=dict(v=put(raw),count=v['m_VertexCount'],stride=len(raw)//v['m_VertexCount'],at=at,i=put(ib),wide=w,sub=[[s['firstByte'],s['indexCount']] for s in t['m_SubMeshes']])
    keep.append(UnityPy.load(A+'/Data/City/City.asset')); city=next(o for o in keep[-1].objects if o.type.name=='MonoBehaviour'); d=city.read_typetree(); ext=[]
    for x in city.assets_file.externals: g=x.guid; ext.append(guid.get(''.join('%x%x'%(b&15,b>>4) for b in bytes(g)),'?'))
    ref=lambda q:ext[q['m_FileID']-1] if q['m_FileID'] else None; mat=lambda q:os.path.basename(ref(q)).split('.')[0]; models=[]
    def near(q):
        n=os.path.basename(ref(q)).split('.')[0]
        if n not in meshes:
            if '_LOD' not in n: return None                                  # lenses of traffic lights
            P,N,U,C,S=text(f'{A}/Kit/Meshes/{n}.asset',n); W=np.zeros((len(P),4),'u1')
            if extra and os.path.exists(f'{extra}/{n}.bin'): W=np.fromfile(f'{extra}/{n}.bin','u1').reshape(-1,4)
            q=np.zeros(len(P),dtype=[('p','<f4',3),('n','i1',4),('u','<f4',2),('c','u1',4),('w','u1',4)]); q['p']=P; q['n']=N; q['u']=U; q['c']=C; q['w']=W; sub=[]; I=[]; k=0
            for _,t in S: sub.append([k*4,len(t)]); I.append(t); k+=len(t)
            meshes[n]=dict(v=put(q.tobytes()),count=len(P),stride=32,at=dict(position=[3,'f',0],normal=[4,'n',12],uv=[2,'f',16],color=[4,'u',24],uv1=[4,'u',28]),i=put(np.concatenate(I).astype('<u4').tobytes()),wide=4,sub=sub)
        return n
    far=lambda q:big[ref(q),q['m_PathID']]
    for m in d['models']: models.append(dict(name=m['name'],centre=[m['centre'][a] for a in 'xyz'],radius=m['radius'],end=m['end'],shadow=m['shadow'],leaves=m['leaves'],levels=[dict(until=l['until'],parts=[[near(p['mesh']),p['subMesh'],mat(p['material'])] for p in l['parts'] if near(p['mesh'])]) for l in m['levels']]))
    copies=[[c['model'],*(round(c['pos'][a],3) for a in 'xyz'),round(c['yaw'],2),round(c['scale'],4)] for c in d['copies']]
    v2=lambda q:[q['x'],q['y']]; parts=lambda L:[[far(p['mesh']),p['subMesh'],mat(p['material'])] for p in L]
    chunks=[dict(min=v2(c['min']),max=v2(c['max']),slot=c['slot'],ground=c['ground'],houses=c['houses'],first=c['first'],count=c['count'],tall=c['tall']) for c in d['chunks']]
    sectors=[dict(min=v2(s['min']),max=v2(s['max']),ground=far(s['ground']) if s['ground']['m_FileID'] else None,houses=parts(s['houses']),trees=parts(s['trees']),chunks=s['chunks']) for s in d['sectors']]
    regions=[dict(min=v2(r['min']),max=v2(r['max']),parts=parts(r['parts']),sectors=r['sectors']) for r in d['regions']]
    if 'Fields' in meshes: sectors.append(dict(min=[-1024,-1024],max=[1024,1024],fields=1,ground='Fields',houses=[],trees=[],chunks=[]))
    open(out+'/pack.bin','wb').write(b''.join(blob)); json.dump(dict(meshes=meshes,models=models,copies=copies,chunks=chunks,sectors=sectors,regions=regions),open(out+'/pack.json','w'))
    T=A+'/World/Textures/'; g=Image.open(T+'Ground.png').convert('RGBA'); g.resize((2048,1536),Image.LANCZOS).save(out+'/Ground.png',compress_level=1)
    for n in('WorldMap','Clouds','Range'): Image.open(T+n+'.png').convert('RGBA').save(f'{out}/{n}.png',compress_level=1)
    for n in('homes','modern','civic','props','green','far'):
        for s in 'AN': i=Image.open(f'{A}/Kit/Textures/Kit_{n}_{s}.png').convert('RGBA'); i.save(f'{out}/Kit_{n}_{s}.png',compress_level=1)
    if os.path.exists(f'{A}/Kit/Textures/Kit_far_I.png'): Image.open(f'{A}/Kit/Textures/Kit_far_I.png').convert('RGBA').save(out+'/Ids.png',compress_level=1)
    print('meshes',len(meshes),'models',len(models),'copies',len(copies),'bytes',size); sys.stdout.flush(); os._exit(0)
if __name__=='__main__': main(*sys.argv[1:4])
