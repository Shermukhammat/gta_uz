import sys; sys.path.insert(0,'/tmp/eng')
from conv import one,P
I='500193 610771 540398 540399 504866 616811 521857 567341 538212'.split()
if __name__=='__main__':
    with P(4) as p:
        for i,s in p.map(one,[f'/tmp/eng/big/{i}.flac' for i in I]): print(s)
