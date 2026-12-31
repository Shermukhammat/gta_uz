"""which insides get side walls and a shelf behind the back seat (cars.shell); imported last"""
import cars,std
for n,e in dict(cobalt=-1.80,gentra=-1.92,lacetti=-1.92,onix=-1.83,k5=-2.0,tesla=-1.92,tico=-1.50,matiz=-1.42,nexia3=-1.78,spark=-1.52).items():
    if n in cars.CARS: std.opts(n,shell=True,shellend=e,**(dict(covermax=.014) if n in('nexia3','spark') else {}))
    else: print('closed: no',n)
std.opts('damas',shell=True,shellwalls=-1.45)
for n,z in dict(nexia3=-.90).items():                       # its body has a wall of its own right behind the seat
    f=cars.CARS[n]
    def g(sh,f=f,z=z): C=f(sh);r=C['rear'];C['rear']=(r[0],z,*r[2:]);C['shellz']=-1.33;return C
    cars.CARS[n]=g
