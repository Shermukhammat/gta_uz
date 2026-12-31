import sys,pickle; sys.path.insert(0,'/tmp/eng/t')
from bank import *
W='/tmp/eng/w/'
S=dict(cum=('610771',6,[(5.4,760),(20,760),(40,760),(62.5,760)],.05),
 hdi=('500193',4,[(3.7,915),(10.6,915),(10.85,1450),(11.05,1880),(11.25,1500),(11.5,1110),(11.8,1700),(12.03,2190),(12.35,1820),(12.55,1840),(12.8,1890),(13.0,1500),(13.15,1180),(13.6,1120),(14.5,1010),(16.35,935)],.14),
 pull=('504866',6,[(8.15,1050),(8.6,1290),(9,1380),(9.5,1420),(10.3,1450),(11,1430),(11.5,1530),(11.9,1580),(12.5,1560),(13.35,1560)],.07))
def one(k):
    i,c,h,sp=S[k]; x,n,ph,r,s=src(W+i+'.wav',c,h,span=sp); m,_=marks(n,ph); return k,(np.asarray(x[:int(n[-1])+SR//2]),n,ph),(i,int(r.min()),int(r.max()),round(s,2),len(m)-1),r
if __name__=='__main__':
    from concurrent.futures import ProcessPoolExecutor as P
    D={}
    with P(3) as p:
        for k,d,t,r in p.map(one,S): D[k]=d; print(k,*t,np.round(r[::max(1,len(r)//24)]).astype(int).tolist())
    pickle.dump(D,open('/tmp/eng/t/busrec.pkl','wb'))
