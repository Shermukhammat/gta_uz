# env8.py <out.jpg> <id>:<t0>:<t1>[:fmax] ... : loudness in steps of 5 ms (line) over the picture of the sound, with a time scale
import sys; sys.path.insert(0,'/tmp/eng/v8')
from trk import *
rows=[]
for a in sys.argv[2:]:
    q=a.split(':'); x=get(q[0]); t0,t1=float(q[1]),float(q[2]); fm=float(q[3]) if len(q)>3 else 900; x=x[int(t0*SR):int(t1*SR)]; N=int(.05*SR); W=1700; hop=max(1,(len(x)-N)//W); n=min(W,(len(x)-N)//hop); w=np.hanning(N); S=np.array([np.abs(np.fft.rfft(x[k*hop:k*hop+N]*w,4*N)) for k in range(n)]).T; f=np.fft.rfftfreq(4*N,1/SR); S=20*np.log10(S[f<fm]+1e-7); S-=np.percentile(S,99.6)
    im=Image.fromarray((cm.magma(np.clip((S+55)/55,0,1))[::-1,:,:3]*255).astype('u1')).resize((W,300)); d=ImageDraw.Draw(im); m=int(.005*SR); e=np.sqrt(np.array([np.mean(x[i:i+m]**2) for i in range(0,len(x)-m,m)])); e=20*np.log10(e/e.max()+1e-5); p=[(i*m/len(x)*W,300-(max(v,-50)+50)/50*290) for i,v in enumerate(e)]; d.line(p,fill=(90,255,120))
    for k in range(18): t=t0+(t1-t0)*k/17; d.line((k*100,290,k*100,300),fill=(255,255,255)); d.text((k*100+2,286),f'{t:.2f}',fill=(255,255,255))
    d.text((4,2),a,fill=(255,255,255)); rows.append(im)
o=Image.new('RGB',(1700,304*len(rows)))
for k,im in enumerate(rows): o.paste(im,(0,304*k))
o.save(sys.argv[1],quality=86)
