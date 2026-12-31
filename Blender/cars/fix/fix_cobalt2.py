"""Cobalt: clear head lamps and wheels with covers after photos of the real car"""
from relamp import *
ID='cobalt';O,J,X=start(ID,'/mnt/project-files/cars/fixed/cobalt')
from collections import Counter
P=U(X[0]);c=P.mean(1);s=np.array(swatch(X[2]));k=(c[:,2]>1.45)&(np.abs(c[:,0])>.40)&(c[:,1]>.58)&(c[:,1]<.90);print(Counter(s[k].tolist()),{a:(P[k&(s==a)].reshape(-1,3).min(0).round(2).tolist(),P[k&(s==a)].reshape(-1,3).max(0).round(2).tolist()) for a in set(s[k])-{'paint'}})
if len(sys.argv)>1:
    paste('fixed',ID,(8,700),headpic(((.60,.60,.33),(.33,.46,.22)),(.13,.36,.13),192,128))
    for sd in(-1,1):
        t=lambda c,s,cd:(c[:,2]>1.50)&(c[:,0]*sd>.43)&(c[:,1]>.55)&(c[:,1]<.90)&(cd!=10)&np.isin(s,['reflector','lens','gloss','lampdark','amber','under','plastic','pic','satin','chrome'])
        X=head(X,hole(X,t,(.62*sd,.71,1.80),(-.55*sd,-.30,-.78),w=.42,h=.30),(8,700),(192,128))
for q in('FL','FR','RL','RR'): fit(O,J,q,.3185,.195,.205,.722+.012,n=8,twin=0,w0=.052,w1=.064,hub=.072,dish=.008)
finish(ID,O,J,X)
