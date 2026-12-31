"""Spark after photos of the real car: clear head lamps, red tail lamps with two round lights, silver wheels"""
from relamp import *
ID='spark';O,J,X=start(ID,'/tmp/cars/head')
from collections import Counter
P=U(X[0]);c=P.mean(1);s=np.array(swatch(X[2]))
for nm,k in(('rear',(c[:,2]<-1.30)&(np.abs(c[:,0])>.46)&(c[:,1]>.76)&(c[:,1]<1.12)),('front',(c[:,2]>1.30)&(np.abs(c[:,0])>.42)&(c[:,1]>.58)&(c[:,1]<.93))): print(nm,Counter(s[k].tolist()))
paste('fixed',ID,(8,700),headpic(((.56,.64,.25),(.34,.40,.17)),(.19,.19,.12),192,128))
pics=dict(shell=plain(224,112,(172,10,16)),top=bowls(96,96,((.5,.5,.36),),(224,22,28)),low=bowls(96,96,((.5,.5,.42),),(226,228,230)),am=bowls(96,48,((.5,.5,.4),),(236,190,120)))
tiles=dict(shell=((280,700),(224,112)),top=((520,700),(96,96)),low=((632,700),(96,96)),am=((744,700),(96,48)))
for k,q in pics.items(): paste('fixed',ID,tiles[k][0],q.out())
for sd in(-1,1):
    t=lambda c,s,cd:(c[:,2]<-1.30)&(c[:,2]>-1.60)&(c[:,0]*sd>.455)&(c[:,1]>.77)&(c[:,1]<1.105)&(np.isin(s,['red','amber','reflector','lens','pic'])|np.isin(s,['plastic','gloss','lampdark','chrome'])&((c[:,1]<.98)|(np.abs(c[:,0])>.535)))
    h=hole(X,t,(.56*sd,.94,-1.44),(-.55*sd,-.05,.83));L=h[1];w=[dict(poly=circle(L,.52,.31,.066),r=.004,rim='red',frame=.004,split=(.33,),cells=[dict(pic='top',code=3,z=.022,curve=.012,wall='red'),dict(pic='am',code=7,z=.022,curve=.012)]),dict(poly=circle(L,.66,.74,.044),r=.004,rim='chrome',frame=.004,cells=[dict(pic='low',code=6,z=.022,curve=.012)])];X=tail(X,h,pics,tiles,w,ID)
    t=lambda c,s,cd:(c[:,2]>1.30)&(c[:,0]*sd>.42)&(c[:,1]>.585)&(c[:,1]<.93)&np.isin(s,['reflector','lens','chrome','satin','gloss','lampdark','amber','under','plastic','pic'])
    X=head(X,hole(X,t,(.57*sd,.75,1.58),(-.55*sd,-.42,-.72),w=.42,h=.30),(8,700),(192,128))
for q in('FL','FR','RL','RR'): fit(O,J,q,.2852,.163,.185,.7075,n=7,twin=0,w0=.050,w1=.046,hub=.055,dish=.014,nuts=4)
finish(ID,O,J,X)
