"""Pillars, door panels and sun visors of the Legenda 2 for every car: std(C, colours)"""
import cars
FIELD=dict(field=[(.10,-.165,.05),(.17,-.105,.05),(.93,-.100,.03),(.93,-.335,.03),(.62,-.375,.06),(.25,-.335,.08),(.13,-.235,.06)],arm=[(.27,-.235,.04),(.45,-.225,.05),(.80,-.262,.03),(.835,-.325,.04),(.74,-.352,.05),(.36,-.325,.05)],
 field2=[(.09,-.105,.03),(.66,-.105,.04),(.60,-.27,.05),(.20,-.29,.05)],arm2=[(.24,-.235,.02),(.55,-.225,.03),(.52,-.32,.05),(.28,-.335,.05)],pocket=[(.10,-.385,.03),(.24,-.40,.05),(.88,-.475,.03),(.88,-.56,.02),(.10,-.56,.02)])
def std(C,cell=27,cloth=32,arm=27,**kw):
    C['trim']=True;C['card']=dict(len=.97,cell=cell,cloth=cloth,armcell=arm,rise=(.026,.058),**{**FIELD,'open':(.185,-.165),'open2':(.155,-.165),**kw});C['liner']=lambda m,n:30;return C
def wrap(name,**kw):
    f=cars.CARS[name]
    def g(sh): return std(f(sh),**kw)
    cars.CARS[name]=g
wrap('cobalt',cell=28,cloth=35,arm=28);wrap('gentra',cell=29,cloth=32,arm=29,wood=[(.015,-.215,.02),(.015,-.118,.02),(.40,-.118,.05),(.60,-.150,.05),(.42,-.205,.05)]);wrap('lacetti',cell=29,cloth=32,arm=29,wood=[(.015,-.215,.02),(.015,-.118,.02),(.40,-.118,.05),(.60,-.150,.05),(.42,-.205,.05)]);wrap('onix',cell=27,cloth=29,arm=27);wrap('spark',cell=28,cloth=32,arm=27);wrap('nexia3',cell=38,cloth=29,arm=38);wrap('damas',cell=28,cloth=35,arm=28,winder=True)
wrap('tico',cell=28,cloth=32,arm=28,simple=True,stripes='seat_t',field=[(.03,-.020,.01),(.94,-.020,.02),(.94,-.235,.02),(.40,-.215,.06),(.06,-.075,.03)],field2=[(.03,-.020,.01),(.62,-.020,.02),(.60,-.225,.02),(.03,-.235,.02)],
    open=(.42,-.115),open2=(.12,-.115),wind=(.27,-.265),wind2=(.17,-.285),bar=(.50,.76,-.290),bar2=(.30,.52,-.285),grooves=(-.385,-.415))
wrap('tesla',cell=27,cloth=31,arm=41)
wrap('k5',cell=27,cloth=41,arm=41)
def opts(name,**kw):
    """settings that are the same whatever the make of the inside"""
    f=cars.CARS[name]
    def g(sh):
        C=f(sh)
        for k,v in kw.items(): C[k]=v
        return C
    cars.CARS[name]=g
