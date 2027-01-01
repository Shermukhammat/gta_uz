# hear.py <out.jpg> <name>:<cyl> ... : what is heard during a short drive: picture 0 to 3000 Hz, loudness dB(A) (green), engine speed (blue), and numbers
import sys; sys.path.insert(0,'/tmp/eng/t')
import numpy as np, soundfile as sf
from PIL import Image,ImageDraw
from matplotlib import cm
from scipy.signal import firwin2,fftconvolve
def aw(f): f2=np.maximum(f,1e-3)**2; return 12194**2*f2*f2/((f2+20.6**2)*np.sqrt((f2+107.7**2)*(f2+737.9**2))*(f2+12194**2))*1.2589
rows=[]
for a in sys.argv[2:]:
    k,cyl=a.split(':'); cyl=int(cyl); x,sr=sf.read(f'/tmp/eng/v8/r/{k}.wav'); c=np.genfromtxt(f'/tmp/eng/v8/r/{k}.csv',delimiter=',',names=True); g=np.r_[0,np.geomspace(20,sr/2,90)]; h=firwin2(2049,g/g[-1],np.r_[0,aw(g[1:])]); y=fftconvolve(x,h,'same'); from scipy.signal import butter,sosfilt; yp=sosfilt(butter(2,450,'high',fs=sr,output='sos'),y)
    W=1800; N=2048; hop=(len(x)-N)//W; S=np.array([np.abs(np.fft.rfft(x[i*hop:i*hop+N]*np.hanning(N),4*N)) for i in range(W)]).T; f=np.fft.rfftfreq(4*N,1/sr); S=20*np.log10(S[f<3000]+1e-6); S-=np.percentile(S,99.7); im=Image.fromarray((cm.magma(np.clip((S+60)/60,0,1))[::-1,:,:3]*255).astype('u1')).resize((W,420)); d=ImageDraw.Draw(im)
    m=int(.05*sr); e=np.array([20*np.log10(np.sqrt(np.mean(y[i:i+m]**2))+1e-6) for i in range(0,len(y)-m,m)]); ep=np.array([20*np.log10(np.sqrt(np.mean(yp[i:i+m]**2))+1e-6) for i in range(0,len(y)-m,m)]); T=np.arange(len(e))*.05+.025; D=len(x)/sr
    d.line([(t/D*W,420-(max(v,-60)+60)/60*410) for t,v in zip(T,e)],fill=(90,255,120),width=2); d.line([(t/D*W,420-r*cyl/120/3000*420) for t,r in zip(c['t'],c['rpm'])],fill=(90,170,255)); d.text((4,2),f'{k}: 0 to 3000 Hz, green = dB(A) from -60 to 0, blue = firing',fill=(255,255,255))
    r=np.interp(T,c['t'],c['rpm']); l=np.interp(T,c['t'],c['load']); kmh=np.interp(T,c['t'],c['kmh']); on=np.interp(T,c['t'],c['on'])
    def q(z): return '%.1f/%.1f'%(np.mean(e[z]),np.mean(ep[z])) if z.any() else '-'
    gas=(l>.8)&(on>.5); print(k,'idle',q((T>1.5)&(T<2.05)),'gas <2000',q(gas&(r<2000)),'2-3000',q(gas&(r>2000)&(r<3000)),'3-4500',q(gas&(r>3000)&(r<4500)),'4500+',q(gas&(r>4500)),'foot off',q((l<.1)&(on>.5)&(T>8.3)&(T<9.1)),'peak %.2f'%abs(x).max(),'top rpm %.0f'%c['rpm'].max(),'km/h %.0f'%c['kmh'].max()); rows.append(im)
o=Image.new('RGB',(1800,424*len(rows)))
for i,im in enumerate(rows): o.paste(im,(0,424*i))
o.save(sys.argv[1],quality=86)
