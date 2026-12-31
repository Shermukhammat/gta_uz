/* 4 bits per sample: a fixed predictor for each piece (its tone hardly changes) and a step that follows the loudness.
   The noise is pushed under the tone of the engine. The reader is Game/Assets/Scripts/Audio/EngineFile.cs. */
#include <math.h>
static const int STEP[89]={7,8,9,10,11,12,13,14,16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,1552,1707,1878,2066,2272,2499,2749,3024,3327,3660,4026,4428,4871,5358,5894,6484,7132,7845,8630,9493,10442,11487,12635,13899,15289,16818,18500,20350,22385,24623,27086,29794,32767};
static const int MOVE[8]={-1,-1,-1,-1,2,4,6,8};
void encode(const short*x,int n,const float*a,int p,double shape,int idx,unsigned char*code,short*out){
  double e[32]={0},w[32]; double g=shape; for(int k=0;k<p;k++){w[k]=a[k]*g; g*=shape;}
  for(int i=0;i<n;i++){
    float pred=0; for(int k=0;k<p;k++) if(i-1-k>=0) pred+=a[k]*out[i-1-k];
    double t=x[i]; for(int k=0;k<p;k++) t+=w[k]*e[k];
    double d=t-pred,s=STEP[idx],m=fabs(d)*4/s; int c=(int)m; if(c>7)c=7;
    float q=(2*c+1)*STEP[idx]*0.125f; float y=pred+(d<0?-q:q); int o=(int)floorf(y+0.5f); if(o>32767)o=32767; if(o<-32768)o=-32768;
    out[i]=o; code[i]=c|(d<0?8:0);
    for(int k=p-1;k>0;k--)e[k]=e[k-1]; e[0]=o-x[i];
    if(e[0]>4000)e[0]=4000; if(e[0]<-4000)e[0]=-4000;
    idx+=MOVE[c]; if(idx<0)idx=0; if(idx>88)idx=88;
  }
}
