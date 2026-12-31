import ctypes as C, numpy as np, os, subprocess
HERE=os.path.dirname(os.path.abspath(__file__)); LIB=os.path.join(HERE,'libeng.so')      # made from engsynth.c when it is not there yet
if not os.path.exists(LIB): subprocess.run(['gcc','-O3','-march=native','-ffast-math','-shared','-fPIC','-o',LIB,os.path.join(HERE,'engsynth.c'),'-lm'],check=True)
MAXC=6
class Eng(C.Structure):
    _fields_=[('fs',C.c_double),('rpm',C.c_double),('load',C.c_double),('ncyl',C.c_int),('valves',C.c_int),('fire',C.c_double*MAXC),
      ('cyl_l',C.c_double),('cr',C.c_double),('runner',C.c_double*MAXC),('pipe1',C.c_double),('pipe2',C.c_double),('muff',C.c_double),('tail',C.c_double),
      ('muff_area',C.c_double),('muff_damp',C.c_double),('tail_lp',C.c_double),('intake_len',C.c_double),('airbox_f',C.c_double),('airbox_q',C.c_double),
      ('g_exh',C.c_double),('g_int',C.c_double),('g_mech',C.c_double),('g_click',C.c_double),('g_flow',C.c_double),('g_belt',C.c_double),
      ('diesel',C.c_double),('vary',C.c_double),('uneven',C.c_double),('seed',C.c_int),('cycles',C.c_int)]
lib=C.CDLL(LIB); lib.eng_len.argtypes=[C.POINTER(Eng)]; lib.eng_len.restype=C.c_int
F=np.ctypeslib.ndpointer(np.float32,flags='C'); lib.eng_render.argtypes=[C.POINTER(Eng),F,F,F]; lib.eng_render.restype=C.c_int
FS=88200
BASE=dict(ncyl=4,valves=8,fire=[0,180,540,360],cyl_l=0.375,cr=9.2,runner=[0.36,0.31,0.33,0.39],pipe1=1.25,pipe2=1.7,muff=0.42,tail=0.55,
  muff_area=9.0,muff_damp=0.30,tail_lp=1700,intake_len=0.62,airbox_f=165,airbox_q=2.2,g_exh=1.0,g_int=0.5,g_mech=0.06,g_click=0.05,g_flow=1.0,g_belt=0,
  diesel=0,vary=0.075,uneven=0.06,seed=7)
ENG={
 'i4_small':dict(BASE),   # Nexia, Cobalt: 1.5-1.6 four
 'i4_light':dict(BASE,cyl_l=0.31,cr=10.0,runner=[0.30,0.27,0.28,0.32],pipe1=1.05,pipe2=1.5,muff=0.36,muff_damp=0.38,tail_lp=2000,airbox_f=205,g_click=0.045,uneven=0.04,seed=11),
 'i3_tiny':dict(BASE,ncyl=3,fire=[0,240,480,0],cyl_l=0.265,cr=9.3,runner=[0.27,0.23,0.28,0],pipe1=0.9,pipe2=1.2,muff=0.30,tail=0.35,muff_area=7,muff_damp=0.22,tail_lp=2200,airbox_f=190,g_int=0.6,g_click=0.07,g_mech=0.08,uneven=0.10,vary=0.07,seed=23),
 'i3_turbo':dict(BASE,ncyl=3,fire=[0,240,480,0],cyl_l=0.40,cr=10.0,runner=[0.14,0.12,0.14,0],pipe1=1.5,pipe2=1.8,muff=0.50,muff_area=11,muff_damp=0.45,tail_lp=1300,airbox_f=140,g_int=0.45,g_click=0.03,g_mech=0.05,uneven=0.04,vary=0.03,seed=31),
 'i4_lada':dict(BASE,cyl_l=0.363,cr=8.5,runner=[0.28,0.40,0.42,0.30],pipe1=1.1,pipe2=1.4,muff=0.34,tail=0.7,muff_area=6,muff_damp=0.18,tail_lp=2300,airbox_f=150,g_int=0.75,g_click=0.12,g_mech=0.10,uneven=0.13,vary=0.09,seed=41),
 'i4_big':dict(BASE,cyl_l=0.60,cr=10.4,runner=[0.40,0.37,0.38,0.42],pipe1=1.55,pipe2=2.1,muff=0.56,tail=0.60,muff_area=12,muff_damp=0.46,tail_lp=1350,airbox_f=130,g_int=0.55,g_click=0.03,g_mech=0.04,uneven=0.03,vary=0.04,seed=61),      # 2.4 four of a big sedan
 'i4_turbo':dict(BASE,cyl_l=0.50,cr=9.5,runner=[0.12,0.11,0.11,0.12],pipe1=1.7,pipe2=2.0,muff=0.50,tail=0.55,muff_area=9.5,muff_damp=0.30,tail_lp=1600,airbox_f=120,g_exh=1.15,g_int=0.45,g_click=0.03,g_mech=0.04,g_flow=1.2,uneven=0.035,vary=0.035,seed=67),      # 2.0 turbo
 'bus':dict(BASE,cyl_l=1.3,cr=17.0,diesel=1,runner=[0.45,0.40,0.42,0.48],pipe1=2.2,pipe2=2.4,muff=0.9,tail=1.0,muff_area=12,muff_damp=0.35,tail_lp=1200,airbox_f=95,g_int=0.4,g_mech=0.30,g_click=0.05,uneven=0.07,vary=0.05,seed=53),
}
def render(name,rpm,load,seconds=2.2,**over):
    p=dict(ENG[name]); p.update(over)
    e=Eng(); e.fs=FS; e.rpm=rpm; e.load=load
    for k,v in p.items():
        if isinstance(v,(list,tuple)):
            a=getattr(e,k)
            for i,x in enumerate(v[:MAXC]): a[i]=x
        else: setattr(e,k,v)
    e.cycles=max(6,int(round(seconds*rpm/120)))
    n=lib.eng_len(C.byref(e)); a=[np.zeros(n,np.float32) for _ in range(3)]
    lib.eng_render(C.byref(e),*a)
    return a
