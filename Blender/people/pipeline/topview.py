import sys,numpy as np
from PIL import Image,ImageDraw
L=[];X=[];F=[]
for line in open(sys.argv[1]):
    p=line.split()
    if p[0]=='L': L.append((int(p[1]),np.array(p[2:],float).reshape(-1,2)))
    elif p[0]=='X': X.append(np.array(p[1:],float))
    elif p[0]=='T': F.append((float(p[1]),[int(v) for v in p[2:]],[],[]))
    elif p[0]=='C': F[-1][2].append([float(v) for v in p[1:]])
    elif p[0]=='P': F[-1][3].append([float(v) for v in p[1:]])
times=[float(t) for t in sys.argv[3].split(',')]; box=[float(v) for v in sys.argv[4].split(',')]; S=float(sys.argv[5])
x0,z0,x1,z1=box; W=int((x1-x0)*S);H=int((z1-z0)*S)
def P(x,z): return ((x-x0)*S,(z1-z)*S)
ims=[]
for t in times:
    f=min(F,key=lambda f:abs(f[0]-t)); im=Image.new('RGB',(W,H),(96,120,84)); d=ImageDraw.Draw(im)
    for c,p in L:
        d.line([P(*q) for q in p],fill=(70,72,76),width=int(4.2*S),joint='curve')
    for c,p in L:
        d.line([P(*q) for q in p],fill=(100,100,104) if not c else (84,86,96),width=1)
    for x in X: d.line([P(x[0],x[1]),P(x[2],x[3])],fill=(215,215,215),width=int(3*S))
    cen=[(-70,70),(70,70),(70,-70),(-70,-70)]; arm=[(0,1),(1,0),(0,-1),(-1,0)]; col=[(220,40,40),(240,200,40),(60,220,80)]
    for j in range(4):
        for a in range(4):
            q=P(cen[j][0]+arm[a][0]*15-arm[a][1]*(-1)*-4,cen[j][1]+arm[a][1]*15-arm[a][0]*4) ; r=1.3*S; d.ellipse([q[0]-r,q[1]-r,q[0]+r,q[1]+r],fill=col[f[1][j*4+a]])
    for c in f[2]:
        i,x,z,dx,dz,nose,tail,hw,v,acc,why,turn=c; rx,rz=dz,-dx
        pts=[P(x+dx*l+rx*w,z+dz*l+rz*w) for l,w in ((nose,-hw),(nose,hw),(-tail,hw),(-tail,-hw))]
        base=(240,240,240) if tail<6 else (120,200,140)
        d.polygon(pts,fill=base,outline=(20,20,20)); 
        d.line([P(x+dx*nose+rx*hw,z+dz*nose+rz*hw),P(x+dx*nose-rx*hw,z+dz*nose-rz*hw)],fill=(255,255,120),width=2)
        if acc<-0.5 or v<0.1: d.line([P(x-dx*tail+rx*hw,z-dz*tail+rz*hw),P(x-dx*tail-rx*hw,z-dz*tail-rz*hw)],fill=(255,30,30),width=3)
        if turn: 
            q=P(x+dx*nose+rx*hw*turn,z+dz*nose+rz*hw*turn); d.ellipse([q[0]-3,q[1]-3,q[0]+3,q[1]+3],fill=(255,150,0))
    for p in f[3]:
        q=P(p[1],p[2]); r=max(2,.35*S); st=int(p[6]); d.ellipse([q[0]-r,q[1]-r,q[0]+r,q[1]+r],fill=[(255,120,200),(255,220,0),(0,220,255),(180,120,255),(255,0,0),(120,0,0),(120,0,0)][st])
    d.text((6,4),f't={f[0]:.1f}',fill=(255,255,255)); ims.append(im)
n=len(ims);c=int(sys.argv[6]) if len(sys.argv)>6 else 2; r=(n+c-1)//c; out=Image.new('RGB',(W*c,H*r))
for i,im in enumerate(ims): out.paste(im,((i%c)*W,(i//c)*H))
out.save(sys.argv[2],quality=88)
