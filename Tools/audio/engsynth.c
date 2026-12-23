// Small gas-dynamics engine sound model. One call renders one seamless loop at constant rpm and load.
// Each cylinder is integrated (piston volume, combustion, valve flow); exhaust and intake pulses travel through
// 1-D waveguide pipes with a collector, catalyst, muffler and tail pipe; block knock, valve clicks and belts are added.
// gcc -O3 -march=native -ffast-math -shared -fPIC -o libeng.so engsynth.c -lm
#include <math.h>
#include <stdlib.h>
#include <string.h>
#define PI 3.14159265358979323846
#define MAXC 6
#define MAXD 8192

typedef struct { double b[MAXD]; int n, i; double frac; } Delay;
static void d_init(Delay *d, double len){ memset(d,0,sizeof *d); if(len<2)len=2; if(len>MAXD-4)len=MAXD-4; d->n=(int)len; d->frac=len-d->n; }
static inline double d_read(const Delay *d){ int a=d->i-d->n; if(a<0)a+=MAXD; int b=a-1; if(b<0)b+=MAXD; return d->b[a]*(1-d->frac)+d->b[b]*d->frac; }
static inline void d_write(Delay *d,double x){ d->i++; if(d->i>=MAXD)d->i=0; d->b[d->i]=x; }
typedef struct { double z; double a; } LP;               // one pole low pass
static inline double lp(LP *f,double x){ f->z+=f->a*(x-f->z); return f->z; }
static double lpa(double fc,double fs){ return 1-exp(-2*PI*fc/fs); }
typedef struct { double b0,b1,b2,a1,a2,x1,x2,y1,y2; } BQ;
static inline double bq(BQ *f,double x){ double y=f->b0*x+f->b1*f->x1+f->b2*f->x2-f->a1*f->y1-f->a2*f->y2; f->x2=f->x1; f->x1=x; f->y2=f->y1; f->y1=y; return y; }
static BQ bp(double f,double q,double fs){ BQ r; memset(&r,0,sizeof r); double w=2*PI*f/fs,al=sin(w)/(2*q),a0=1+al; r.b0=al/a0; r.b2=-al/a0; r.a1=-2*cos(w)/a0; r.a2=(1-al)/a0; return r; }

typedef struct {
  double fs, rpm, load;          // load 0..1 = throttle opening
  int ncyl, valves;              // valves in total
  double fire[MAXC];             // firing angle of each cylinder, degrees of 720
  double cyl_l, cr;              // litres per cylinder, compression ratio
  double runner[MAXC];           // m
  double pipe1, pipe2, muff, tail;   // m
  double muff_area, muff_damp;   // chamber / pipe area, 0..1 loss per pass
  double tail_lp;                // Hz
  double intake_len, airbox_f, airbox_q;
  double g_exh, g_int, g_mech, g_click, g_flow, g_belt;   // mix
  double diesel;                 // 0..1 combustion knock sharpness
  double vary, uneven;           // cycle to cycle, cylinder to cylinder
  int seed, cycles;              // engine cycles in the loop
} Eng;

static unsigned rs; static double rnd(void){ rs^=rs<<13; rs^=rs>>17; rs^=rs<<5; return (rs/4294967296.0)*2-1; }

float *dbg_p=0,*dbg_q=0,*dbg_e=0; void eng_dbg(float*p,float*q,float*e){dbg_p=p;dbg_q=q;dbg_e=e;}
int eng_len(const Eng *e){ return (int)floor(e->cycles*2*60.0/e->rpm*e->fs+0.5); }

