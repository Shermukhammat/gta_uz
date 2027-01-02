"""Guns, bullets, siren and shop sounds. Calculated from noise bursts, resonators and a small city echo. Output: out/sfx."""
src=open('sfx.py').read(); exec(src[:src.index('# ---- tyres and road')])
from scipy.signal import fftconvolve
def echo(seed,s=1.3,lo=2200,near=.03):                 # open street: few early reflections, then a dark tail
    r=np.random.default_rng(seed); n=T(s); t=np.arange(n)/SR; h=r.standard_normal(n)*np.exp(-t/(s*.20))*np.clip(t/near,0,1); h=lp(h,lo); h/=np.sqrt((h**2).sum())
    for k in range(7): a=T(r.uniform(.018,.19)); h[a:a+3]+=r.uniform(.06,.22)*np.exp(-a/SR/.12)*r.choice([-1,1])
    return h
def shot(seed,crack,boom,body,tail,click=.25,s=1.5):
    """crack = (level, decay ms, low cut), boom = (level, Hz, decay ms), body = (level, centre Hz, decay ms), tail = echo level"""
    global R; R=np.random.default_rng(seed); n=T(s); t=np.arange(n)/SR; w=R.standard_normal(n)
    c=hp(w,crack[2])*np.exp(-t/(crack[1]/1000))*crack[0]; c[:T(.0006)]+=np.linspace(1.6,-1.2,T(.0006))*crack[0]
    f=boom[1]*(1+1.6*np.exp(-t/.012)); b=np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-t/(boom[2]/1000))*boom[0]
    m=bp(R.standard_normal(n),body[1]*.45,body[1]*2.1)/.35*np.exp(-t/(body[2]/1000))*body[0]
    dry=np.tanh((c+b+m)*1.5); k=T(.10); y=dry+fftconvolve(dry,echo(seed+9))[:n]*tail
    put(y,modes(T(.05),[2300,3650,5200],[.006,.004,.003],[1,.6,.4]),.045,click*.12); return y*np.interp(t,[0,s-.25,s],[1,.35,0])
for i in (1,2,3):
    save(f'gun_pistol_{i}',shot(10+i,(1.0,9,900),(.75,105,38),(.8,850,24),.55),pk=.92); save(f'gun_smg_{i}',shot(20+i,(.9,6,1200),(.5,125,24),(.7,1050,16),.40,s=1.0),pk=.85)
    save(f'gun_rifle_{i}',shot(30+i,(1.3,12,700),(1.0,82,52),(1.0,620,34),.75,s=1.8),pk=.95); save(f'gun_shotgun_{i}',shot(40+i,(1.1,14,450),(1.35,58,88),(1.1,380,55),.80,s=1.9),pk=.95)
def clack(f,d=.010,g=1.0,s=.12):
    k=T(s); return g*(modes(k,[f,f*1.58,f*2.7,f*3.9],[d,d*.7,d*.5,d*.3],[1,.8,.5,.3])+.9*bp(R.standard_normal(k),900,7000)*env(k,.0003,d*.6))
def seq(*ev,s=1.0):
    y=np.zeros(T(s)); [put(y,x,at) for at,x in ev]; return y
