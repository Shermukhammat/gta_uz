"""The rules of Editor/City/Core/NetworkCheck.cs, without Unity"""
import collections,numpy as np,math
def run(lanes,js,start=None):
    bad=collections.defaultdict(list)
    def b(k,x): bad[k].append(x)
    into=collections.Counter(); L=lambda p:float(np.linalg.norm(np.diff(p,axis=0),axis=1).sum())
    for l in lanes:
        p=l['p']
        if len(p)<2 or L(p)<1: b('short',(l['id'],l['street'],round(L(p),2))); continue
        if not l['next']: b('ends nowhere',(l['id'],l['street'],p[-1].round()))
        for n in l['next']:
            into[n]+=1; q=lanes[n]['p']
            if np.linalg.norm(p[-1]-q[0])>.05: b('gap',(l['id'],n,round(float(np.linalg.norm(p[-1]-q[0])),1)))
            u=p[-1]-p[-2]; v=q[1]-q[0]; d=u@v/np.linalg.norm(u)/np.linalg.norm(v)
            if d<.94: b('kink',(l['id'],n,l['street'],round(math.degrees(math.acos(max(-1,d)))),q[0].round()))
        d=np.diff(p,axis=0); n=np.linalg.norm(d,axis=1)
        if n.max()>10.5: b('far points',l['id'])
        u=d/n[:,None]; c=(u[1:]*u[:-1]).sum(1)
        if len(c) and c.min()<.85: b('sharp',(l['id'],l['street'],p[c.argmin()+1].round(),l['turn'],l['junction']>=0))
    for l in lanes:
        if not into[l['id']] and l['left']<0 and l['right']<0: b('never reached',(l['id'],l['street'],l['p'][0].round()))
    s=start if start is not None else 0; seen={s}; todo=[s]
    while todo:
        l=lanes[todo.pop()]
        for k in l['next']+[l['left'],l['right']]:
            if k>=0 and k not in seen: seen.add(k); todo.append(k)
    bad['lost']=[(l['id'],l['street'],l['p'][0].round()) for l in lanes if l['id'] not in seen]
    return bad