// out: exhaust, intake, mech stems, each n samples
int eng_render(const Eng *e, float *exh, float *itk, float *mec){
  int n=eng_len(e); double fs=e->fs, dth=720.0*e->cycles/n;       // exact number of cycles in n samples
  int nc=e->ncyl; rs=e->seed*2654435761u+12345u;
  double *amp=malloc(sizeof(double)*nc*e->cycles), *ign=malloc(sizeof(double)*nc*e->cycles), cylg[MAXC];
  for(int c=0;c<nc;c++) cylg[c]=1+e->uneven*rnd();
  for(int k=0;k<e->cycles;k++) for(int c=0;c<nc;c++){ double bad=(e->load<0.12)?1.8:1.0; amp[k*nc+c]=cylg[c]*(1+e->vary*bad*rnd()); ign[k*nc+c]=3.0*rnd()*bad*0.6; }
  float *noise=malloc(sizeof(float)*n), *noise2=malloc(sizeof(float)*n);
  for(int i=0;i<n;i++){ noise[i]=rnd(); noise2[i]=rnd(); }
  // geometry and gas
  double Vd=e->cyl_l, Vc=Vd/(e->cr-1), lam=0.29;
  double pman=0.26+0.74*pow(e->load,0.65); if(e->diesel>0.5) pman=1.0;
  double heat=(e->diesel>0.5? 7.0*(0.12+0.88*e->load) : 46.0*pman*(e->load<0.02?0.35:1.0));   // bar of pressure rise at constant volume
  if(e->load<0.02 && e->rpm>1300 && e->diesel<0.5) heat*=0.10;     // overrun: fuel cut
  double c_hot=590, c_mid=500, c_cold=430;
  static Delay rf[MAXC], rb[MAXC], p1f,p1b,p2f,p2b,mf,mb,tf,tb,inf_,inb;
  LP rl[MAXC], rl2[MAXC];
  for(int c=0;c<nc;c++){ d_init(&rf[c],e->runner[c]/c_hot*fs); d_init(&rb[c],e->runner[c]/c_hot*fs); rl[c].z=0; rl[c].a=lpa(5200,fs); rl2[c]=rl[c]; }
  d_init(&p1f,e->pipe1/c_mid*fs); d_init(&p1b,e->pipe1/c_mid*fs);
  d_init(&p2f,e->pipe2/c_mid*fs); d_init(&p2b,e->pipe2/c_mid*fs);
  d_init(&mf,e->muff/c_cold*fs); d_init(&mb,e->muff/c_cold*fs);
  d_init(&tf,e->tail/c_cold*fs); d_init(&tb,e->tail/c_cold*fs);
  d_init(&inf_,e->intake_len/345*fs); d_init(&inb,e->intake_len/345*fs);
  LP l1={0,lpa(3800,fs)},l1b=l1,l2={0,lpa(3000,fs)},l2b=l2,lm={0,lpa(1500,fs)},lmb=lm,lt={0,lpa(e->tail_lp,fs)},lcat={0,lpa(2600,fs)},lcat2=lcat,li={0,lpa(2600,fs)};
  double pc[MAXC], Vp[MAXC], burnp[MAXC]; for(int c=0;c<nc;c++){ pc[c]=pman; Vp[c]=Vc+Vd*0.5; burnp[c]=0; }
  BQ blk[5]={bp(310,3.0,fs),bp(620,4,fs),bp(1150,5,fs),bp(1900,6,fs),bp(3100,6,fs)};
  double blkg[5]={1.0,0.8,0.55,0.4,0.25};
  BQ clk[3]={bp(2300,2.2,fs),bp(3900,2.6,fs),bp(6100,2.4,fs)};
  BQ abx=bp(e->airbox_f,e->airbox_q,fs), abx2=bp(e->airbox_f*2.35,e->airbox_q*1.2,fs);
  LP flowlp={0,lpa(900,fs)}, dcx={0,lpa(18,fs)}, dci={0,lpa(18,fs)};
  double prev_u=0, prev_ui=0, beltp=0, dt=1/fs;
  double muA=e->muff_area, kr=(1-muA)/(1+muA);            // reflection going from pipe into chamber
  double sum_rA=0.55;                                      // runner area relative to main pipe
  int warm=2;                                              // full loop periods before recording
  for(int pass=0;pass<=warm;pass++) for(int i=0;i<n;i++){
    double th=i*dth; int k=(int)(th/720); if(k>=e->cycles)k=e->cycles-1; double a=th-720*k;
    double coll=0, cin[MAXC], knock=0, click=0, qtot=0, qin=0;
    for(int c=0;c<nc;c++){
      double ph=a-e->fire[c]; int kk=k; if(ph<-360){ph+=720; kk=(k+e->cycles-1)%e->cycles;} else if(ph>=360){ph-=720; kk=(k+1)%e->cycles;}
      // ph: -360..360, firing TDC at 0. compression -180..0, power 0..180, exhaust 180..360, intake -360..-180
      double A=amp[kk*nc+c], r=ph*PI/180;
      double x=(1-cos(r))*0.5+lam*0.25*(1-cos(2*r))*0.5, V=Vc+Vd*x, dV=V-Vp[c]; Vp[c]=V;
      pc[c]*=1-1.32*dV/V;                                   // adiabatic change
      double s0=(e->diesel>0.5?-4:-14)+ign[kk*nc+c], dur=(e->diesel>0.5?26:52), bf=(ph-s0)/dur; // burn
      double xb=bf<=0?0:(bf>=1?1:1-exp(-5*pow(bf,e->diesel>0.5?1.7:2.6)));
      double dx=xb-burnp[c]; if(dx<0||ph<-90)dx=0; burnp[c]=(ph<-90)?0:xb;
      double rise=dx*heat*A*(Vc*1.25)/V*(e->cr/9.5); pc[c]+=rise; knock+=rise*(e->diesel>0.5?1.5:0.5);
      // exhaust valve: opens 135 after TDC, closes 372 (= -348)
      double ea=ph; if(ea<-330)ea+=720; double lift=0; if(ea>128&&ea<375) lift=sin(PI*(ea-128)/247); lift*=lift;
      double back=d_read(&rb[c]); back=lp(&rl2[c],back);
      double pport=1.0+back*2, q=0;
      if(lift>0){ double dp=pc[c]-pport, s=dp>0?1:-1; double m=sqrt(fabs(dp)*(dp>0?pc[c]:pport)); if(dp>0&&pport/pc[c]<0.53) m=pc[c]*0.72; q=s*lift*m; double out=q*0.017*(88200/fs)*(0.5/Vd)*Vd/V*0.5; pc[c]-=out*1.32*pc[c]*0.9; if(pc[c]<0.2)pc[c]=0.2; }
      double src=q*0.115; qtot+=fabs(q); if(dbg_p&&c==0&&pass==warm){dbg_p[i]=pc[c];dbg_q[i]=q;dbg_e[i]=back;}
      d_write(&rf[c], src+back*(1-0.45*lift));              // closed valve reflects fully
      cin[c]=lp(&rl[c],d_read(&rf[c])); coll+=cin[c]*sum_rA;
      // intake valve: opens -372, closes -130
      double ia=ph; if(ia>330)ia-=720; double il=0; if(ia>-372&&ia<-130) il=sin(PI*(ia+372)/242); il*=il;
      if(il>0){ double dp=pman-pc[c]; double qi=il*(dp>0?1:-1)*sqrt(fabs(dp)); pc[c]+=qi*0.028*(88200/fs)*0.5/V; qin+=qi; }
      // valve closing clicks
      double cl[2]={-348+3,-130}; for(int v=0;v<2;v++){ double d=ph-cl[v]; if(d>=0&&d<dth) click+=(0.8+0.4*rnd()*0)*A; }
    }
    // collector: runners + main pipe
    double pb=lp(&l1b,d_read(&p1b)); double Y=nc*sum_rA+1; double pj=2*(coll+pb)/Y;
    for(int c=0;c<nc;c++) d_write(&rb[c],(pj-cin[c])*0.93);
    d_write(&p1f,(pj-pb));
    // catalyst: lossy pass
    double f1=lp(&l1,d_read(&p1f)), b2=lp(&l2b,d_read(&p2b));
    d_write(&p2f,lp(&lcat,f1)*0.80+0.06*b2); d_write(&p1b,lp(&lcat2,b2)*0.80+0.06*f1);
    // muffler chamber between pipe2 and tail
    double f2=lp(&l2,d_read(&p2f)), mbk=lp(&lmb,d_read(&mb))*(1-e->muff_damp);
    d_write(&p2b,kr*f2+(1-kr)*mbk*0.98); d_write(&mf,(1+kr)*f2-kr*mbk);
    double mfw=lp(&lm,d_read(&mf))*(1-e->muff_damp), tbk=d_read(&tb);
    double k2=-kr; d_write(&mb,k2*mfw+(1-k2)*tbk*0.98); d_write(&tf,(1+k2)*mfw-k2*tbk);
    double tfw=d_read(&tf), refl=-0.88*lp(&lt,tfw); d_write(&tb,refl);
    double u=tfw-refl; double rad=(u-prev_u); prev_u=u;      // flow at the open end, radiated = its derivative
    double dc=lp(&dcx,u);
    double fl=lp(&flowlp,qtot); double hiss=noise[i]*fl*fl*0.0009*e->g_flow;
    double ex=(rad*9.0+ (u-dc)*0.55 + hiss);
    // intake pipe
    double ib=d_read(&inb); d_write(&inf_,-qin*0.05*(0.25+0.75*e->load)+ib*0.72); double io=lp(&li,d_read(&inf_)); d_write(&inb,-io*0.80);
    double iu=io*1.8, id=iu-lp(&dci,iu); double in=bq(&abx,id)*3.2+bq(&abx2,id)*1.6+id*0.35+ (iu-prev_ui)*2.0; prev_ui=iu; in+=noise2[i]*fabs(qin)*0.010*(0.2+e->load);
    // block and top end
    double m=0; double kx=knock*(0.9+0.1*noise[i]); for(int b=0;b<5;b++) m+=bq(&blk[b],kx)*blkg[b];
    double ck=0; double cx=click*0.5; for(int b=0;b<3;b++) ck+=bq(&clk[b],cx);
    beltp+=2*PI*(e->rpm/60*2.63)*dt; double belt=(sin(beltp*11)*0.5+sin(beltp*22)*0.2)*0;   // off: does not loop
    if(pass==warm){ exh[i]=ex*e->g_exh; itk[i]=in*e->g_int; mec[i]=(m*0.35*e->g_mech+ck*1.6*e->g_click+belt*e->g_belt); }
  }
  free(amp); free(ign); free(noise); free(noise2); return n;
}