R=np.random.default_rng(77)
save('gun_empty',seq((.0,clack(2100,.005,.8)),s=.1),pk=.35)
slide=lambda f0,f1,s:bp(noise(s),f0,f1)*np.hanning(T(s))
save('gun_reload_pistol',seq((.05,clack(1500,.008,.7)),(.06,slide(1800,5200,.14)*.25),(.62,clack(900,.014,1.0)),(.98,slide(1500,4500,.10)*.35),(1.06,clack(1750,.010,1.0)),s=1.3),pk=.5)
save('gun_reload_rifle',seq((.05,clack(1100,.012,.8)),(.10,slide(1200,4200,.18)*.25),(.85,clack(720,.018,1.1)),(1.35,slide(1100,3800,.14)*.4),(1.50,clack(1300,.013,1.1)),s=1.8),pk=.55)
save('gun_shell',seq((.0,slide(1500,4200,.09)*.3),(.10,clack(820,.013,1.0)),s=.3),pk=.45)
save('gun_pump',seq((.0,slide(700,3200,.12)*.6),(.10,clack(680,.016,1.0)),(.24,slide(700,3200,.12)*.6),(.34,clack(860,.016,1.1)),s=.6),pk=.6)
for i in (1,2,3):
    k=T(.35); save(f'hit_hard_{i}',lp(modes(k,[R.uniform(1500,2600),R.uniform(3000,4400)],[.010,.006],[.5,.4])+1.6*bp(R.standard_normal(k),600,7000)*env(k,.0003,.012)+.35*bp(R.standard_normal(k),1500,6000)*env(k,.02,.07),8000),pk=.55)
    k=T(.5); f=R.uniform(620,980); save(f'hit_metal_{i}',modes(k,[f,f*1.83,f*2.71,f*4.1,f*5.3],[.11,.075,.05,.03,.02],[.7,1,.7,.5,.3])+1.4*bp(R.standard_normal(k),900,8000)*env(k,.0002,.008),pk=.6)
    k=T(.25); save(f'hit_soft_{i}',lp(modes(k,[95,140,210],[.028,.02,.014],[1,.7,.4])+.7*bp(R.standard_normal(k),200,1400)*env(k,.001,.018),2600),pk=.6)
for i in (1,2):
    k=T(.32); t=np.arange(k)/SR; f=np.interp(t,[0,.12,.32],[2600,1900,900])*R.uniform(.9,1.1); save(f'bullet_by_{i}',(np.sin(2*np.pi*np.cumsum(f)/SR)*.25+bp(R.standard_normal(k),900,6000)*.9)*np.exp(-((t-.09)/.05)**2),pk=.45)
def siren(kind,s):
    n=T(s); t=np.arange(n)/SR; x=(t/s)%1
    f=620+780*(np.interp(x,[0,.42,1],[0,1,0])**.85) if kind=='wail' else 680+760*np.interp((t*3.2)%1,[0,.62,1],[0,1,0])
    ph=2*np.pi*np.cumsum(f*(n and 1))/SR; ph*=(round(ph[-1]/(2*np.pi))*2*np.pi)/ph[-1]        # whole turns: seamless loop
    y=np.tanh(2.2*(np.sin(ph)+.35*np.sin(2*ph)+.18*np.sin(3*ph))); return bp(np.concatenate([y,y,y]),420,3600)[n:2*n]
save('siren_wail',siren('wail',4.6),pk=.6); save('siren_yelp',siren('yelp',2.5),pk=.6)
save('cash',seq((.0,clack(3100,.05,.5,.4)),(.07,clack(4150,.09,.7,.6)),(.10,slide(2500,7000,.2)*.15),s=.8),pk=.45)
k=T(1.0); t=np.arange(k)/SR; save('wanted',sum(np.sin(2*np.pi*f*t)*np.exp(-np.clip(t-a,0,9)/.16)*(t>=a)*g for f,a,g in ((392,0,.8),(311,.16,1),(196,.16,.8),(98,.16,.7))),pk=.55)
import glob; print(sorted(os.path.basename(f) for f in glob.glob(OUT+'/*.wav') if any(k in f for k in ('gun_','hit_','siren','bullet','cash','wanted'))))
# ---- the gun of a fighter: seven blasts in a fifth of a second run together into one growl, two takes
if 'jet' in __import__('sys').argv:
    for i in (1,2):
        R=np.random.default_rng(90+i); y=np.zeros(T(.62))
        for k in range(7): put(y,shot(200+10*i+k,(.8,7,900),(1.2,64,30),(.9,430,20),.22,s=.34),max(0,k*.0286+R.uniform(-.0015,.0015)),R.uniform(.85,1.))
        save(f'jet_gun_{i}',np.tanh(y*.8)*np.interp(np.arange(len(y))/SR,[0,.004,.24,.62],[0,1,.9,0]),pk=.9)
