import sys; sys.path.insert(0,'/tmp/eng/t')
from bank import *
import glob,re
f=np.fft.rfftfreq
def aw(f): f2=np.maximum(f,1)**2; return 12194**2*f2*f2/((f2+20.6**2)*np.sqrt((f2+107.7**2)*(f2+737.9**2))*(f2+12194**2))*1.2589
def lv(x,sr):
    X=np.fft.rfft(x*np.hanning(len(x)))*np.sqrt(8/3); F=f(len(x),1/sr); p=np.abs(X)**2*2/len(x)**2; a=aw(F); h=1/np.sqrt(1+(420/np.maximum(F,1))**6)
    return [round(10*np.log10((p*w).sum()+1e-20),1) for w in (1,a*a,a*a*h*h)]
if __name__=='__main__':
    A='/home/user/gta_uz/Game/Assets/Audio/'
    for s in ('i4_small','i3_tiny','ev'):
        for p in sorted(glob.glob(A+f'Engine/{s}_o*_*.wav'),key=lambda q:(q.split('_')[-2],int(q.split('_')[-1][:-4]))):
            x,r=sf.read(p); print(p.split('/')[-1],'rms, A, A on a phone speaker',lv(x,r))
    for s in ('city','ambient','roll_asphalt','wind','skid','horn_car'):
        for p in sorted(glob.glob(A+f'**/{s}*.wav',recursive=True))[:4]: x,r=sf.read(p); x=x if x.ndim==1 else x.mean(1); print(p.split('/')[-1],lv(x,r))
