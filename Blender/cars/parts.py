"""Tells every triangle of a car which part it belongs to, so that bumpers, hood, boot, doors, mirrors and windows can come off in a crash,
and builds what is behind them (radiator, engine, boot floor).
   python3 parts.py <Assets> <id> [<id> ...]      changes Cars/Models/<id>.fbx, <id>_cabin.fbx (colour A = part) and <id>.json (parts)
Run it after doors.py, strip.py and detail.py, before far.py. The borders follow the gaps of the model (a flood from known places that hardly gets
over a gap); CUTS adds gaps where a model has none. Part numbers are those of CarPart in Scripts/Core/CarParts.cs."""
import bpy,sys,os,json,math,collections,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra,connected_components
from scipy.spatial import cKDTree
from scipy import ndimage
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from doors import U,read,write,join
import fbx
from PIL import Image
REST,FRONT,BACK,HOOD,BOOT,DOORL,DOORR,MIRL,MIRR,WINF,WINB,WINL,WINR,WINDR,INNER,ALWAYS=range(16); COVER=16      # COVER: old sheets of the model behind the grille, only drawn while nothing is gone
NAMES=['rest','bumperF','bumperR','hood','boot','doorL','doorR','mirrorL','mirrorR','windF','windB','windL','windR','windDR','inner','always']
def back(P): return np.stack([-P[...,0],-P[...,2],P[...,1]],-1)
def tree(P): return BVHTree.FromPolygons([tuple(p) for p in P.reshape(-1,3)],[(3*k,3*k+1,3*k+2) for k in range(len(P))])
# heights on the rear face: in the boot lid, in the bumper; extra places: (part, 'side'|'rear'|'front'|'top', a, b): side y,z  rear/front x,y  top x,z (both sides of the car)
CAR=dict(
 nexia2=dict(boot=(.72,.85,.95),back=(.34,.45,.58)),
 nexia1=dict(boot=(.72,.85,.95),back=(.34,.45,.54),whole=[(REST,(-.80,.53,-2.29),(.80,1.05,-1.95)),(REST,(.77,.52,-1.99),(.82,.67,-1.70)),(REST,(-.82,.52,-1.99),(-.77,.67,-1.70)),(REST,(-.50,.25,-2.34),(-.40,.32,-2.0)),(BOOT,(-.66,.60,-2.32),(.66,1.065,-1.60))],fine=True),      # its new back is made of loose sheets: lid, grey panel, grip, badge and letters are the boot, the quarters and the band under the lamps stay
 gentra=dict(boot=(.66,.8,.95),back=(.36,.45,.52),more=[(BACK,'side',.45,-2.0),(BACK,'side',.55,-1.95),(REST,'side',.72,-1.75)]),
 lacetti=dict(boot=(.66,.8,.95),back=(.36,.45,.52),more=[(BACK,'side',.45,-2.0),(BACK,'side',.55,-1.95),(REST,'side',.72,-1.75)]),
 spark=dict(lines=True,trust=True,ahead=.12,panel=.999,boot=(.74,.84,.95),back=(.3,.40,.48),front=(.24,.42,.66),hoodx=(0,.3,.5),sheets=[(HOOD,.349,1.011,1.277),(BOOT,-.078,.812,-1.594)],
  more=[(BOOT,'top',x,-1.36) for x in(0,.2,.4)]+[(BOOT,'side',y,z) for y,z in((1.36,-1.34),(1.25,-1.34),(1.17,-1.345))]+[(REST,'top',x,-1.20) for x in(0,.3,.5)]+[(HOOD,'top',x,z) for x,z in((.64,1.18),(.62,1.28),(.60,1.40),(.45,1.58))]+[(FRONT,'front',x,y) for x,y in((.15,.66),(.3,.68),(.5,.55))]
   +[(REST,'side',y,z) for y,z in((.90,-1.45),(.80,-1.47),(.70,-1.40),(.95,-1.38),(1.05,-1.33),(.62,-1.36),(1.25,-1.27),(.74,1.42),(.66,1.37),(.80,1.30),(.90,1.15))]+[(BACK,'side',y,z) for y,z in((.76,-1.53),(.68,-1.49),(.58,-1.43),(.45,-1.52),(.36,-1.58))]+[(FRONT,'side',y,z) for y,z in((.62,1.48),(.5,1.5),(.27,1.56),(.62,1.58))],
  zones=[(FRONT,(.50,.26,1.50),(.82,.50,1.95),(REST,)),(BOOT,(0,.93,-1.66),(.61,1.46,-1.25),(REST,COVER),False,True),(REST,(.40,.72,-1.72),(.80,1.14,-1.30),(BOOT,BACK,COVER),True,True),(REST,(.40,.56,1.05),(.82,1.02,1.90),(HOOD,FRONT,COVER),True,True)]),
 tracker=dict(boot=(.80,.9,1.02),back=(.35,.5,.62),more=[(BACK,'side',.86,-1.86),(BACK,'side',.6,-1.85),(BACK,'side',.75,-1.75),(BACK,'rear',.73,.85),(BACK,'rear',.6,.6),(REST,'side',1.0,-1.55)]),
 equinox=dict(boot=(.72,.85,1.05),back=(.35,.5,.6),more=[(BACK,'side',.75,-1.85),(BACK,'side',.6,-1.9),(BACK,'side',.84,-1.98),(REST,'side',.95,-1.6)],zones=[(FRONT,(.6,.4,1.8),(1,.665,9),(REST,),True)]),
 nexia3=dict(boot=(.70,.8,.98),back=(.3,.42,.55),more=[(BACK,'side',.5,-1.95),(BACK,'side',.6,-1.95),(REST,'side',.85,-1.6)]),
 damas=dict(boot=(.62,.80,.95,1.08),back=(.40,.47),front=(.40,.47,.66),hood=False,zones=[(REST,(0,1.3,0),(.53,3,3),(DOORR,)),(REST,(0,0,-9),(9,9,9),(FRONT,BACK,BOOT)),(FRONT,(0,.30,1.495),(1,.715,9),(REST,)),(BACK,(0,.30,-9),(1,.527,-1.52),(REST,)),(BACK,(.56,.30,-9),(1,.668,-1.485),(REST,)),(BOOT,(0,.525,-9),(.552,1.80,-1.38),(REST,)),(BOOT,(0,1.03,-9),(.606,1.80,-1.38),(REST,)),(FRONT,(0,.38,1.495),(1,.70,9),(REST,),True),(BACK,(0,.38,-9),(1,.52,-1.5),(REST,),True)],more=[(FRONT,'side',.55,1.40),(FRONT,'side',.45,1.32),(FRONT,'side',.66,1.35),(REST,'front',.0,1.0),(REST,'front',.3,1.05),(REST,'front',.2,.8),(REST,'side',.6,-.9),(REST,'side',.64,1.15),(REST,'side',.9,1.45),(BACK,'rear',.62,.60),(BACK,'side',.60,-1.72),(BACK,'side',.45,-1.72),(BOOT,'rear',.45,1.12),(BOOT,'rear',.52,.68),(REST,'side',.9,-1.6),(REST,'side',1.3,-1.6)]),
 cobalt=dict(lines=True,trust=True,panel=.999,boot=(.68,.8,.95),back=(.3,.45,.56),hoodx=(0,),sheets=[(HOOD,-.222,.922,1.662),(HOOD,.544,.885,1.836),(BOOT,-.261,1.081,-2.003),(BOOT,-.257,.977,-2.112)],
  more=[(FRONT,'front',x,y) for x,y in((.15,.835),(.3,.83),(.47,.80),(.5,.5))]+[(FRONT,'side',y,z) for y,z in((.60,1.68),(.62,1.75),(.5,1.75),(.60,1.85),(.28,1.75))]+[(REST,'side',y,z) for y,z in((.80,1.45),(.88,1.50),(.75,1.58),(.72,1.68),(.66,1.60))]
   +[(REST,'side',y,z) for y,z in((1.06,-1.85),(.95,-1.80),(.80,-1.85),(.74,-1.80),(.70,-1.62),(1.0,-1.55))]+[(BACK,'side',y,z) for y,z in((.68,-1.85),(.62,-1.70),(.5,-1.75),(.30,-1.80),(.60,-2.05))],
  zones=[(REST,(.47,.56,1.45),(.90,.935,2.10),(HOOD,FRONT,COVER),True,True),(REST,(.545,.70,-2.15),(.86,1.03,-1.82),(BOOT,BACK,COVER),True,True)]),
 onix=dict(boot=(.74,.85,1.0),back=(.35,.5,.6)),
 tico=dict(lines=True,boot=(.60,.68,.80),back=(.27,.35,.44),front=(.27,.35,.43),more=[(BOOT,'rear',.522,1.069),(BOOT,'rear',.539,.99),(BOOT,'rear',.546,.95),(BOOT,'rear',.515,1.108),(BOOT,'rear',.555,.901),(REST,'rear',.569,1.051),(REST,'rear',.586,.973),(REST,'rear',.554,1.109),(REST,'rear',.601,.914),(REST,'rear',.59,.86)],zones=[(REST,(.44,.62,1.5),(.66,.80,1.95),(FRONT,),False,True)]),
 matiz=dict(lines=True,boot=(.62,.74,.88),back=(.28,.38,.50),front=(.28,.38,.52),more=[(REST,'side',.60,1.30),(REST,'side',.59,1.44),(FRONT,'side',.51,1.42),(FRONT,'side',.52,1.50),(FRONT,'side',.45,1.45)],whole=[(REST,(-.70,.58,1.10),(-.36,.92,1.64)),(REST,(.36,.58,1.10),(.70,.92,1.64))],zones=[(FRONT,(.36,.54,1.50),(.466,.646,9),(REST,),True),(BACK,(.60,0,-1.72),(.80,.50,-1.42),(REST,)),(BACK,(.38,0,-1.72),(.80,.40,-1.434),(REST,)),(REST,(.38,.60,1.10),(.70,.92,1.64),(COVER,FRONT,HOOD),False,True),(REST,(.60,.5405,1.33),(.80,.60,1.46),(FRONT,)),(REST,(.60,.5475,1.455),(.80,.60,1.545),(FRONT,)),(FRONT,(.60,.45,1.45),(.80,.5405,1.56),(REST,)),(REST,(0,.88,.55),(.66,1.08,.98),(HOOD,COVER),False,True)]),
 k5=dict(boot=(.74,.85,.97),back=(.3,.45,.56),arch=.07,whole=[(BOOT,(-.66,.60,-2.6),(.66,1.04,-2.33))],zones=[(COVER,(0,1.05,-2.26),(.70,1.079,-1.93),(REST,))]),      # chrome under the lid
 tesla=dict(electric=True,boot=(.72,.80,.95),back=(.3,.42,.55),hoodx=(0,.3,.38),roof=(.27,-.62),more=[(REST,'top',.57,-1.62),(REST,'top',.57,-1.2),(REST,'top',.66,-1.75),(REST,'top',.62,1.85),(REST,'top',.76,1.3)],whole=[(REST,(-.75,.88,-2.07),(.75,1.46,1.30))]),      # one glass from the hood to the boot: roof = where the windscreen ends and the rear window begins
 yuanup=dict(electric=True,lines=True,trust=True,ahead=0,panel=.999,boot=(.78,.88),back=(.30,.42,.55),front=(.27,.42,.58),hoodx=(0,.3,.5),sheets=[(HOOD,.620,.930,1.822),(BOOT,.1,1.535,-1.60),(BOOT,.1,1.15,-1.90)],
  more=[(FRONT,'side',y,z) for y,z in((.75,1.68),(.72,1.65),(.65,1.72),(.60,1.74))]+[(REST,'side',y,z) for y,z in((.85,1.62),(.80,1.57))],
  zones=[(BOOT,(0,1.46,-1.95),(.60,1.66,-1.457),(REST,BACK,COVER)),(BOOT,(0,1.40,-1.95),(.62,1.46,-1.55),(REST,BACK,COVER)),(BOOT,(0,1.35,-1.95),(.64,1.40,-1.60),(REST,BACK,COVER)),(BOOT,(0,1.30,-1.95),(.65,1.35,-1.64),(REST,BACK,COVER)),(BOOT,(0,1.19,-1.95),(.64,1.30,-1.70),(REST,BACK,COVER)),(BOOT,(0,1.145,-1.95),(.665,1.21,-1.69),(REST,BACK,COVER)),
   (BOOT,(0,.96,-2.2),(.692,1.11,-1.80),(REST,BACK,COVER),True,True),(REST,(.692,.96,-2.1),(1,1.11,-1.6),(BACK,BOOT,COVER),True,True)]),
 chazor=dict(electric=True,lines=True,trust=True,ahead=.05,panel=.999,boot=(.72,.80,.86),back=(.30,.45,.60),front=(.25,.42,.60),hoodx=(0,.3,.55),sheets=[(HOOD,.069,.962,1.648),(HOOD,.065,.892,2.071),(BOOT,-.529,.770,-2.339),(BOOT,.062,1.018,-2.396),(DOORR,.888,.497,.124),(REST,.891,.576,-.201),(REST,.880,.785,1.528)],
  more=[(REST,'side',y,z) for y,z in((.80,1.52),(.76,1.58),(.74,1.50),(.90,1.2),(.95,1.0),(.80,-1.62),(.75,-1.56),(.95,-1.75),(.97,-1.9),(1.0,-2.05),(1.02,-2.15))]+[(FRONT,'side',y,z) for y,z in((.66,1.70),(.60,1.75),(.35,1.75),(.70,1.72),(.62,1.64))]+[(BACK,'side',y,z) for y,z in((.64,-1.66),(.50,-1.75),(.40,-1.8),(.74,-1.75),(.82,-1.85),(.75,-2.0),(.60,-2.2))]
   +[(BOOT,'top',x,z) for x,z in((0,-2.2),(.3,-2.2),(.5,-2.15),(.62,-2.1),(0,-2.35))]+[(REST,'top',x,z) for x,z in((.70,-2.0),(.69,-2.15),(.70,-1.9),(.80,-1.8))],
  zones=[(BOOT,(0,.86,-2.5),(.652,1.06,-2.20),(REST,BACK,COVER),True,True),(REST,(.652,.84,-2.4),(1,.99,-1.80),(BOOT,BACK,COVER),True,True),(REST,(.45,.66,1.45),(.90,.87,2.30),(HOOD,FRONT,COVER),True,True),(REST,(.50,1.05,0),(.85,1.50,.80),(DOORR,),False,False,True),(BOOT,(.50,.93,-2.5),(.652,1.06,-2.05),(REST,COVER),False,False,True),(REST,(.85,.67,-1.84),(.93,.92,-1.52),(BOOT,))]),
 han=dict(electric=True,lines=True,trust=True,ahead=0,panel=.999,boot=(.70,.80,.86),back=(.32,.45,.58),front=(.26,.40,.56),hoodx=(0,.3,.6),sheets=[(BOOT,.080,.704,-2.528),(BOOT,.061,1.094,-2.325),(HOOD,.262,.715,2.256),(DOORR,.951,.638,.057),(REST,.960,.611,-.729),(REST,.925,.772,1.519),(FRONT,-.924,.499,1.881)],slice=[((.56,.80,-2.62),(.76,1.03,-2.22),(.655,0,0),(1,0,0))],
  more=[(REST,'side',y,z) for y,z in((.78,1.71),(.80,1.74),(.85,-1.80),(.75,-1.80),(.90,-1.9),(.95,-1.95),(1.0,-2.0),(1.02,-2.2),(.80,-1.90))]+[(FRONT,'side',y,z) for y,z in((.70,1.76),(.62,1.78),(.5,1.82),(.35,1.85),(.66,1.85))]+[(BACK,'side',y,z) for y,z in((.58,-1.82),(.64,-1.95),(.75,-2.0),(.80,-2.05),(.75,-2.2),(.60,-1.9),(.88,-2.05),(.5,-1.95))]
   +[(HOOD,'top',x,z) for x,z in((0,1.2),(.5,1.2),(.75,1.1),(.85,1.1),(.85,1.4),(.80,1.03),(.80,1.7),(.3,2.1))]+[(HOOD,'side',y,z) for y,z in((.88,1.6),(.90,1.4),(.92,1.2),(.93,1.05),(.85,1.70),(.87,1.55),(.862,1.63),(.855,1.67),(.84,1.74),(.845,1.72),(.875,1.48))]+[(BOOT,'top',x,z) for x,z in((0,-2.35),(.4,-2.35),(.6,-2.3),(.6,-2.2),(0,-2.45))]+[(REST,'top',x,z) for x,z in((.72,-2.1),(.70,-2.25),(.72,-2.35),(.80,-2.0),(.80,.93))],
  zones=[(REST,(0,.85,-1.5),(1,1.6,.968),(HOOD,)),(BOOT,(0,.86,-2.6),(.655,1.02,-2.30),(REST,BACK,COVER),True,True),(REST,(.655,.85,-2.6),(1,1.0,-1.98),(BOOT,BACK,COVER),True,True),(REST,(.5,.60,1.70),(.95,.83,2.33),(HOOD,FRONT,COVER),True,True),(FRONT,(0,.70,2.15),(.50,.775,2.50),(REST,),False,True)]),
 zeekr=dict(electric=True,lines=True,trust=True,hatch=True,ahead=0,panel=.999,boot=(.80,.88,.95),back=(.30,.42,.55),front=(.25,.38,.52),hoodx=(0,.3,.6),slice=[((.50,1.13,-2.30),(.72,1.20,-2.05),(.60,1.16,-2.2),(1.,0,0))],sheets=[(HOOD,-.017,1.009,1.693),(HOOD,.01,.831,2.128),(FRONT,.006,.702,2.382),(DOORR,.931,.639,.349),(DOORR,.90,.50,.946),(REST,.911,.705,-.719),(REST,.951,.653,.96),(REST,.819,1.089,-1.583),(REST,.878,.856,1.708)],whole=[(REST,(-.94,.83,-1.87),(-.84,1.03,-1.59)),(REST,(-.98,.73,.99),(-.90,.91,1.24))],
  more=[(REST,'side',y,z) for y,z in((1.03,-1.66),(.82,-1.74),(.90,-1.93),(.92,-2.03),(1.15,-1.7),(1.03,-1.60))]+[(BACK,'side',y,z) for y,z in((.80,-2.1),(.70,-2.05),(.72,-1.95),(.60,-2.0),(.45,-2.05),(.85,-2.2),(.78,-2.3),(.65,-2.3))]+[(BACK,'rear',x,y) for x,y in((.65,.80),(.72,.85),(0,.70),(.3,.70),(.5,.70),(.55,.72),(.62,.74))]+[(BOOT,'rear',x,y) for x,y in((.5,.85),(.3,.80),(.6,.93),(.45,.78),(0,1.11),(.3,1.11),(.6,1.11))]+[(BOOT,'top',x,z) for x,z in((0,-2.40),(.3,-2.37),(.5,-2.32),(.6,-2.27))],
  zones=[(REST,(.55,.76,1.60),(.93,1.02,2.20),(HOOD,FRONT,COVER),True,True),(BOOT,(0,.94,-2.6),(.664,1.11,-2.15),(REST,BACK,COVER),True,True),(REST,(.664,.90,-2.45),(.95,1.16,-1.60),(BOOT,BACK,COVER),True,True),(REST,(.875,.43,1.50),(.95,.81,1.97),(HOOD,)),(BOOT,(0,1.085,-2.42),(.7015,1.178,-2.125),(REST,COVER),False,False,True),(BOOT,(0,1.14,-2.42),(.60,1.195,-2.115),(REST,COVER))]),
 l07=dict(electric=True,lines=True,trust=True,ahead=0,panel=.999,wing=(.1,.35),archz=(-.2,0),boot=(.72,.82,.90,1.0),back=(.30,.42,.55),front=(.25,.38,.52),hoodx=(0,.3,.6),more=[(FRONT,'side',.60,1.85),(FRONT,'side',.72,1.70),(REST,'side',1.232,.548),(REST,'top',.725,.51),(REST,'top',.70,.40)],sheets=[(BOOT,0,1.144,-2.422),(BOOT,0,.824,-2.465),(BOOT,.509,1.112,-2.489),(REST,.707,1.102,-2.106),(REST,.852,.870,1.677),(REST,.910,.801,1.525)],trims=[(BOOT,.569,1.161,-2.185)],hatch=True,zones=[(BOOT,(0,.95,-2.60),(.650,1.125,-2.36),(REST,BACK,COVER),True,True),(REST,(.650,.95,-2.46),(.95,1.125,-1.75),(BOOT,BACK,COVER),True,True),(REST,(.79,1.0,.77),(.85,1.07,.92),(HOOD,))]),
 s07=dict(electric=True,lines=True,trust=True,hatch=True,ahead=0,panel=.999,boot=(.70,.80,.95,1.03),back=(.35,.45,.55),front=(.28,.42,.60,.80),hoodx=(0,.3,.6),sheets=[(HOOD,-.686,1.074,1.590),(BOOT,.329,1.177,-2.342),(BOOT,-.020,1.497,-1.652),(BOOT,.546,1.493,-1.716),(DOORR,.914,1.055,-.069),(REST,.948,.888,-.434),(REST,.946,.933,-1.371)],mirror=((.84,1.06,.44),(1.14,1.30,.70),True),trims=[(BOOT,.62,1.36,-1.80),(BOOT,.633,1.43,-1.62),(BOOT,.59,1.455,-1.66),(BOOT,.35,1.55,-1.29),(BOOT,.30,1.53,-1.45)],
  more=[(HOOD,'top',x,z) for x,z in((0,2.2),(0,2.28),(.3,2.2),(.45,2.1),(.6,2.0),(.7,1.9),(.78,1.8),(.5,2.13))]+[(REST,'top',x,z) for x,z in((.85,1.72),(.86,1.6),(.87,1.4),(.70,-2.05),(.72,-2.0))]+[(FRONT,'front',x,y) for x,y in((0,.88),(.2,.87),(.35,.86),(.5,.84),(0,.75))]+[(FRONT,'side',y,z) for y,z in((.90,1.70),(.95,1.72),(.85,1.72),(.70,1.95),(.60,1.97),(.80,1.85),(.91,1.66))]
   +[(REST,'side',y,z) for y,z in((.97,1.60),(1.0,1.62),(1.05,1.65),(.95,1.56),(.92,-1.58),(1.0,-1.68),(1.05,-1.75),(1.1,-1.9),(1.15,-2.0))]+[(BACK,'side',y,z) for y,z in((.85,-1.68),(.90,-1.72),(.95,-1.80),(.80,-1.9),(.70,-2.1),(.55,-2.0),(.9,-2.1))]+[(BACK,'rear',x,y) for x,y in((.75,.8),(.72,.65),(.75,.95),(.85,.6))]+[(BOOT,'rear',x,y) for x,y in((.55,.8),(.5,.65),(.6,.95),(0,1.0),(.3,.63))]+[(BOOT,'top',x,z) for x,z in((.5,-2.15),(.65,-2.15),(.3,-2.25))],
  zones=[(REST,(0.634,0.44,-2.6),(1.05,0.68,-1.6),(BOOT,)),(REST,(0.643,0.68,-2.6),(1.05,0.72,-1.6),(BOOT,)),(REST,(0.654,0.72,-2.6),(1.05,0.76,-1.6),(BOOT,)),(REST,(0.663,0.76,-2.6),(1.05,0.8,-1.6),(BOOT,)),(REST,(0.668,0.8,-2.6),(1.05,0.88,-1.6),(BOOT,)),(REST,(0.664,0.88,-2.6),(1.05,1.0,-1.6),(BOOT,)),(REST,(0.7,1.0,-2.6),(1.05,1.2,-1.6),(BOOT,)),(BOOT,(0,1.22,-2.20),(.695,1.62,-1.85),(REST,COVER,BACK),False,True),(BOOT,(0,1.22,-1.85),(.625,1.62,-1.58),(REST,COVER,BACK),False,True),(BOOT,(0,1.22,-1.58),(.56,1.62,-1.33),(REST,COVER,BACK),False,True),(BOOT,(0,1.10,-2.5),(.668,1.22,-2.12),(REST,BACK,COVER),False,False,True),(BOOT,(0,1.40,-1.34),(.40,1.62,-1.29),(REST,COVER),False,True),(BOOT,(0,1.40,-1.30),(.30,1.62,-1.245),(REST,COVER),False,True),
   (BOOT,(0,1.04,-2.5),(.668,1.205,-2.10),(REST,BACK,COVER),True,True),(REST,(.668,.99,-2.4),(1,1.18,-1.70),(BOOT,BACK,COVER),True,True),(REST,(.45,.85,1.70),(.92,1.02,2.26),(HOOD,FRONT,COVER),True,True),(FRONT,(0,.15,1.95),(1,.80,2.5),(REST,COVER)),(FRONT,(.5,.80,1.74),(1,.985,1.96),(REST,),False,False,True),(FRONT,(0,.84,2.272),(.13,.91,2.37),(HOOD,))]),
 malibu1=dict(lines=True,panel=.999,tail=.5,boot=(.78,.88,.98),back=(.3,.45,.56),sheets=[(BOOT,-.04,1.11,-2.285),(BOOT,-.051,1.042,-2.36),(REST,.84,.84,-1.90),(BACK,-.126,.619,-2.443),(FRONT,-.02,.86,2.13),(FRONT,-.01,.216,2.381),(DOORR,.904,.585,.246),(REST,.904,.585,-.261),((REST,HOOD,BACK),.1,1.44,-.3),(FRONT,.859,.525,1.769,1.62),(BACK,.86,.45,-1.765,1.62)],more=[(BACK,'side',.62,-1.745),(BACK,'side',.50,-1.765),(BACK,'side',.68,-1.75),(BACK,'side',.66,-1.67)]+[(REST,'side',y,z) for y,z in((.90,-1.75),(1.0,-1.7),(.95,-1.45),(.80,1.60),(.76,1.75),(.84,1.45),(.90,1.2),(.93,1.0),(.50,.99),(.35,.98))]+[(REST,'top',.78,1.0),(HOOD,'top',.70,1.06),(HOOD,'top',.70,1.25),(HOOD,'top',.60,1.15)],
  whole=[(REST,(.42,.55,1.40),(.93,.90,2.35)),(REST,(-.93,.55,1.40),(-.42,.90,2.35)),(REST,(.553,.66,-2.44),(.95,1.07,-1.75)),(REST,(-.95,.66,-2.44),(-.553,1.07,-1.75)),(BOOT,(.27,.72,-2.50),(.556,1.07,-2.16)),(BOOT,(-.556,.72,-2.50),(-.27,1.07,-2.16)),(BOOT,(-.18,1.05,-2.47),(.18,1.11,-2.20))]),
 malibu2=dict(boot=(.74,.85,1.0),back=(.3,.45,.56),more=[(HOOD,'top',.70,z) for z in(1.15,1.3,1.5,1.7,1.85)]),
 l9=dict(electric=True,lines=True,ahead=0,panel=.999,nose=.55,tail=.35,boot=(.80,.95,1.05),back=(.35,.50,.65),front=(.30,.45,.60),hoodx=(0,.3,.55),
  sheets=[((REST,HOOD,BACK),.1,1.70,-.4),(BACK,.93,.50,-2.17),(FRONT,.066,.312,2.494),(DOORR,.954,.497,.177),(REST,.954,.46,-.365),((HOOD,REST),.3,1.0,2.36),(BOOT,0,.861,-2.648),(BOOT,.095,1.669,-2.288),(BOOT,.162,1.153,-2.55),(BACK,.935,.333,-2.02,1.80),(FRONT,.99,.755,1.80,1.79),(REST,.97,.755,1.30),(REST,.80,1.15,-2.27)],
  more=[(HOOD,'side',y,z) for y,z in((1.145,1.1),(1.13,1.2),(1.115,1.3),(1.10,1.4),(1.085,1.5))]+[(REST,'side',y,z) for y,z in((1.14,1.0),(1.13,1.03),(1.0,1.55),(.97,1.75),(1.02,1.2),(1.05,1.0),(1.0,-1.72),(1.05,-1.90),(.95,-1.60),(1.15,-1.9),(1.2,-2.1))]+[(BACK,'side',y,z) for y,z in((.87,-1.90),(.95,-1.95),(1.02,-2.02),(.80,-1.93),(1.07,-2.04))]+[(HOOD,'top',x,z) for x,z in((.60,1.2),(.70,1.3),(.70,1.5),(.75,1.68),(.6,1.9),(.5,2.15),(.80,1.0),(.82,1.2),(.82,1.3),(.82,1.4),(.84,1.5),(.80,1.85),(.78,1.95))],
  whole=[(REST,(-.99,.90,1.70),(.99,1.12,2.50)),(HOOD,(-.08,.96,2.3),(.08,1.06,2.5)),(BOOT,(-.70,1.04,-2.62),(.70,1.13,-2.44)),(BOOT,(-.06,1.15,-2.62),(.06,1.23,-2.57)),(BOOT,(-.77,1.20,-2.53),(.77,1.60,-2.10)),(BOOT,(-.64,1.50,-2.42),(.64,1.70,-2.02))]+[(REST,(a,1.05,-2.52),(b,1.13,-2.15)) for a,b in((.67,.86),(-.86,-.67))],
  zones=[(REST,(0,1.05,-2),(1,2,.975),(HOOD,)),(FRONT,(.5,.80,1.9),(1,.955,2.5),(COVER,)),(REST,(0,.955,1.7),(1,1.12,2.5),(FRONT,COVER),True,True),(FRONT,(.6,.15,2.0),(1,.33,2.6),(REST,)),
   (BOOT,(0,1.045,-2.7),(.69,1.15,-2.40),(BACK,COVER),True,True),(REST,(.69,1.045,-2.6),(1,1.15,-2.0),(BACK,COVER),True,True),(BOOT,(0,1.19,-2.62),(.715,1.245,-2.40),(REST,COVER))]),
 gklass=dict(lines=True,panel=.999,side=-.575,boot=(.78,),back=(.50,.62),front=(.47,.52,.66),hoodx=(0,.2,.38),
  sheets=[((REST,HOOD,BOOT),.1,1.93,-.4),(BACK,.069,.701,-2.172),(BACK,.084,.640,-2.225),(BACK,.087,.540,-2.197),(FRONT,.138,.711,2.213),(DOORR,.887,1.113,.146),(REST,.887,1.120,-.773),(BOOT,-.044,1.373,-2.524),(BOOT,-.512,1.093,-2.399)],
  more=[(BOOT,'rear',x,y) for x,y in((.40,.78),(.50,.80),(.40,.90),(.52,1.15),(.52,1.5),(.3,1.90),(.0,1.90))]+[(REST,'rear',x,y) for x,y in((.66,.95),(.66,1.3),(.62,1.6),(.64,.73),(.75,1.1))]+[(REST,'front',x,y) for x,y in((.44,.90),(.52,.78),(.52,1.06),(0,.76),(.75,1.0))]+[(REST,'top',x,z) for x,z in((.70,1.9),(.60,2.05),(.80,1.5),(.84,1.1))]+[(HOOD,'top',x,z) for x,z in((.5,1.7),(.6,1.3),(.7,1.0),(.42,2.0),(.68,1.25),(.72,1.15),(.76,1.0),(.78,.92),(.74,.93),(.60,1.0))],
  whole=[(BOOT,(-.60,.72,-2.60),(.56,1.60,-2.12)),(BOOT,(-.30,1.78,-2.3),(.30,1.90,-2.0)),(BOOT,(.30,.95,-2.25),(.56,1.11,-2.15))],
  zones=[(REST,(0,1.0,-2),(1,2.1,.868),(HOOD,)),(REST,(0,0,-2.03),(1,2.2,3),(BOOT,)),(REST,(0,1.903,-2.4),(1,2.1,0),(BOOT,)),(REST,(.565,1.80,-2.4),(.75,2.1,-1.9),(BOOT,)),(BACK,(0,.40,-2.35),(1,.75,-1.85),(COVER,)),(REST,(.5,.80,1.95),(.78,1.06,2.2),(COVER,),True)]),
 e34=dict(lines=True,panel=.999,nose=.6,tail=.5,boot=(.90,.98),back=(.35,.44,.52),front=(.27,.36,.45),hoodx=(0,.3,.5),
  sheets=[(REST,.1,1.41,-.2),(HOOD,.162,.906,1.248),(BOOT,.463,1.017,-2.12),(BOOT,.505,.640,-2.395),(BACK,.787,.329,-2.058),(FRONT,.306,.473,2.161),(DOORR,.862,.535,.185),(DOORR,.849,.393,.18),(REST,.862,.60,-.60),(REST,.849,.40,-.60)],
  whole=[(BOOT,(-.625,.615,-2.60),(.625,.90,-2.20)),(HOOD,(-.06,.70,2.05),(.06,.80,2.2))],mirror=((.745,.915,.36),(1.05,1.08,.66),True),
  zones=[(REST,(0,.80,-.5),(1,1.5,1.02),(HOOD,),False,True),(REST,(.5,.35,-1.80),(1,.62,-1.38),(COVER,)),(BACK,(.70,.27,-2.5),(1,.36,-1.80),(REST,)),(FRONT,(.5,.10,1.8),(1,.30,2.4),(REST,COVER))]),
 x5=dict(lines=True,panel=.999,boot=(.66,.90,1.20),back=(.42,.50,.56),front=(.36,.45,.60),hoodx=(0,.3,.55),
  sheets=[((REST,HOOD,BACK),.129,1.681,-1.59),(DOORR,.910,.872,-.043),(REST,.910,.942,-.572),(BOOT,.06,1.629,-1.991),(FRONT,.141,.650,2.320),(BOOT,.072,1.161,-2.388),(BOOT,.047,.606,-2.422),(FRONT,.851,.508,2.033)],
  more=[(REST,'side',y,z) for y,z in((.75,-2.0),(.72,-2.15),(.90,-2.1),(.68,-1.97),(1.05,-1.9),(.80,1.95),(.78,2.0))]+[(BACK,'side',y,z) for y,z in((.55,-2.0),(.50,-2.2),(.60,-2.1),(.42,-2.05),(.62,-1.98))]+[(BACK,'rear',x,y) for x,y in((.66,.56),(.75,.55),(.3,.54))]+[(REST,'rear',.80,.75),(REST,'rear',.76,.70),(REST,'front',.60,.78),(REST,'front',.2,.78)]+[(HOOD,'top',x,z) for x,z in((.6,1.0),(.6,1.4),(.45,1.8))]+[(REST,'top',x,z) for x,z in((.84,1.1),(.84,1.4),(.80,1.7),(.66,2.0),(.55,2.1),(.60,2.0),(.70,1.85),(.72,1.75),(.43,2.20),(.47,2.12),(.52,2.02),(.55,1.96))]+[(REST,'front',x,y) for x,y in((0,.73),(.3,.73),(.42,.80),(0,.85))]+[(HOOD,'top',x,z) for x,z in((.2,2.1),(0,2.15))],mirror=((.80,1.145,.42),(1.1,1.32,.72),True),
  whole=[(BOOT,(-.725,.90,-2.60),(.725,1.28,-2.10)),(REST,(0,.74,2.15),(.45,.97,2.35)),(REST,(-.45,.74,2.15),(0,.97,2.35))],
  zones=[(REST,(.44,.80,2.08),(.60,1.06,2.24),(HOOD,)),(REST,(.475,.80,2.0),(.62,1.06,2.08),(HOOD,)),(REST,(.51,.80,1.90),(.66,1.06,2.0),(HOOD,)),(BOOT,(0,.92,-2.6),(.705,1.24,-2.15),(REST,BACK,COVER),True,True),(REST,(.725,.92,-2.6),(1,1.24,-1.8),(BOOT,BACK,COVER),True,True),(BACK,(.5,.30,-2.6),(.95,.55,-2.2),(REST,COVER),True),(FRONT,(.40,.40,2.0),(.90,.71,2.6),(REST,),True)]),
 f90=dict(lines=True,panel=.999,nose=.6,tail=.35,boot=(.70,.80,.95),back=(.30,.45,.58),front=(.27,.40,.58),hoodx=(0,.3,.6),
  sheets=[((REST,HOOD,BOOT,BACK),.1,1.46,-.3),(DOORR,.925,.555,-.065),((FRONT,REST),.652,.580,2.185),(REST,.925,.60,-.75),(BOOT,.174,.675,-2.56),(HOOD,.21,.821,2.18),(BACK,.898,.363,-1.961),(FRONT,.652,.488,2.172)],
  more=[(REST,'side',y,z) for y,z in((.76,1.78),(.80,1.80),(.72,1.77),(.80,1.65),(.74,-1.75),(.75,-1.95),(.80,-2.1),(.90,-2.0),(1.0,-2.2))]+[(BACK,'side',y,z) for y,z in((.66,-1.75),(.68,-1.95),(.72,-2.15),(.60,-2.3),(.5,-2.1),(.70,-2.3))]+[(FRONT,'side',y,z) for y,z in((.60,1.80),(.66,1.85),(.70,1.92))]+[(REST,'top',x,z) for x,z in((.82,1.6),(.80,1.9),(.84,1.2),(.70,-2.2),(.72,-2.0))]+[(HOOD,'top',x,z) for x,z in((.70,1.6),(.70,1.3),(.60,1.95))]+[(BOOT,'top',x,z) for x,z in((.40,-2.3),(.45,-2.15),(0,-2.2),(.54,-2.5),(.50,-2.45),(.55,-2.4))]+[(BACK,'rear',.55,.56),(BACK,'rear',.75,.60),(BACK,'rear',.70,.72)],
  whole=[(BOOT,(-.585,.60,-2.70),(.585,.97,-2.30)),(HOOD,(-.08,.76,2.1),(.08,.90,2.35))]+[(REST,a,b) for a,b in(((.57,.74,-2.6),(.95,.98,-2.05)),((-.95,.74,-2.6),(-.57,.98,-2.05)),((.40,.60,1.75),(.95,.86,2.35)),((-.95,.60,1.75),(-.40,.86,2.35)))],mirror=((.80,.975,.48),(1.1,1.13,.66),True),
  zones=[(REST,(0,.85,-1),(1,1.6,.815),(HOOD,)),(REST,(.50,1.19,-.02),(.67,1.44,.40),(DOORR,),False,False,True),(BACK,(.3,.15,-2.7),(.90,.40,-2.25),(REST,COVER),True),(FRONT,(.5,.2,2.0),(.95,.40,2.5),(REST,))]))
# gaps the model does not have: box (Unity metres, both sides), place and direction of the plane; the strip becomes a dark line
CUTS=dict(
 l07=[((.46,.70,2.06),(.56,.80,2.18),(.509,.759,2.117),(.014,-.558,.829)),((.58,1.02,-2.56),(.74,1.16,-2.17),(.655,1.118,-2.305),(.958,-.108,.266))],                                # the hood's gap ends before the lamp, the boot's between the window and the lamp
 han=[((.58,.96,-2.395),(.72,1.14,-2.275),(.655,0,0),(1,0,0)),((.80,.885,-2.07),(1,.965,-1.99),(0,.895,-2.015),(0,.316,.949))],                     # the boot's gap stops short of the lamps, and the rear bumper's too
 tesla=[((.40,.93,-2.20),(.68,1.25,-1.70),(.55,1.0,-1.97),(.957,0,.29)),((.66,.56,-2.14),(1,.90,-1.66),(0,.73,-1.90),(0,.838,.545)),((.66,.56,1.77),(1,.72,1.95),(0,.635,1.865),(0,.707,-.707)),((.37,.64,2.04),(.50,.82,2.16),(.44,0,2.105),(.64,0,-.77))],
 matiz=[((.60,.49,1.22),(.80,.60,1.62),(.74,.5235,1.346),(0,.991,-.132))],
 l9=[((.80,1.03,1.69),(1.0,1.08,1.82),(0,1.057,0),(0,1,0)),((.70,1.172,.90),(.95,1.28,1.06),(0,0,.975),(0,0,1)),((.88,.70,1.70),(1.02,.835,1.86),(0,.83,1.79),(0,-.148,.989)),((.88,.70,-1.90),(1.02,.835,-1.72),(0,.83,-1.80),(0,.148,.989))],                                  # hood and wing between the gap and the lamp's tip
 gklass=[((-.825,1.10,.80),(.825,1.40,.94),(0,0,.87),(0,0,1))],                               # the hood ends before the wipers
 x5=[((.71,.60,-2.55),(1.0,.70,-1.80),(0,.648,0),(0,1,0))],                                # the rear bumper ends over its red reflectors
 f90=[((.60,.74,-2.42),(1,.83,-2.20),(0,.765,-2.21),(0,.974,.225)),((.70,.95,.76),(.92,1.16,.87),(0,0,.815),(0,0,1))],                       # and here its gap stops short of the lamp, and the hood's before the windscreen
 yuanup=[((-.50,1.50,-1.75),(.50,1.62,-1.20),(0,0,-1.457),(0,0,1))],                                # the same here
 spark=[((-.54,1.38,-1.49),(.54,1.60,-.95),(0,0,-1.297),(0,0,1))],                          # the seam between roof and tailgate runs through
 cobalt=[((.60,.50,1.54),(1,.66,1.655),(0,.635,1.64),(0,.919,-.394)),((.775,.655,1.69),(1,.73,1.80),(0,.69,1.745),(0,.81,-.58))],                         # the front bumper's gap ends short of the wheel
 gentra=[((.40,.40,-2.42),(.95,.80,-1.50),(0,.58,-1.55),(0,.98,.196))],
 lacetti=[((.40,.40,-2.42),(.95,.80,-1.50),(0,.58,-1.55),(0,.98,.196))],
 damas=[((-.1,.30,-1.90),(.70,.60,-1.50),(0,.527,0),(0,1,0)),((.55,1.03,-1.80),(.66,1.80,-1.40),(.605,0,0),(1,0,0)),((.45,.53,-1.80),(.60,1.03,-1.50),(.55,0,0),(1,0,0)),((.54,.95,-1.80),(.61,1.10,-1.50),(0,1.03,0),(0,1,0))],
 nexia3=[((.40,.40,-2.42),(.95,.85,-1.45),(0,.62,-1.50),(0,.986,.166))])
DROP=dict()                         # loose bits of the body completely in this box are left out (teeth of the door's frame on the pillar)
DARK=((3*32+16)/1024,16/1024)
def split(X,sel,p,n,more=()):
    """cuts the chosen triangles along a plane (n = None: p is how far each corner is from the line of the cut); more = lists with one value a triangle that have to keep step"""
    P,N,T,C=X; d=(P-p)@n if n is not None else p.copy(); d[abs(d)<2e-4]=0; go=np.flatnonzero(sel&(d.min(1)<0)&(d.max(1)>0)); keep=np.ones(len(P),bool); keep[go]=False; out=[[],[],[],[]]; of=[]
    for k in go:
        V=[(d[k,j],P[k,j],N[k,j],T[k,j],C[k,j]) for j in range(3)]
        for s in(1,-1):
            q=[]
            for a,b in zip(V,V[1:]+V[:1]):
                if s*a[0]>=0: q.append(a)
                if a[0]*b[0]<0: t=a[0]/(a[0]-b[0]); q.append((0.,)+tuple(u+(v-u)*t for u,v in zip(a[1:],b[1:])))
            for j in range(1,len(q)-1):
                for z in range(4): out[z].append(np.stack([q[0][z+1],q[j][z+1],q[j+1][z+1]]))
                of.append(k)
    if not len(go): return (X,*more) if more else X
    X=tuple(np.concatenate([a[keep],np.array(b)]) for a,b in zip(X,out)); return (X,*(np.concatenate([a[keep],a[of]]) for a in more)) if more else X
def gap(X,lo,hi,p,n,w=.0045):
    """a dark line along the plane, inside the box, on both sides of the car"""
    n=np.array(n,float); n/=np.linalg.norm(n); p=np.array(p,float); lo,hi=np.array(lo,float),np.array(hi,float); fences=[]
    for s in(1,-1):
        f=np.array([s,1,1.]); a,b=np.minimum(lo*f,hi*f),np.maximum(lo*f,hi*f); q,m=p*f,n*f
        if s<0 and abs(n[0])<1e-6 and lo[0]<0: break                                             # goes across the middle already
        def inside(X): c=X[0].mean(1); k=X[3][:,0,2]*255//16; return ((c>a)&(c<b)).all(1)&((k==0)|(k==10))                 # not through the lamps
        for e in(-w/2,w/2): X=split(X,inside(X),q+m*e,m)
        on=inside(X)&(abs((X[0]-q)@m).max(1)<w/2+3e-4); X[2][on]=DARK; X[3][on]=np.array([.10,X[3][on][...,1].mean() if on.any() else 0,8/255,1.]); fences.append((a,b,q,m))
    return X,fences
def fences(lo,hi,p,n,w=.0045):
    n=np.array(n,float); n/=np.linalg.norm(n); p=np.array(p,float); lo,hi=np.array(lo,float),np.array(hi,float); r=[]
    for s in(1,-1):
        f=np.array([s,1,1.])
        if s<0 and abs(n[0])<1e-6 and lo[0]<0: break
        r.append((np.minimum(lo*f,hi*f),np.maximum(lo*f,hi*f),p*f,n*f))
    return r
def seams(X,paint,only=None):
    """models whose gaps are thin dark strips lying on a skin that goes on below them: cuts the skin along the middle of every strip; the strips become borders for the flood
    returns the triangles and the borders: ('seam', start, direction, length, outwards, across). only: borders found before, the skin is cut already"""
    if only is not None: return X,[('seam',np.array(a),np.array(d),l,np.array(n),np.cross(d,n)) for a,d,l,n in only]
    P,N,T,C=X; L=np.linalg.norm(P-P[:,[1,2,0]],axis=2); f=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); ar=np.linalg.norm(f,axis=1); h=ar/np.maximum(L.max(1),1e-9); k=C[:,0,2]*255//16; thin=~paint&(h<.0105)&(L.max(1)>2*h)&((k==0)|(k==10))
    f=f/np.maximum(ar[:,None],1e-12); f*=np.where((f*N.mean(1)).sum(1)<0,-1,1)[:,None]; q=np.round(P/2e-4).astype(np.int64); edge={}; S=[]; skin=np.flatnonzero(~thin); t=tree(P[skin]); key=lambda z,j: tuple(sorted((tuple(q[z,j]),tuple(q[z,(j+1)%3])))); at={}; nxt={}; nor={}
    for z in np.flatnonzero(thin):
        for j in range(3): edge.setdefault(key(z,j),[]).append(z)
    for z in np.flatnonzero(thin):                                                                   # the middle of the strip runs from one edge shared with the next piece of it to the other
        x=[j for j in range(3) if len(edge[key(z,j)])>1]; y=sorted((j for j in range(3) if j not in x),key=lambda j: L[z,j])
        if len(x)==1: x.append(y[0])
        if len(x)!=2: continue
        a,b=[(P[z,j]+P[z,(j+1)%3])/2 for j in x]; u,v=key(z,x[0]),key(z,x[1])
        if u==v: continue
        at[u],at[v]=a,b; nxt.setdefault(u,set()).add(v); nxt.setdefault(v,set()).add(u); nor[(u,v)]=nor[(v,u)]=f[z]
    def simple(i,j,W):                                                                               # as few straight pieces as follow the line within a millimetre
        a,b=W[i],W[j]; d=b-a; l=np.linalg.norm(d); m=[np.linalg.norm(np.cross(W[k]-a,d))/max(l,1e-9) for k in range(i+1,j)]
        if not m or max(m)<.0011: return [(i,j)]
        k=i+1+int(np.argmax(m)); return simple(i,k,W)+simple(k,j,W)
    done=set()
    for s in sorted(nxt,key=lambda s: len(nxt[s])==2):                                               # the ends first, closed lines last
        for w in list(nxt[s]):
            if (s,w) in done: continue
            K_=[s,w]; done|={(s,w),(w,s)}
            while len(nxt[K_[-1]])==2:
                o=[v for v in nxt[K_[-1]] if v!=K_[-2]]
                if not o or (K_[-1],o[0]) in done: break
                done|={(K_[-1],o[0]),(o[0],K_[-1])}; K_.append(o[0])
            W=np.array([at[v] for v in K_])
            for a,b in simple(0,len(K_)-1,W):
                l=np.linalg.norm(W[b]-W[a]); n=np.sum([nor[(K_[g],K_[g+1])]*np.linalg.norm(W[g+1]-W[g]) for g in range(a,b)],0)
                if l<.004 or np.linalg.norm(n)<1e-6: continue
                d=(W[b]-W[a])/l; n-=d*(n@d); n/=max(np.linalg.norm(n),1e-9); hit=0
                for g in(.2,.5,.8): r=t.ray_cast(Vector(W[a]+(W[b]-W[a])*g+n*.006),Vector(-n),.024); hit+=r[0] is not None and bool(paint[skin[r[2]]])
                if hit>1: S.append((W[a],d,l,n,np.cross(d,n)))
    for o,d,l,n,m in S:                                                                              # only the skin that the strip really covers is cut
        P=X[0]; k=X[3][:,0,2]*255//16; c=P-o; u,v,w=c@d,c@m,c@n; L=np.linalg.norm(P-P[:,[1,2,0]],axis=2).max(1); go=np.flatnonzero((v.min(1)<-1.4e-3)&(v.max(1)>1.4e-3)&(u.min(1)<l)&(u.max(1)>0)&(abs(w).min(1)<.30)&((k==0)|(k==10))&(np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1)>L*.0105)); sel=np.zeros(len(P),bool)
        for z in go:
            x=[]
            for i in range(3):
                a_,b_=v[z,i],v[z,(i+1)%3]
                if a_*b_<0: x.append((u[z,i]+(u[z,(i+1)%3]-u[z,i])*a_/(a_-b_),w[z,i]+(w[z,(i+1)%3]-w[z,i])*a_/(a_-b_)))
            if len(x)<2: continue
            (u0,w0),(u1,w1)=sorted(x)[0],sorted(x)[-1]; g=np.linspace(max(u0,0),min(u1,l),4)
            if g[0]<g[-1]-1e-4 and u1-u0>1e-6 and (abs(w0+(w1-w0)*(g-u0)/(u1-u0))<.009).any(): sel[z]=True
        if sel.any(): X=split(X,sel,o,m)
    return X,[('seam',)+q_ for q_ in S]
def leaf(S,D,N,belt,side):
    """the outside of a front door between the gap before it and the gap behind it: function of places on that side of the car; D, N: triangles of the driver's door as it is"""
    S=[z for z in S if z[1][0]*side>.5]; E=np.array([[z[1],z[1]+z[2]*z[3]] for z in S]); g=np.arange(len(S))             # which strips hang together
    for i,j in cKDTree(E.reshape(-1,3)).query_pairs(.004): u,v=g[i//2],g[j//2]; g[g==u]=v
    small=[(lambda h: h[2]>.06 and h[1]<.09)(np.ptp(E[g==k].reshape(-1,3),axis=0)) for k in g]                       # the outline of a flasher or of a handle is not the edge of the door
    c=D.mean(1); s=(N.mean(1)[:,0]<-.2)&(c[:,1]<belt); mid=D[s&(c[:,1]>.5)&(c[:,1]<.85)].reshape(-1,3)[:,2]; low=np.percentile(D[s].reshape(-1,3)[:,1],1); high=[np.ptp(E[g==k][...,1])>.12 for k in g]; e,far=(np.concatenate([np.zeros((0,3))]+[z[1]+z[2]*np.linspace(0,z[3],12)[:,None] for z,o,h in zip(S,small,high) if not o and h==w and abs(z[2][1])>.55 and z[1][1]<belt+.03]) for w in(True,False)); top=[belt]
    def line(z):
        y=np.arange(low-.02,belt+.03,.01)
        def fit(q):
            k=np.round((q[:,1]-y[0])/.01).astype(int); ok=[v for v in range(len(y)) if (k==v).any()]; a=np.array([np.median(q[k==v][:,2]) for v in ok]); u=y[ok]; r=np.interp(y,u,a)
            for m,w in((y<u[0],slice(0,5)),(y>u[-1],slice(-5,None))): f=np.polyfit(u[w],a[w],1); r[m]=np.polyval(f,y[m])
            return r,u[-1]
        q=e[abs(e[:,2]-z)<.13]; r,_=fit(q); r,t=fit(np.concatenate([q,far[abs(far[:,2]-np.interp(far[:,1],y,r))<.02]])); top.append((t,float(np.interp(t,y,r)),float((r[-1]-np.interp(t,y,r))/max(y[-1]-t,.01)))); return lambda v: np.interp(v,y,r)      # short strips count only where they continue the long ones
    f,b=line(mid.max()),line(mid.min()); at_=lambda q: (q[:,2]<f(q[:,1]))&(q[:,2]>b(q[:,1]))&(q[:,1]>low); at_.top,z,m=top[1]; at_.tip=(np.array([0,at_.top,z]),np.array([0,-m,1.])/np.hypot(m,1)); return at_,low
def same(X,lab,S,D,N,belt,paint):
    """the right door reaches from gap to gap, as the driver's door does"""
    at,low=leaf(S,D,N,belt,1); P=X[0]; c=P.mean(1); n=X[1].mean(1)[:,0]; k=X[3][:,0,2]*255//16; s=(c[:,0]>.6)&(n>.2)&(c[:,1]<belt)&np.isin(lab,(REST,DOORR,FRONT,HOOD))&((k==0)|(k==10)); q=at(c); lab[s&q&(paint|(c[:,0]>.80))]=DOORR; up=c[:,1]>at.top-.01; lab[((s&(paint|~up))|((c[:,0]>.6)&paint&(c[:,1]>belt-.05)&(c[:,1]<belt+.035)&(c[:,2]>c[s&q][:,2].max()-.15)))&~q&(lab==DOORR)]=REST; return lab
def outline(D,step=.01):
    """what the driver's door covers, seen from the side: picture of z, y"""
    z0,y0=-2.6,-.1; im=np.zeros((230,520),bool)
    for t in D:
        a=(t[:,2]-z0)/step,(t[:,1]-y0)/step; x0,x1,v0,v1=int(a[0].min()),int(a[0].max())+1,int(a[1].min()),int(a[1].max())+1; gx,gy=np.meshgrid(np.arange(x0,x1+1),np.arange(v0,v1+1)); p=np.stack([a[0],a[1]],1); e=(p[1,0]-p[0,0])*(p[2,1]-p[0,1])-(p[2,0]-p[0,0])*(p[1,1]-p[0,1])
        if abs(e)<1e-9: continue
        u=((gx-p[0,0])*(p[2,1]-p[0,1])-(p[2,0]-p[0,0])*(gy-p[0,1]))/e; v=((p[1,0]-p[0,0])*(gy-p[0,1])-(gx-p[0,0])*(p[1,1]-p[0,1]))/e; q=(u>=-.02)&(v>=-.02)&(u+v<=1.02); im[gy[q].clip(0,229),gx[q].clip(0,519)]=True
    im=ndimage.binary_fill_holes(ndimage.binary_closing(im,iterations=2)); return lambda c,k: (ndimage.binary_dilation(im,iterations=k) if k>0 else ndimage.binary_erosion(im,iterations=-k) if k<0 else im)[((c[:,1]-y0)/step).astype(int).clip(0,229),((c[:,2]-z0)/step).astype(int).clip(0,519)]
def graph(X,fences=()):
    """neighbours of the triangles and how hard it is to get from one to the next: gaps are deep, dark and sharp"""
    P,N,T,C=X; n=len(P); c=P.mean(1); f=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); ar=np.linalg.norm(f,axis=1); f/=np.maximum(ar[:,None],1e-12); s=np.sign((f*N.mean(1)).sum(1)); s[s==0]=1; f*=s[:,None]
    _,w=np.unique(np.round(P.reshape(-1,3)/4e-4).astype(np.int64),axis=0,return_inverse=True); w=w.reshape(-1,3); e=np.concatenate([w[:,[0,1]],w[:,[1,2]],w[:,[2,0]]]); e.sort(1); key=e[:,0].astype(np.int64)*(w.max()+1)+e[:,1]; tri=np.tile(np.arange(n),3)
    ao=np.concatenate([C[:,[0,1],0].mean(1),C[:,[1,2],0].mean(1),C[:,[2,0],0].mean(1)]); o=np.argsort(key,kind='stable'); k=key[o]; same=np.flatnonzero(k[1:]==k[:-1]); a,b=tri[o][same],tri[o][same+1]; dark=np.minimum(ao[o][same],ao[o][same+1])
    ang=np.degrees(np.arccos(np.clip((f[a]*f[b]).sum(1),-1,1))); deep=((c[b]-c[a])*f[a]).sum(1)>1e-4; cost=np.linalg.norm(c[a]-c[b],axis=1)+.0005+np.where(ang>25,np.where(deep,.35,.10)*np.minimum(1,(ang-25)/40),0)+np.clip(.55-dark,0,1)*.8
    for lo,hi,q,m in [z for z in fences if len(z)==4]: i=((c>lo-.01)&(c<hi+.01)).all(1); g=(c-q)@m; cost+=np.where(i[a]&i[b]&(np.sign(g[a])!=np.sign(g[b])),4,0)
    S=[z[1:] for z in fences if len(z)!=4]
    if S:                                                                                           # an edge under a strip is a border
        v=P.reshape(-1,3); first=np.zeros(w.max()+1,int); first[w.ravel()]=np.arange(3*n); me=(v[first[e[o][same][:,0]]]+v[first[e[o][same][:,1]]])/2; dirs=v[first[e[o][same][:,1]]]-v[first[e[o][same][:,0]]]; dirs/=np.maximum(np.linalg.norm(dirs,axis=1),1e-9)[:,None]
        at=np.concatenate([z[0]+z[1]*np.arange(0,z[2]+.0029,.003)[:,None] for z in S]); of=np.concatenate([np.full(len(np.arange(0,z[2]+.0029,.003)),k) for k,z in enumerate(S)]); O_,D_,L_,N_,M_=[np.array(z) for z in zip(*S)]; r,j=cKDTree(at).query(me,k=6); hit=np.zeros(len(me),bool)
        for k in range(6): z=of[j[:,k]]; q=me-O_[z]; hit|=(r[:,k]<.012)&(abs((q*M_[z]).sum(1))<1.5e-3)&((q*D_[z]).sum(1)>-.0015)&((q*D_[z]).sum(1)<L_[z]+.0015)&(abs((dirs*D_[z]).sum(1))>.9)
        cost+=np.where(hit,4,0)
    comp=connected_components(coo_matrix((np.ones(len(a)),(a,b)),(n,n)),directed=False)[1]; return c,f,ar/2,a,b,cost,comp
def pieces(P,on=None,step=5e-5):
    """which triangles hang together over their edges, welded finely; on: only these, each of the others is alone"""
    n=len(P); w=np.unique(np.round(P.reshape(-1,3)/step).astype(np.int64),axis=0,return_inverse=True)[1].reshape(-1,3); e=np.sort(np.concatenate([w[:,[0,1]],w[:,[1,2]],w[:,[2,0]]]),1); k=e[:,0]*(w.max()+1)+e[:,1]; o=np.argsort(k,kind='stable'); t=np.tile(np.arange(n),3)[o]; s=np.flatnonzero(np.diff(k[o])==0); a,b=t[s],t[s+1]
    if on is not None: g=on[a]&on[b]; a,b=a[g],b[g]
    return connected_components(coo_matrix((np.ones(len(a)),(a,b)),(n,n)),directed=False)[1]
def body(i,X,J,G,D,fences,paint):
    """part of every triangle of the near body (D = the driver's door in its place)"""
    P,N,T,C=X; c,f,ar,a,b,cost,comp=graph(X,fences); n=len(P); K=CAR[i]; t=tree(P); q=P.reshape(-1,3)
    if K.get('lines'): thin=~paint&(2*ar/np.linalg.norm(P-P[:,[1,2,0]],axis=2).max(1)<.009); cost=cost+2*(thin[a]!=thin[b])          # the model has its gaps as thin dark strips
    lo,hi=q.min(0),q.max(0); W=[np.array([v['x'],v['y'],v['z']]) for v in J['wheels']]; R=J['wheelRadius']; seed={}
    def ray(lab,p,d):
        h=t.ray_cast(Vector(p),Vector(d),6)
        if h[0] is not None: seed[h[2]]=lab
    def put(lab,how,u,v):
        for s in(1,-1):
            if how=='side': ray(lab,(s*2,u,v),(-s,0,0))
            else: ray(lab,(s*u,v,-4 if how=='rear' else 4) if how!='top' else (s*u,4,v),dict(rear=(0,0,1),front=(0,0,-1),top=(0,-1,0))[how])
    g=G.reshape(-1,3); w=g[(g[:,2]>0)&(abs(g[:,0])<.35)&(g[:,1]>.6)]; cowl=w[w[:,1].argmin(),2]; r=g[(g[:,2]<-.6)&(abs(g[:,0])<.3)]; rb=r[r[:,1].argmin()]; zf,zr=J['boundsMax']['z'],J['boundsMin']['z']
    if K.get('hood',True):
        for x in K.get('hoodx',(0,.3,.5)):
            for u in(.12,.35,.6,.8): put(HOOD,'top',x,cowl+(zf-cowl)*u*.88+.04)
    for x in(0,.3,.55):
        for y in K.get('front',(.26,.34,.42)): put(FRONT,'front',x,y)
        for y in K['back']: put(BACK,'rear',x,y)
    put(FRONT,'side',.40,(zf+W[0][2]+R)/2+.05); put(BACK,'side',.42,(zr+W[2][2]-R)/2-.05)
    for x in(0,.3):
        for y in K['boot']: put(BOOT,'rear',x,y)
        if rb[2]-zr>.3:
            for u in(.25,.6): put(BOOT,'top',x,zr+(rb[2]-zr)*u)
    for z in(-.8,-.4,0,.3): put(REST,'top',0,z); put(REST,'top',.4,z)
    for w in(W[0],W[2]):
        for dz in K.get('archz',(-.2,0,.2)) if w is W[0] else (-.2,0,.2): put(REST,'side',w[1]+R+(min(.13,K.get('arch',.13)) if w is W[0] else .13),w[2]+dz)
    for z in(-.6,-.2,.2,.6): put(REST,'side',.24,z)
    for u in K.get('wing',(.1,.35,.6,.85)): put(REST,'side',W[0][1]+R+K.get('arch',.16),W[0][2]-R+R*2.2*u)                 # the front wing, above the wheel
    for m in K.get('more',()): put(*m)
    # the right door is the driver's door in the mirror; only a band along its edge is left to the flood
    door=outline(D); side=(c[:,0]>.45)&(abs(f[:,0])>.35); skin=np.percentile(D[...,0][D[...,1]<.8],3); outer=side&(c[:,0]>abs(skin)-.12)
    dz=D[...,2].min(),D[...,2].max(); near=outer&(c[:,2]>dz[0]-.35)&(c[:,2]<dz[1]+K.get('ahead',.30))
    if K.get('twins'):                                                                                    # both sides of the model are the same mesh: the edge of the right door is exactly that of the left one
        m_=np.array([-1.,1,1]); tw=lambda Q: cKDTree(Q.mean(1)*m_).query(c)[0]<.003; mine=(c[:,0]>.3)&(c[:,2]>dz[0]-.35)&(c[:,2]<dz[1]+.30); isd,isb=tw(D),tw(P[c[:,0]<-.3])
        for k in np.flatnonzero(mine&side&isb&~isd&door(c,8)): seed.setdefault(k,REST)
        for k in np.flatnonzero(mine&isd): seed[k]=DOORR
        near&=~(isd|isb)
    for k in np.flatnonzero(near&door(c,-4)): seed[k]=DOORR
    for k in np.flatnonzero(near&~door(c,4)): seed.setdefault(k,REST)
    sd=np.array(list(seed)); m=np.zeros(n,int); m[sd]=[seed[k] for k in sd]; M=coo_matrix((np.r_[cost,cost],(np.r_[a,b],np.r_[b,a])),(n,n)).tocsr(); dist,_,src=dijkstra(M,indices=sd,min_only=True,return_predecessors=True); lab=np.where(np.isfinite(dist),m[np.maximum(src,0)],-1)
    # loose pieces: large ones that are nearly one part become it completely, small ones follow what they sit on, lamps stay on the car
    out=lab.copy(); u,ci,cn=np.unique(comp,return_inverse=True,return_counts=True); A=np.bincount(ci,ar); main=A.argmax(); big=(A[ci]>(.10 if 'panel' in K else .25))&(lab>=0); kd=cKDTree(c[big]); L=lab[big]; code=np.floor(C[:,0,2]*255/16).astype(int); lamp=(code>0)&(code!=10)
    for k in np.argsort(-A):
        if k==main: continue
        j=np.flatnonzero(ci==k); ok=lab[j]>=0
        if lamp[j].mean()>.05 and A[k]<.6:                                                       # fog lamps and reflectors go with the bumper they sit in, head and tail lamps stay
            _,z=kd.query(c[j],k=8); v=np.bincount(L[z].ravel(),minlength=16)/z.size; e=FRONT if P[j][...,2].mean()>0 else BACK; q=P[lab==e]
            out[j]=e if A[k]<.05 and v[e]>.72 and len(q) and P[j][...,1].max()<np.percentile(q[...,1],88)-.02 else REST; continue
        if A[k]>(.10 if 'panel' in K else .25) and ok.any():                                     # panel: the model is made of separate sheets
            v=np.bincount(lab[j][ok],ar[j][ok],minlength=16)
            if v.max()>K.get('panel',.9)*v.sum(): out[j]=v.argmax()
            else: out[j[~ok]]=v.argmax()
            continue
        _,z=kd.query(c[j],k=6); v=np.bincount(L[z].ravel(),minlength=16); lb=v.argmax()
        if lb==HOOD: lb=REST if P[j][...,2].min()<cowl+.12 else FRONT if P[j][...,2].max()>zf-.32 and P[j][...,1].mean()<P[lab==HOOD][...,1].max()-.10 else HOOD      # wipers stay, the grille goes with the bumper
        out[j]=lb
    # a skin that is cut through at its gaps: every painted sheet between them is one part, its lips at the wheel arches too. sheets: (part or parts that may be on it, a point on it, from which z on)
    own=paint.copy() if K.get('trust') else np.zeros(n,bool)                                                    # trust: the gaps of the model are complete dark lines, so what is painted keeps what the flood says
    if K.get('sheets'):
        sh=pieces(P,paint); pk=np.flatnonzero(paint); ps=tree(P[pk])
        for l_,x_,y_,z_,*from_ in K['sheets']:
            for s in(1,-1):
                h=ps.find_nearest(Vector((x_*s,y_,z_)),.06)                                          # the driver's door is not in the body
                if h[0] is None: continue
                j=sh==sh[pk[h[2]]]; own|=j
                if type(l_) is tuple: out[j&~np.isin(out,l_)]=l_[0]
                else: out[j&(abs(c[:,2])>(from_[0] if from_ else 0))]=l_
    # the insides of the wheel arches stay, and so does the floor
    for w in W: rr=np.hypot(c[:,1]-w[1],c[:,2]-w[2]); out[~own&(rr<R*1.50)&(np.sign(c[:,0])==np.sign(w[0]))&(abs(c[:,0])<abs(w[0])+.06)&(abs(c[:,0])>.42)&(abs(f[:,0])<.8)&((rr<R*1.3)|(c[:,1]<w[1]+R*.6))&((out==FRONT)|(out==BACK))]=REST
    keep=own if K.get('trust') else own&False; out[~keep&(abs(f[:,1])>.7)&(c[:,1]<.33)&(c[:,2]<zf-.32)&(c[:,2]>zr+.32)]=REST; out[~keep&(out==FRONT)&(c[:,2]<W[0][2]+R*K.get('nose',.75))]=REST; out[(out==DOORR)&(c[:,0]<.35)]=REST; out[~keep&(out==BACK)&(c[:,2]>W[2][2]-R*K.get('tail',.75))]=REST; out[out<0]=REST
    # sheets behind the bumpers are not part of them; the strip under the rear window belongs to the boot lid
    y1=np.percentile(P[out==FRONT][...,1],60) if (out==FRONT).any() else 0; out[~keep&(out==FRONT)&(abs(f[:,1])>.6)&(c[:,2]<zf-.27)&(abs(c[:,0])<abs(W[0][0])-.02)]=COVER; out[~keep&(out==BACK)&(abs(f[:,1])>.6)&(c[:,2]>zr+.27)&(abs(c[:,0])<abs(W[0][0])-.02)]=COVER
    deep=~paint&~lamp&(abs(c[:,0])<abs(W[0][0])-.06); out[(out==FRONT)&deep&(c[:,2]<zf-.36)]=COVER; out[(out==BACK)&deep&(c[:,2]>zr+.36)]=COVER          # and neither are the linings of the wheel arches
    if rb[2]-zr>.3: bt=P[out==BOOT].reshape(-1,3); xb=np.percentile(abs(bt[:,0]),90)-.04; out[(out==REST)&(c[:,2]<rb[2]+.05)&(c[:,2]>bt[:,2].max()-.14)&(abs(c[:,0])<xb)&(c[:,1]>bt[:,1].max()-.14)&(P[...,1].max(1)<rb[1]+.03)]=BOOT
    for k,w in K.get('wide',{}).items(): out[(out==k)&(abs(c[:,0])>w)]=REST
    if K.get('fine'): comp=pieces(P)
    for k,lo_,hi_ in K.get('whole',()):                                                                 # every loose piece that lies completely in this box, lamps too (a light band across the boot lid)
        for z in np.unique(comp[((c>lo_)&(c<hi_)).all(1)]): j=comp==z; out[j]=k if ((P[j]>np.array(lo_))&(P[j]<np.array(hi_))).all() else out[j]
    for k,lo_,hi_,only,*o in K.get('zones',()): q=np.abs(c*[1,0,0])+c*[0,1,1]; out[((q>=lo_)&(q<=hi_)).all(1)&np.isin(out,only)&~(lamp&(k!=REST)&(not(o and o[0])))&~(paint&(len(o)>1 and o[1]))&~(~paint&(len(o)>2 and o[2]))]=k          # and: lamps too, only what is not painted (the bowls of the lamps), only what is painted
    if K.get('trims'):                                                                                     # loose black trim (the frame round a rear window) that belongs to one part completely
        sh=pieces(P,~paint); pk=np.flatnonzero(~paint&~lamp); ps=tree(P[pk])
        for l_,x_,y_,z_ in K['trims']:
            for s in(1,-1):
                h=ps.find_nearest(Vector((x_*s,y_,z_)),.04)
                if h[0] is not None: out[sh==sh[pk[h[2]]]]=l_
    # a second painted sheet close under the hood would show as white teeth over the engine
    if (out==HOOD).any():
        h=P[out==HOOD]; th=tree(h); z0,z1=h[...,2].min(),h[...,2].max()
        for k in np.flatnonzero((out==REST)&paint&(c[:,2]>z0-.05)&(c[:,2]<z1)&(abs(c[:,0])<.8)):
            if th.ray_cast(Vector(c[k]+[0,.003,0]),Vector((0,1,0)),.03)[0] is not None: out[k]=COVER
    return out,comp,c,f,ar,cowl
def tailgate(lid,window):
    """is the rear window in one door with the lid (also in the game: CarPieceBuilder.Hatch)"""
    if not len(lid) or not len(window): return False
    return bool(window[...,1].max()<lid[...,1].max()+.03 or (np.ptp(window[...,1])>np.ptp(window[...,2])*.8 and window[...,2].min()<(lid[...,2].min()+lid[...,2].max())/2+.02))
def salon(f):
    """every triangle of the inside, Unity axes"""
    if not os.path.exists(f): return np.zeros((0,3,3))
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); bpy.context.view_layer.update(); return np.concatenate([U(read(o)[0]) for o in bpy.data.objects if o.type=='MESH' and o.name.startswith(('Interior','DoorCard'))])
def share(P,ask,extra=()):
    """how much of the asked triangles is seen from outside of the closed car: the part of all looks that gets there"""
    Q=np.concatenate([P,*extra]); t=tree(Q); F=-np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]); D=np.array([(math.cos(e)*math.sin(a),math.sin(e),math.cos(e)*math.cos(a)) for e in(-.1,.15,.45,.8,1.2) for a in np.arange(0,6.28,.524)]+[(0,1,0)]); r=[]
    for k in ask:
        n=F[k]/max(np.linalg.norm(F[k]),1e-12); m=P[k].mean(0); ds=D[D@n>.02]; free=0
        for q in(m,*(m*.25+P[k]*.75)):
            for d in ds:
                o=q+n*8e-4
                for _ in range(6):
                    h=t.ray_cast(Vector(o),Vector(d),8)
                    if h[0] is None: free+=1; break
                    if any(F[j[2]]@d>0 for j in t.find_nearest_range(h[0],6e-4)): break
                    o=np.array(h[0])+d*8e-4
        r.append(free/max(1,4*len(ds)))
    return np.array(r)
def straight(P,ask,extra=()):
    """the same for somebody who stands behind or in front of the car: the bowl of a lamp is deep, from most sides its edge hides it"""
    Q=np.concatenate([P,*extra]); t=tree(Q); F=-np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]); r=[]
    for k in ask:
        n=F[k]/max(np.linalg.norm(F[k]),1e-12); m=P[k].mean(0); free=0; ds=[d for d in np.array([(a,b,math.copysign(math.sqrt(1-a*a-b*b),m[2])) for a in(-.3,0,.3) for b in(-.05,.15,.35)]) if d@n>.02]
        for q in(m,*(m*.25+P[k]*.75)):
            for d in ds:
                o=q+n*8e-4
                for _ in range(6):
                    h=t.ray_cast(Vector(o),Vector(d),8)
                    if h[0] is None: free+=1; break
                    if any(F[j[2]]@d>0 for j in t.find_nearest_range(h[0],6e-4)): break
                    o=np.array(h[0])+d*8e-4
        r.append(free/max(1,4*len(ds)))
    return np.array(r)
def sheetwise(P,ask,v):
    """one answer for each smooth sheet of the asked triangles instead of teeth"""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    if len(ask)<2: return v
    Q=P[ask]; F=np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]); a=np.linalg.norm(F,axis=1)+1e-12; F/=a[:,None]; _,w=np.unique(np.round(Q.reshape(-1,3)/4e-4).astype(np.int64),axis=0,return_inverse=True); w=w.reshape(-1,3); E=collections.defaultdict(list)
    for k,t in enumerate(w):
        for x,y in((0,1),(1,2),(2,0)): E[tuple(sorted((int(t[x]),int(t[y]))))].append(k)
    e=np.array([(q[0],r) for q in E.values() for r in q[1:] if F[q[0]]@F[r]>.85] or [(0,0)]); c=connected_components(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(len(ask),)*2),directed=False)[1]
    return (np.bincount(c,v*a)/np.bincount(c,a))[c]
def unseen(P,ask,extra,limit):
    """which of them nobody misses: seen from less than this part of all sides, and not from straight behind or in front either"""
    ask=np.asarray(ask); v=sheetwise(P,ask,share(P,ask,extra)); k=v<limit; k[k]=sheetwise(P,ask[k],(straight(P,ask[k],extra)>.25)*1.)<.10; return k
def buried(P,ask,extra=()):
    """which of the asked triangles nobody can see from outside of the closed car (backs are not drawn, windows are looked through)"""
    Q=np.concatenate([P,*extra]); t=tree(Q); F=-np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]); D=[(math.cos(e)*math.sin(a),math.sin(e),math.cos(e)*math.cos(a)) for e in(-.1,.15,.45,.8,1.2) for a in np.arange(0,6.28,.524)]+[(0,1,0)]; r=[]
    for k in ask:
        L=np.linalg.norm(F[k]); n=F[k]/max(L,1e-12); m=P[k].mean(0); free=False
        for q in(m,*(m*.25+P[k]*.75)):
            for d in D:
                if n@np.array(d)<.02 or d[2]*m[2]<-.3: continue                                  # not through the cabin: there the dashboard or the back seat is in the way
                o=q+n*8e-4
                for _ in range(6):
                    h=t.ray_cast(Vector(o),Vector(d),8)
                    if h[0] is None: free=True; break
                    if any(F[j[2]]@np.array(d)>0 for j in t.find_nearest_range(h[0],6e-4)): break                  # front and back of a sheet often lie in one place
                    o=np.array(h[0])+np.array(d)*8e-4
                if free: break
            if free: break
        if not free: r.append(k)
    return np.array(r,int)
def mirrors(P,lab,part,mir,ci,glass,box=None):
    """what stands out beside the front of the window is the mirror (glass = the window of this door)"""
    on=lab==part; c=P.mean(1); s=np.sign(np.median(c[on][:,0])); belt,front=glass[...,1].min(),glass[...,2].max(); a=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1); low=on&(c[:,1]<belt-.13)&(c[:,1]>belt-.6)
    o=np.sort(s*P[low][...,0].ravel()); skin=o[int(len(o)*.97)] if len(o) else .7; near=on&(c[:,2]>front-.48)&(c[:,2]<front+.25)&(c[:,1]>belt-.16)&(c[:,1]<belt+.42); far=near&(s*c[:,0]>skin-.012*(c[:,1]>belt-.02))&(s*P[...,0].max(1) if s>0 else -P[...,0].min(1)).__gt__(skin)
    if box: q=c*[s,1,1]; here=on&((q>box[0])&(q<box[1])).all(1); far=here if len(box)>2 else far|here          # a mirror that is one piece with the door; a third value: nowhere else
    if not far.any(): return lab
    for k in np.unique(ci[near]):
        j=on&(ci==k)
        if a[j].sum()>1e-6 and a[j&far].sum()>.34*a[j].sum() and a[j].sum()<.7: far|=j
    q=P[far].reshape(-1,3)
    if (s*q[:,0]).max()-skin<.06 and not(box and len(box)>2): return lab
    lab=lab.copy(); lab[far]=mir; lo,hi=q.min(0)-.012,q.max(0)+.012                       # and loose pieces that lie completely in its box
    for k in np.unique(ci[(lab==REST)&((c>lo)&(c<hi)).all(1)]):
        j=ci==k
        if ((P[j]>lo)&(P[j]<hi)).all() and s*P[j][...,0].max()>skin-.01 if s>0 else ((P[j]>lo)&(P[j]<hi)).all() and -P[j][...,0].min()>skin-.01: lab[j]=mir
    return lab
def frame(P,lab,door,glass,not_=None):
    """the window frame of the right door: what lies where the driver's door has its frame, in the mirror"""
    m=np.array([-1.,1.,1.]); belt=glass[...,1].min(); t=tree(door[door.mean(1)[:,1]>belt-.05]*m); c=P.mean(1); p=np.concatenate([P,c[:,None]],1)
    for k in np.flatnonzero((lab==REST)&(True if not_ is None else ~not_)&(c[:,0]>.4)&(c[:,1]>belt-.02)&(P[...,2].max(1)<glass[...,2].max()+.35)&(P[...,2].min(1)>glass[...,2].min()-.2)):
        if all(t.find_nearest(Vector(q),.022)[0] is not None for q in p[k]): lab[k]=DOORR
def windows(G,D,roof=None):
    """which window: every piece of glass by where it is and where it looks (D = window of the driver's door, the right one is its mirror picture)"""
    dz=D[...,2].min(),D[...,2].max()
    c,f,ar,a,b,cost,comp=graph((G,G*0+1,None,np.ones((len(G),3,4)))); f=np.cross(G[:,1]-G[:,0],G[:,2]-G[:,0]); lab=np.zeros(len(G),int)
    for k in np.unique(comp):
        j=np.flatnonzero(comp==k); q=G[j].reshape(-1,3); lo,hi=q.min(0),q.max(0); m=(lo+hi)/2; n=abs(f[j]).sum(0); n/=np.linalg.norm(n)+1e-12
        if abs(q[:,0]).min()<.12 and roof: lab[j]=np.where(c[j][:,2]>roof[0],WINF,np.where(c[j][:,2]<roof[1],WINB,REST))                          # a roof of glass stays
        elif abs(q[:,0]).min()<.12: lab[j]=REST if n[1]>.97 or (n[1]>.9 and lo[1]>G[...,1].max()-.12) else WINF if m[2]>0 else WINB       # over the middle of the car
        elif ar[j].sum()<.012 or hi[1]<G[...,1].max()-.5: lab[j]=REST                                                                          # glass of a lamp
        elif m[0]<0: lab[j]=WINL
        else: lab[j]=np.where(c[j][:,2]>dz[0]-.012,WINDR,WINR) if min(hi[2],dz[1])-max(lo[2],dz[0])>.3 else WINR
    return lab
def follow(P,ref,lab):
    """parts of a simpler body: what is nearest on the near one, most of three places in each triangle"""
    t=tree(ref); W=((1/3,1/3,1/3),(.7,.15,.15),(.15,.7,.15),(.15,.15,.7)); r=np.zeros((len(P),len(W)),int)
    for j,w in enumerate(W):
        for k,x in enumerate(np.tensordot(P,np.array(w),((1,),(0,)))): h=t.find_nearest(Vector(x),.25); r[k,j]=lab[h[2]] if h[0] is not None and lab[h[2]]!=COVER else REST
    return np.array([np.bincount(q,minlength=17).argmax() for q in r])
def give(X,lab): q=np.asarray(lab); q=np.where(q==REST,ALWAYS,np.where(q==COVER,0,q)); C=X[3].copy(); C[...,3]=((q*16+8)/255.)[:,None]; return X[0],X[1],X[2],C
# ------------------------------------------------------------------ what is behind the panels
def cell(A,M,rgb,paint=0,metal=0,smooth=.4):
    """the place in the row of plain colours that is most like this"""
    b=(9,None)
    for k in range(32):
        a,m=A[-16,k*32+16,:3]/255.,M[-16,k*32+16]/255.; d=np.abs(a-np.array(rgb)).sum()*(0 if paint and m[0]>.5 else 1)+2*abs(m[0]-paint)+.7*abs(m[1]-metal)+.25*abs(m[3]-smooth)+2*m[2]
        if d<b[0]: b=(d,k)
    return b[1]
class Kit:
    """flat pieces with their colour and shade; Unity axes"""
    def __init__(s,cells): s.P=[]; s.N=[]; s.T=[]; s.C=[]; s.cells=cells
    def quad(s,p,col,ao,face=None,n=None):
        """four corners (or a grid row), shade per corner; turned towards face"""
        p=np.array(p,float); ao=np.full(4,ao) if np.isscalar(ao) else np.array(ao,float); f=np.cross(p[1]-p[0],p[2]-p[0])+np.cross(p[2]-p[0],p[3]-p[0]); f/=max(1e-9,np.linalg.norm(f)); q=[(0,1,2),(0,2,3)]
        if face is not None and f@(np.array(face,float)-p.mean(0))<0: q=[(0,2,1),(0,3,2)]; f=-f
        u=((s.cells[col]*32+16)/1024,16/1024)
        for t in q:
            t=list(t); s.P.append(p[t]); s.N.append(np.tile(f,(3,1)) if n is None else np.array(n,float)[t]); s.T.append(np.tile(u,(3,1))); s.C.append(np.stack([ao[t],np.full(3,.30),np.full(3,8/255.),np.ones(3)],1))
    def box(s,lo,hi,col,ao=(.25,.8),top=None,skip=''):
        """ao: shade at the bottom and at the top"""
        x0,y0,z0=lo; x1,y1,z1=hi; m=(np.array(lo)+np.array(hi))/2; a,b=ao; o=lambda *q: 2*np.array(q)-m
        F=dict(t=((x0,y1,z0),(x1,y1,z0),(x1,y1,z1),(x0,y1,z1)),f=((x0,y0,z1),(x1,y0,z1),(x1,y1,z1),(x0,y1,z1)),b=((x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0)),l=((x0,y0,z0),(x0,y0,z1),(x0,y1,z1),(x0,y1,z0)),r=((x1,y0,z0),(x1,y0,z1),(x1,y1,z1),(x1,y1,z0)))
        for k,q in F.items():
            if k in skip: continue
            c=np.mean(q,0); s.quad(q,(top or col) if k=='t' else col,b if k=='t' else (a,a,b,b),face=2*c-m)
    def tube(s,pts,r,col,n=6,ao=.6):
        pts=np.array(pts,float); a=np.arange(n)*2*math.pi/n; L=[]
        for i,p in enumerate(pts):
            d=pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]; d/=np.linalg.norm(d); u=np.cross(d,(0,1,0) if abs(d[1])<.9 else (1,0,0)); u/=np.linalg.norm(u); v=np.cross(d,u); L.append(p+r*(np.cos(a)[:,None]*u+np.sin(a)[:,None]*v))
        for i in range(len(pts)-1):
            for j in range(n):
                k=(j+1)%n; m=(pts[i]+pts[i+1])/2; q=(L[i][j],L[i][k],L[i+1][k],L[i+1][j]); nn=[(L[i][j]-pts[i])/r,(L[i][k]-pts[i])/r,(L[i+1][k]-pts[i+1])/r,(L[i+1][j]-pts[i+1])/r]; c=np.mean(q,0); s.quad(q,col,[ao*(.62+.38*x[1]) for x in nn],face=2*c-m,n=nn)
    def drum(s,c,r,h,col,cap=None,n=10,ao=.6):
        """standing cylinder"""
        a=np.arange(n)*2*math.pi/n; c=np.array(c,float); e=np.stack([np.cos(a),0*a,np.sin(a)],1)
        for j in range(n):
            k=(j+1)%n; q=(c+r*e[j],c+r*e[k],c+r*e[k]+(0,h,0),c+r*e[j]+(0,h,0)); s.quad(q,col,(ao*.5,ao*.5,ao,ao),face=c+e[j]*9,n=(e[j],e[k],e[k],e[j])); s.quad((c+(0,h,0),c+r*e[j]+(0,h,0),c+r*e[k]+(0,h,0),c+(0,h,0)),cap or col,ao,face=c+(0,9,0))
    def out(s):
        P=np.array(s.P); ok=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1)>1e-7; return back(P[ok])[:,::-1],back(np.array(s.N)[ok])[:,::-1],np.array(s.T)[ok][:,::-1],np.array(s.C)[ok][:,::-1]
def inner(i,P,lab,J,A,M,cowl,S=None,lamps=None):
    """engine bay, radiator, beams behind the bumpers, floor of the boot: shown once something in front of it is gone"""
    c=lambda *a,**k: cell(A,M,*a,**k); K=Kit(dict(paint=c((1,1,1),paint=1,smooth=.8),dark=c((.06,.06,.06),smooth=.35),rubber=c((.03,.03,.03),smooth=.15),alu=c((.55,.55,.55),metal=1,smooth=.5),steel=c((.30,.30,.30),metal=.8,smooth=.45),grey=c((.35,.33,.30),smooth=.3),red=c((.45,.03,.03),smooth=.6)))
    W=[np.array([v['x'],v['y'],v['z']]) for v in J['wheels']]; R=J['wheelRadius']; zf,zr=J['boundsMax']['z'],J['boundsMin']['z']; t=tree(P)
    def down(x,z,y=2.2,d=(0,-1,0)): h=t.ray_cast(Vector((x,y,z)),Vector(d),3); return h[0][1] if h[0] is not None else None
    fr=P[lab==FRONT].reshape(-1,3); face=lambda x,y: (lambda h: h[0][2] if h[0] is not None else zf-.1)(t.ray_cast(Vector((x,y,zf+1)),Vector((0,0,-1)),2)); yb=.5*(np.percentile(fr[:,1],15)+np.percentile(fr[:,1],85)) if len(fr) else .5; yb=float(np.clip(yb,.42,.56)); nose=lambda x: min(face(x,yb+.03),face(x,yb-.05),face(x,yb+.10))
    hood=P[lab==HOOD]; lowest=lambda q,z: float(np.percentile(q[(abs(q[:,0])<.5)&(abs(q[:,2]-z)<.3)][:,1],1)) if ((abs(q[:,0])<.5)&(abs(q[:,2]-z)<.3)).any() else .2; within=[]
    # beam in front
    X=np.linspace(-.56,.56,7); B=[np.array([x,yb,nose(x)-.085-.02*(abs(x)>.5)]) for x in X]
    for a,b in zip(B,B[1:]):
        for y0,y1,o in((-.055,.055,0),):
            q=lambda p,y,z: p+np.array([0,y,z]); s_=[(q(a,y0,0),q(b,y0,0),q(b,y1,0),q(a,y1,0)),(q(a,y1,0),q(b,y1,0),q(b,y1,-.05),q(a,y1,-.05)),(q(a,y0,0),q(b,y0,0),q(b,y0,-.05),q(a,y0,-.05)),(q(a,y0,-.05),q(b,y0,-.05),q(b,y1,-.05),q(a,y1,-.05))]; m=(a+b)/2+np.array([0,0,-.025])
            for w,ao in zip(s_,(.8,.7,.4,.35)): K.quad(w,'alu',ao,face=2*np.mean(w,0)-m)
    if len(hood):
        h=hood.reshape(-1,3); hz0,hz1=h[:,2].min(),h[:,2].max(); hw=lambda z: (lambda q: np.percentile(abs(q[:,0]),97) if len(q) else .6)(h[abs(h[:,2]-z)<.12]); top=lambda x,z: (lambda q: (q if q is not None else .8)-.045)(down(x,z))
        zs=min(nose(.0),nose(.35),nose(-.35))-.21; z0=max(cowl-.02,hz0-.02); Z=np.linspace(z0,zs,7); xw=[max(.45,min(hw(z)-.035,abs(W[0][0])-.02)) for z in Z]; y0=float(np.clip(lowest(fr,zf)+.05,.27,.55)) if len(fr) else .27
        if lamps is not None: d_=(zs-z0)/6+.03; xw=[max(.40,min(beside(lamps,s,y0,9,z-d_,z+d_,x) for s in(1,-1))) for x,z in zip(xw,Z)]
        if S is not None:                                                # the frame of the radiator stays inside of a round nose
            out=lambda x,y: (lambda h: h[0][2] if h[0] is not None else 9)(t.ray_cast(Vector((x,y,zf+1)),Vector((0,0,-1)),2)); r=[x for x in np.arange(.40,xw[6]+.04,.02) if min(out(s_*x,y) for s_ in(1,-1) for y in np.arange(y0+.08,top(0,zs),.07))<zs+.075]; xw[6]=max(.42,min([xw[6]]+[x-.05 for x in r[:1]]))
        for s in(1,-1):
            for a in range(6):
                q=[(s*xw[a],y0,Z[a]),(s*xw[a+1],y0,Z[a+1]),(s*xw[a+1],top(s*(xw[a+1]-.02),Z[a+1]),Z[a+1]),(s*xw[a],top(s*(xw[a]-.02),Z[a]),Z[a])]; K.quad(q,'paint',(.12,.12,.55,.55),face=(0,.6,(Z[a]+Z[a+1])/2))
            if CAR[i].get('electric'): continue
            x=s*(xw[3]-.10); K.drum((x,.35,W[0][2]-.02),.105,top(x,W[0][2]-.02)-.37,'paint','rubber',ao=.6); K.drum((x,top(x,W[0][2]-.02)-.022,W[0][2]-.02),.035,.02,'steel',n=8,ao=.8)
        wall=lambda x: max(top(x*.97,z0+d) for d in(.03,.06,.10))       # not through the gap in front of the windscreen
        for a,b in zip(np.linspace(-xw[0],xw[0],5),np.linspace(-xw[0],xw[0],5)[1:]): K.quad([(a,y0,z0),(b,y0,z0),(b,wall(b),z0),(a,wall(a),z0)],'dark',(.15,.15,.6,.6),face=(0,.5,zf))
        if S is None: K.quad([(-xw[3],y0,z0),(xw[3],y0,z0),(xw[3],y0,zs+.10),(-xw[3],y0,zs+.10)],'rubber',.10,face=(0,9,z0))
        else:
            for a in range(6): K.quad([(-xw[a],y0,Z[a]),(xw[a],y0,Z[a]),(xw[a+1],y0,Z[a+1]),(-xw[a+1],y0,Z[a+1])],'rubber',.10,face=(0,9,z0))
        # radiator in its frame
        rx=min(.42,xw[6]-.10); ty=min(top(x,zs) for x in((0,rx) if S is None else (0,rx*.5,rx,xw[6],-rx*.5,-rx,-xw[6]))); K.box((-rx,y0+.06,zs-.035),(rx,ty-.075,zs+.025),'dark',(.25,.5))
        for k in range(9): y=y0+.09+(ty-.13-y0-.09)*k/8; K.quad([(-rx+.02,y,zs+.028),(rx-.02,y,zs+.028),(rx-.02,y+.016,zs+.028),(-rx+.02,y+.016,zs+.028)],'steel',.55,face=(0,y,9)); 
        K.box((-xw[6]-.03,ty-.075,zs-.045),(xw[6]+.03,ty-.02,zs+.035),'paint',(.5,.75)); K.box((-xw[6],y0-.02,zs-.03),(xw[6],y0+.06,zs+.03),'paint',(.3,.5))
        for s in(1,-1): K.box((min(s*rx,s*(xw[6]+.02)),y0+.06,zs-.03),(max(s*rx,s*(xw[6]+.02)),ty-.075,zs+.0),'paint',(.25,.6)); a=np.interp(.42,X[X>=0],[b[2] for b in B if b[0]>=-1e-6]); K.box((s*.42-.045,yb-.045,zs),(s*.42+.045,yb+.045,a-.04),'steel',(.35,.6))
        if CAR[i].get('electric'):                                      # no engine: a cover under the hood with a second boot in it
            L=zs-z0; row=[z0+.02,z0+.26*L,z0+.80*L,zs-.02]; tub=.36; col=lambda k: (-xw[min(6,int(round(6*(row[k]-z0)/L)))]+.02,-tub,0,tub,xw[min(6,int(round(6*(row[k]-z0)/L)))]-.02)
            for a in range(3):
                for b in range(4):
                    if a==1 and b in(1,2): continue
                    p=[(col(a)[b],row[a]),(col(a)[b+1],row[a]),(col(a+1)[b+1],row[a+1]),(col(a+1)[b],row[a+1])]; K.quad([(x,top(x,z),z) for x,z in p],'dark',(.55,.55,.7,.7),face=(0,9,row[a]))
            low=min(top(x,z) for x in(-tub,0,tub) for z in row[1:3])-.30; q=[(-tub,row[1]),(0,row[1]),(tub,row[1]),(tub,row[2]),(0,row[2]),(-tub,row[2])]; m=(0,low+.2,(row[1]+row[2])/2)
            for (x0,z_0),(x1,z_1) in zip(q,q[1:]+q[:1]): K.quad([(x0*.94,low,z_0),(x1*.94,low,z_1),(x1,top(x1,z_1),z_1),(x0,top(x0,z_0),z_0)],'dark',(.18,.18,.55,.55),face=m)
            K.quad([(-tub*.94,low,row[1]),(tub*.94,low,row[1]),(tub*.94,low,row[2]),(-tub*.94,low,row[2])],'rubber',(.2,.2,.32,.32),face=(0,9,m[2])); K.drum((xw[5]-.10,top(xw[5]-.10,row[2]+.04)+.002,row[2]+.04),.03,.02,'grey',n=8,ao=.9)
        if S is not None: hm=tree(hood); within.append(lambda c: (c[:,2]>z0-.14)&(c[:,2]<zs-.05)&(c[:,1]>y0-.06)&(abs(c[:,0])<np.interp(c[:,2],Z,xw)+.05)&np.array([hm.ray_cast(Vector(q-np.array([0,.004,0])),Vector((0,1,0)),.9)[0] is not None for q in c]))
        if not CAR[i].get('electric'):                                  # engine, gearbox, battery, filter, hoses
            L=zs-.06-z0; ez0,ez1=z0+.20*L,z0+.68*L; ey=min(top(x,z) for x in(-.25,0,.25) for z in(ez0,ez1))-.035; K.box((-.30,.34,ez0),(.20,ey-.10,ez1),'alu',(.15,.5)); K.box((-.27,ey-.10,ez0+.02),(.17,ey-.012,ez1-.03),'dark',(.4,.85)); K.box((-.20,ey-.012,(ez0+ez1)/2-.035),(.10,ey-.002,(ez0+ez1)/2+.035),'alu',(.8,.9)); K.drum((-.21,ey-.012,ez0+.06),.028,.02,'rubber',n=8,ao=.9)
            K.box((.20,.34,ez0+.05),(.40,ey-.22,ez1-.06),'steel',(.12,.4))
            for k in range(4): x=-.22+k*.105; K.tube([(x,ey-.13,ez1-.02),(x,ey-.10,ez1+.05),(x,ey-.20,ez1+.09)],.022,'dark',5,.6)
            bx=xw[4]-.27; by=min(top(bx,zs-.30),top(bx+.2,zs-.30),top(bx+.2,zs-.12))-.03; K.box((bx,by-.20,zs-.31),(bx+.21,by-.02,zs-.13),'dark',(.25,.7),'grey'); K.box((bx+.02,by-.02,zs-.29),(bx+.05,by-.004,zs-.26),'red',(.8,.9)); K.box((bx+.16,by-.02,zs-.29),(bx+.19,by-.004,zs-.26),'rubber',(.8,.9))
            fx=-xw[4]+.05; fy=min(top(fx,zs-.32),top(fx+.2,zs-.12),top(fx,zs-.12))-.03; K.box((fx,fy-.20,zs-.34),(fx+.23,fy,zs-.12),'dark',(.25,.75)); K.tube([(fx+.20,fy-.07,zs-.22),(fx+.29,fy-.05,zs-.20),(-.16,fy-.06,ez1+.02),(-.14,ey-.12,ez1-.06)],.034,'rubber',6,.6); K.tube([(rx-.08,ty-.10,zs-.04),(rx-.10,ty-.09,zs-.12),(.22,ey-.16,ez1-.02)],.022,'rubber',6,.6)
            wx=-xw[1]+.06; wy=min(top(wx,Z[1]),top(wx+.12,Z[1]+.1))-.03; K.box((wx,wy-.13,Z[1]-.03),(wx+.15,wy,Z[1]+.10),'grey',(.4,.8)); K.drum((wx+.07,wy,Z[1]+.03),.026,.018,'rubber',n=8,ao=.9)
    else: K.box((-.60,.32,B[3][2]-.16),(.60,.70,B[3][2]-.12),'paint',(.3,.6))
    # behind: beam, panel, floor of the boot
    br=P[lab==BACK].reshape(-1,3); tail=lambda x,y: (lambda h: h[0][2] if h[0] is not None else zr+.1)(t.ray_cast(Vector((x,y,zr-1)),Vector((0,0,1)),2)); yr=float(np.clip(.5*(np.percentile(br[:,1],15)+np.percentile(br[:,1],85)) if len(br) else .5,.42,.56)); zb=max(tail(x,yr+d) for x in(-.3,0,.3) for d in(-.05,.03))
    K.box((-.58,yr-.055,zb+.07),(.58,yr+.055,zb+.12),'steel',(.5,.75))
    for s in(1,-1): K.box((s*.42-.04,yr-.04,zb+.12),(s*.42+.04,yr+.04,zb+.21),'steel',(.35,.55))
    bt=P[lab==BOOT].reshape(-1,3)
    if len(bt):
        ys=max(yr+.08,bt[:,1].min()+.01); w=min(.60,np.percentile(abs(bt[:,0]),96)); zp=zb+.20; yl=float(np.clip(lowest(br,zr)+.05,.28,.6)) if S is not None and len(br) else .28; K.quad([(-w-.06,yl,zp),(w+.06,yl,zp),(w+.06,ys,zp),(-w-.06,ys,zp)],'paint',(.2,.2,.55,.55),face=(0,.5,-9)); K.box((-w,ys-.04,zp-.01),(w,ys,zp+.05),'dark',(.5,.75))
        z1=min(W[2][2]+.35,-.55); yf=ys-.16; sw=min(w,abs(W[2][0])-J['tyreWidth']*.5-.04)
        if S is not None: within.append(bootroom(K,P,lab,bt,S,J,W,R,t,yf,ys,zp,zr,lamps)); return K.out(),within
        K.quad([(-sw,yf,zp),(sw,yf,zp),(sw,yf,z1),(-sw,yf,z1)],'rubber',(.45,.45,.25,.25),face=(0,9,zp)); K.quad([(-w,yf,zp+.04),(w,yf,zp+.04),(w,ys,zp+.04),(-w,ys,zp+.04)],'dark',(.3,.3,.6,.6),face=(0,yf,9))
        if bt[:,1].max()<J['boundsMax']['y']-.25:                       # a boot of its own: walls, and the back of the seats
            yt=bt[:,1].max()-.06
            for s in(1,-1): K.quad([(s*sw,yf,zp),(s*sw,yf,z1),(s*(sw+.04),yt,z1),(s*(sw+.04),yt-.05,zp)],'dark',(.25,.2,.45,.55),face=(0,yf,zp))
            K.quad([(-sw-.03,yf,z1),(sw+.03,yf,z1),(sw+.03,yt,z1),(-sw-.03,yt,z1)],'dark',(.2,.2,.35,.35),face=(0,yf,zp))
    return K.out(),within
class Flat:
    """a part laid flat as its own picture (4 mm a dot), looked at along its mean normal: a clean outline without the teeth of the cut, and how high its skin is"""
    def __init__(s,T,skin=None,step=.004,way=None):
        F=-np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); w=np.array(way) if way is not None else (F if skin is None or not skin.any() else F[skin]).sum(0); w/=np.linalg.norm(w); u=np.cross((0,1,0) if abs(w[1])<.9 else (0,0,1),w); u/=np.linalg.norm(u); s.B=np.stack([u,np.cross(w,u),w]); s.step=step
        q=T@s.B.T; s.o=q.reshape(-1,3)[:,:2].min(0)-.08; n=np.ceil((q.reshape(-1,3)[:,:2].max(0)+.08-s.o)/step).astype(int)+1; C=np.zeros(n,bool); D=np.full(n,9.); E=np.full(n,-9.); L=np.ones(len(T),bool) if skin is None else skin; o_=F@w>.25*np.linalg.norm(F,axis=1); L,L2=L&o_,~L&o_          # the lowest painted layer: not the spare wheel on it
        for a,b,c,on,off in zip(*((q[:,k]-np.r_[s.o,0])/np.r_[step,step,1] for k in range(3)),L,L2):
            lo=np.floor(np.minimum(np.minimum(a,b),c)[:2]).astype(int); hi=np.ceil(np.maximum(np.maximum(a,b),c)[:2]).astype(int)+1; x,y=np.mgrid[lo[0]:hi[0],lo[1]:hi[1]]; d=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
            if abs(d)<1e-9: continue
            v=((x-a[0])*(c[1]-a[1])-(c[0]-a[0])*(y-a[1]))/d; t=((b[0]-a[0])*(y-a[1])-(x-a[0])*(b[1]-a[1]))/d; ok=(v>=-.02)&(t>=-.02)&(v+t<=1.02); C[lo[0]:hi[0],lo[1]:hi[1]]|=ok
            z=a[2]+v*(b[2]-a[2])+t*(c[2]-a[2])
            if on: g=D[lo[0]:hi[0],lo[1]:hi[1]]; g[ok]=np.minimum(g[ok],z[ok])
            elif off: g=E[lo[0]:hi[0],lo[1]:hi[1]]; g[ok]=np.maximum(g[ok],z[ok])                 # where nothing is painted (windows, a black roof, lamps): the outermost sheet
        m=C; r=lambda k: np.hypot(*np.mgrid[-k:k+1,-k:k+1])<=k+.3; m=ndimage.binary_fill_holes(ndimage.binary_closing(np.pad(m,9),r(4))); m=ndimage.binary_opening(m,r(5))[9:-9,9:-9]
        for g in(0,6,8,11,15):                                          # a lid of two sheets with a wide gap between them: closed a little more, until it is one
            j=ndimage.binary_fill_holes(ndimage.binary_closing(np.pad(m,g+1),r(g)))[g+1:-g-1,g+1:-g-1] if g else m; l,k=ndimage.label(j); z=ndimage.sum(j,l,range(1,k+1))
            if k<2 or np.sort(z)[-2]<.12*z.max(): break
        m=l==1+np.argmax(z)
        s.S=ndimage.gaussian_filter((ndimage.distance_transform_edt(m)-ndimage.distance_transform_edt(~m))*step,2.5)                                   # + inside, in metres
        k=D<8; D=np.where(~k&(E>-8),E,D); i=tuple(ndimage.distance_transform_edt(D>8,return_distances=False,return_indices=True)); s.D=ndimage.gaussian_filter(D[i],1.5); s.K=ndimage.gaussian_filter(k[i].astype(float),2.)
    def at(s,A,q): return ndimage.map_coordinates(A,((q-s.o)/s.step).T,order=1,mode='nearest')
    def where(s,P):
        """how far inside of the outline, and how high over the skin of the part"""
        q=np.asarray(P)@s.B.T; return s.at(s.S,q[:,:2]),q[:,2]-s.at(s.D,q[:,:2])
    def up(s,q,drop): return np.c_[q,s.at(s.D,q)-drop]@s.B
    def line(s,every=.03):
        """points along the clean outline with the direction inwards, loop by loop"""
        import contourpy
        for l in contourpy.contour_generator(z=s.S.T).lines(0.):
            l=l*s.step+s.o; d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(l,axis=0),axis=1))]
            if d[-1]<.6: continue
            e=np.linspace(0,d[-1],int(d[-1]/every)+1); q=np.stack([np.interp(e,d,l[:,k]) for k in(0,1)],1); h=.006; g=np.stack([s.at(s.S,q+np.array(v)*h)-s.at(s.S,q-np.array(v)*h) for v in((1,0),(0,1))],1); g/=np.maximum(np.linalg.norm(g,axis=1)[:,None],1e-9)
            soft=lambda v: ndimage.gaussian_filter1d(ndimage.median_filter(v,9,mode='wrap'),2.,mode='wrap'); h=s.at(s.D,q+g*.006); yield q,np.stack([soft(g[:,0]),soft(g[:,1])],1),soft(h),soft((s.at(s.D,q+g*.036)-h)/.03)
def flange(K,f,dark=lambda p,d: False,wide=.045,out=.012,drop=.006,skin=None):
    """the painted edge of the opening under a lid: it hides the teeth of the cut. skin: what is seen from outside, the edge has to stay under it"""
    def under(Q,low):
        if skin is None: return Q
        w=Vector(f.B[2]); e=np.zeros(len(Q))
        for k,q in enumerate(Q): h=skin.ray_cast(Vector(q)+w*.10,-w,.20); e[k]=max(0.,low+h[3]-.10) if h[0] is not None else 0.                      # h[3]-.10: how far the skin is under this point
        m=ndimage.maximum_filter1d(e,3,mode='wrap'); return Q-np.maximum(m,ndimage.gaussian_filter1d(m,1.5,mode='wrap'))[:,None]*f.B[2]
    for q,g,h,t in f.line():
        r=1/np.sqrt(1+t*t)[:,None]; up=(np.c_[-g*t[:,None],np.ones(len(q))]*r)@f.B; on=lambda d,low: np.c_[q+g*r*d,h+(d*r*t[:,None])[:,0]]@f.B-up*low; A,B,C=under(on(-out,drop),drop),under(on(wide*.5,drop+.002),drop+.002),under(on(wide,drop+.012),drop+.006); inw=(np.c_[g,t]*r)@f.B; lip=up*.8+inw*.6; lip/=np.linalg.norm(lip,axis=1)[:,None]
        bare=ndimage.median_filter((f.at(f.K,q+g*.010)<.5).astype(int),5,mode='wrap')                # beside a lamp or a black roof the edge is black too
        for k in range(len(q)-1):
            col='dark' if bare[k] or dark(B[k],inw[k]) else 'paint'; K.quad([A[k],A[k+1],B[k+1],B[k]],col,(.62,.62,.66,.66),face=B[k]+up[k],n=[up[k],up[k+1],up[k+1],up[k]]); K.quad([B[k],B[k+1],C[k+1],C[k]],col,(.66,.66,.40,.40),face=B[k]+up[k],n=[up[k],up[k+1],lip[k+1],lip[k]])
def clean(X,lab,part,f,paint,lamp):
    """cuts the skin along the clean outline: what lies inside belongs to the part, what lies outside to the body"""
    far=lambda P: tuple(v.reshape(-1,3) for v in f.where(P.reshape(-1,3))); skin=lambda lab,paint,lamp: np.isin(lab,(REST,FRONT,BACK,part))&paint&~lamp
    d,h=far(X[0]); trim=np.isin(lab,(REST,part))&~paint&~lamp&(abs(h).max(1)<.04)&(d.max(1)>.025)&(d.min(1)<-.006); X,lab,paint,lamp,trim=split(X,trim|(skin(lab,paint,lamp)&(abs(h).max(1)<.05)&(abs(d).min(1)<.06)),d,None,(lab,paint,lamp,trim))
    d,h=far(X[0]); F=np.cross(X[0][:,1]-X[0][:,0],X[0][:,2]-X[0][:,0]); flat=abs(F@f.B[2])<.45*np.linalg.norm(F,axis=1); X,lab,paint,lamp,trim=split(X,flat&np.isin(lab,(REST,FRONT,BACK))&paint&~lamp&(h.max(1)<.05)&(h.min(1)>-.40)&(d.min(1)>-.25),d,None,(lab,paint,lamp,trim))
    d,h=f.where(X[0].mean(1)); F=np.cross(X[0][:,1]-X[0][:,0],X[0][:,2]-X[0][:,0]); flat=abs(F@f.B[2])<.45*np.linalg.norm(F,axis=1); lab[flat&np.isin(lab,(REST,FRONT,BACK))&paint&~lamp&(d>0)&(d<.10)&(h<.004)&(h>-.25)]=COVER
    k=(trim|skin(lab,paint,lamp))&(abs(h)<np.where(trim,.045,.030)); a=k&(lab!=part)&(d>0)&(abs(h)<np.where(trim,.045,.014)); b=k&(lab==part)&(d<0)&(d>-.06); lab[a]=part; lab[b]=REST; return X,lab,paint,lamp,int(a.sum()+b.sum())
def beside(L,s,y0,y1,z0,z1,x):
    """how far out a wall may stand here without going through a lamp: L = the corners of the lamps"""
    if L is None: return x
    k=(L[:,0]*s>.25)&(L[:,1]>y0)&(L[:,1]<y1)&(L[:,2]>z0)&(L[:,2]<z1); return min(x,(L[k,0]*s).min()-.018) if k.any() else x
def bootroom(K,P,lab,bt,S,J,W,R,t,yf,ys,zp,zr,L=None):
    """the boot: walls that follow the skin and end exactly at the edge of the lid, a floor, and the back of the seats if the salon does not close itself. S = the salon. returns: is this place in it?"""
    sal=tree(S) if len(S) else None; zw=abs(W[2][0])-J['tyreWidth']*.5-.05; own=bt[:,1].max()<J['boundsMax']['y']-.25; tail=bt[bt[:,2]<bt[:,2].min()+.55]
    far=[h[0][2] for x in(-.4,-.2,0,.2,.4) for y in(.62,.74,.86) for h in(sal.ray_cast(Vector((x,y,zp+.10)),Vector((0,0,1)),1.6),) if h[0] is not None] if sal else []
    z1=float(np.median(far))+.03 if len(far)>7 else min(W[2][2]+.35,-.55)
    belt=min(np.percentile(S[...,1][abs(S[...,2]-(zp+z1)/2)<.3],99) if len(S) else 9,bt[:,1].max()) ; n,m=8,6; q=abs(bt*[1,0,0])+bt*[0,1,1]
    def edge(y):                                                        # the lid's side edge at this height: on its rear face
        h=q[(abs(q[:,1]-y)<.045)&(q[:,2]<bt[:,2].min()+.60)]
        if not len(h): h=q[np.argsort(abs(q[:,1]-y))[:12]]
        k=h[:,0].argmax(); return h[k,0]+.004,h[k,2]+.012
    def rim(z):                                                         # and on its top, for a boot of its own
        h=q[(abs(q[:,2]-z)<.05)&(q[:,1]>bt[:,1].max()-.20)]; 
        if not len(h): h=q[(q[:,1]>bt[:,1].max()-.20)]; h=h[np.argsort(abs(h[:,2]-z))[:12]]
        k=h[:,0].argmax(); return h[k,0]+.004,h[k,1]-.008
    top_=max(ys+.1,(bt[:,1].max() if own else min(bt[:,1].max(),shelfline(S,zp,z1)))-.01); rear=np.array([edge(max(y,ys+.01)) for y in np.linspace(yf,top_,m)]); skin={}
    def wall(s,y,z):
        h=t.ray_cast(Vector((s*2,y,z)),Vector((-s,0,0)),2); x=abs(h[0][0])-.03 if h[0] is not None else zw
        r=math.hypot(y-W[2][1],z-W[2][2]); return min(x,zw) if r<R+.10 else max(min(x,1.1),.35)
    V={}
    for s in(1,-1):
        g=np.zeros((n+1,m,3))
        for a in range(n+1):
            for b in range(m):
                v=b/(m-1); zb=rear[b,1] if a==n else min(rear[b,1]+.03,zp+.06)
                z=z1+(zb-z1)*(a/n if a<n else 1.); hi=rim(z)[1] if own else top_; y=yf+(min(hi,top_)-yf)*v
                x=rear[b,0] if a==n else beside(L,s,y-(top_-yf)/(m-1)-.02,y+(top_-yf)/(m-1)+.02,z-(z1-zp)/n-.03,z+(z1-zp)/n+.03,wall(s,y,z))
                if b==m-1 and own and a<n: x=min(x+.03,rim(z)[0])
                g[a,b]=(s*x,y,z)
        # no wall may stand in the opening: what comes closer to the middle than the lid's edge only where the wheel is
        V[s]=g
        for a in range(n):
            for b in range(m-1):
                o=(.22+.30*b/(m-1))*(.7+.5*a/n); u=(.22+.30*(b+1)/(m-1))*(.7+.5*a/n); K.quad([g[a,b],g[a+1,b],g[a+1,b+1],g[a,b+1]],'dark',(o,o*1.1,u*1.1,u),face=(0,(yf+top_)/2,(z1+zp)/2))
    for a in range(n): K.quad([V[-1][a,0],V[1][a,0],V[1][a+1,0]*[1,1,1],V[-1][a+1,0]],'rubber',(.25+.2*a/n,)*2+(.27+.2*a/n,)*2,face=(0,9,V[1][a,0,2]))
    for b in range(m-1): K.quad([V[-1][0,b],V[1][0,b],V[1][0,b+1],V[-1][0,b+1]],'dark',(.2+.12*b/m,)*4,face=(0,yf,zp))
    if own:                                                             # a dark ceiling under the shelf of the salon, from the front edge of the lid to the seats
        r=[]; u=bt[bt[:,1]>bt[:,1].max()-.20]; c=S.reshape(-1,3) if len(S) else np.zeros((0,3)); c=c[(c[:,2]<z1-.02)&(c[:,2]>bt[:,2].min())&(c[:,1]>bt[:,1].max()-.22)&(abs(c[:,0])<.7)]; low=(float(np.percentile(c[:,1],2)) if len(c)>9 else bt[:,1].max()-.03)-.014
        for x in np.linspace(-1,1,9)*(V[1][0,m-1,0]-.005): k=abs(u[:,0]-x)<.07; h=u[k] if k.any() else u[np.argsort(abs(u[:,0]-x))[:9]]; h=h[h[:,2].argmax()]; r.append(((x,h[1]-.016,h[2]-.012),(x,min(low,h[1]-.03),h[2]+.004),(x,low,z1-.004)))
        for a,b in zip(r,r[1:]): K.quad([a[0],b[0],b[1],a[1]],'dark',(.55,.55,.40,.40),face=(0,low,zp-1)); K.quad([a[1],b[1],b[2],a[2]],'dark',(.40,.40,.18,.18),face=(0,yf-1,zp))
    K.quad([(-rear[0,0],yf,zp+.045),(rear[0,0],yf,zp+.045),(rear[0,0],ys,zp+.045),(-rear[0,0],ys,zp+.045)],'dark',(.3,.3,.6,.6),face=(0,yf,9))
    xs=lambda z: np.interp(z,V[1][::-1,2,2],V[1][::-1,1:4,0].max(1)) if V[1][0,2,2]>V[1][-1,2,2] else V[1][:,2,0].max()
    return lambda c: (c[:,2]<z1+.03)&(c[:,2]>zp-.02)&(abs(c[:,0])<np.array([xs(z) for z in c[:,2]])+.03)&(c[:,1]>yf-.20)&(c[:,1]<top_-.015)
def shelfline(S,zp,z1):
    """how high the walls of a boot go in a car with a tailgate: to the shelf behind the seats"""
    c=S.mean(1); n=np.cross(S[:,1]-S[:,0],S[:,2]-S[:,0]); a=np.linalg.norm(n,axis=1); flat=(abs(n[:,1])>.9*a)&(c[:,2]<z1+.05)&(c[:,2]>zp-.1)&(c[:,1]>.6)&(c[:,1]<1.35)
    if a[flat].sum()<=.10: return 9.
    y,v=c[flat][:,1],a[flat]; k=np.argsort(y); return float(y[k][np.searchsorted(np.cumsum(v[k]),v.sum()/2)])
def shelf(P,G,A,M,z0):
    """a strongly bent windscreen leaves its corners far behind the wall of the engine bay: a dark cover from its lower edge to that wall, seen once the hood is gone"""
    K=Kit(dict(dark=cell(A,M,(.06,.06,.06),smooth=.35))); g=G[(G[...,2].min(1)>0)&(G[...,1].min(1)>.6)]; _,w=np.unique(np.round(g.reshape(-1,3)/5e-4).astype(int),axis=0,return_inverse=True); w=w.reshape(-1,3); R=g.reshape(-1,3); I=np.arange(len(R)).reshape(-1,3)
    e=np.concatenate([w[:,[0,1]],w[:,[1,2]],w[:,[2,0]]]); o=np.concatenate([I[:,[0,1]],I[:,[1,2]],I[:,[2,0]]]); s=np.sort(e,1); _,k,n=np.unique(s[:,0].astype(np.int64)*(w.max()+1)+s[:,1],return_index=True,return_counts=True); o=o[k[n==1]]; b=np.concatenate([R[o[:,0]]*(1-v)+R[o[:,1]]*v for v in np.linspace(0,1,25)])      # its border
    t=tree(P); X=np.linspace(0,abs(b[:,0]).max()-.012,14)
    for s in(1,-1):
        e=[]; h=[]
        for x in X: q=b[abs(b[:,0]*s-x)<.012]; q=q[q[:,2].argmax()]; e.append(q[1:]); v=t.ray_cast(Vector((s*x*.97,2.2,z0+.03)),Vector((0,-1,0)),3); h.append((v[0][1] if v[0] is not None else .9)-.05)
        q=lambda k: [(s*X[k],e[k][0]-.002,e[k][1]+.002),(s*X[k],min(h[k],e[k][0]+.01),z0+.004)]
        for a in range(13):
            if min(e[a][1],e[a+1][1])>z0: continue
            (a0,a1),(b0,b1)=q(a),q(a+1); K.quad([a0,b0,b1,a1],'dark',(.35,.35,.6,.6),face=(s*X[a],9,z0))
    return K.out()
def cowlsheet(P,lab,A,M):
    """a dark sheet under the rear edge of the hood: without it the driver looks through the car between the wipers and the dashboard"""
    K=Kit(dict(dark=cell(A,M,(.05,.05,.05),smooth=.3))); h=P[lab==HOOD].reshape(-1,3); x=np.linspace(0,np.percentile(abs(h[:,0]),99.5),7); e=[]
    for a in x: q=h[abs(abs(h[:,0])-a)<.05]; e.append(q[q[:,2].argmin()][1:])
    e=np.array(e); e=np.stack([np.interp(x,x,e[:,0]),np.interp(x,x,e[:,1])],1); x=np.r_[x,x[-1]+.07]; e=np.concatenate([e,[2*e[-1]-e[-2]]]) if len(e)>1 else e
    for s in(1,-1):
        for a in range(len(x)-1): K.quad([(s*x[a],e[a,0]-.004,e[a,1]+.006),(s*x[a+1],e[a+1,0]-.004,e[a+1,1]+.006),(s*x[a+1],e[a+1,0]-.20,e[a+1,1]+.012),(s*x[a],e[a,0]-.20,e[a,1]+.012)],'dark',(.6,.6,.2,.2),face=(s*x[a],e[a,0]+.1,-9))
    return K.out()
def lining(A,i,J,D,belt,lid=None,hatch=False,flat=None):
    """the inner side of the front doors moves with them: the right one gets the number of its door, the left one is a thing of its own (DoorCard)"""
    f=A+'/Cars/Models/'+i+'_cabin.fbx'
    if not os.path.exists(f): return
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; pv=J['doorPivot']; bpy.context.view_layer.update(); o=O['Interior']; X=read(o); P=U(X[0]); q=P.reshape(-1,3); made='DoorCard' in O
    if made: t=tree(U(read(O['DoorCard'])[0])*np.array([-1,1,1])); r=np.array([t.find_nearest(Vector(p),.013)[0] is not None for p in q]).reshape(-1,3).all(1); l=np.zeros(len(P),bool)
    else:
        e=D.reshape(-1,3); z0,z1=np.percentile(e[:,2],2),np.percentile(e[:,2],98); y0=np.percentile(e[:,1],2); t=tree(D); near=lambda s: np.array([s*p[0]>.45 and z0<p[2]<z1 and y0+.02<p[1]<belt+.03 and t.find_nearest(Vector((-s*p[0],p[1],p[2])),DEEP.get(i,.13))[0] is not None for p in q]).reshape(-1,3).all(1); r,l=near(1),near(-1)
    if i in ROOMS:
        ahead=(r|l)&(P.mean(1)[:,2]>D[...,2].max()-.012); stay=~ahead; b=np.zeros(len(P),bool)
        if lid is not None:
            n_=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); n_/=np.linalg.norm(n_,axis=1)[:,None]+1e-12
            if hatch:                                                     # cut along the outline of the door: what lies close under its skin goes with it
                d_,h_=(v.reshape(-1,3) for v in flat.where(P.reshape(-1,3))); X,r,l,stay=split(X,~(r|l)&(h_.max(1)>-.30)&(h_.min(1)<.05)&(P[...,2].max(1)<lid[...,2].max()+.02),d_-.012,None,(r,l,stay)); P=U(X[0]); n_=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); n_/=np.linalg.norm(n_,axis=1)[:,None]+1e-12
                h_=flat.where(P.reshape(-1,3))[1].reshape(-1,3); X,r,l,stay=split(X,~(r|l)&(abs(n_@flat.B[2])<.5)&(h_.max(1)<.05)&(P[...,2].max(1)<lid[...,2].max()+.02)&(flat.where(P.mean(1))[0]>.012),h_+.14,None,(r,l,stay)); P=U(X[0]); n_=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); n_/=np.linalg.norm(n_,axis=1)[:,None]+1e-12
                level=9.; c_=P.mean(1); back_=P[...,2][(c_[:,1]>.55)&(c_[:,1]<.85)&(abs(c_[:,0])<.4)].min()-.01; level=shelfline(P,lid[...,2].min()+.1,back_+.04)
                if level<9:
                    a_=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1); top_=(abs(n_[:,1])>.9)&(abs(c_[:,1]-level)<.03)&(c_[:,2]<back_)&(a_>1e-3); cell_=lambda: np.round(X[2].mean(1)*1024/32).astype(int)@np.array([1,100]); mine=np.unique(cell_()[top_]); X,r,l,stay=split(X,~(r|l)&(P[...,2].max(1)<back_+.03)&(P[...,1].min(1)>level-.35),back(np.array([0,level-.004,0])),back(np.array([0,1.,0])),(r,l,stay)); P=U(X[0]); c_=P.mean(1); n_=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); n_/=np.linalg.norm(n_,axis=1)[:,None]+1e-12
                    stay&=~(~(r|l)&(c_[:,2]<back_-.01)&((c_[:,1]<level-.006)|(np.isin(cell_(),mine)&(abs(n_[:,1])<.9)&(c_[:,1]<level+.15))))
                d_,h_=flat.where(P.mean(1)); deep=np.where(abs(n_@flat.B[2])>.5,.20,.14); b=~(r|l)&(d_>.012)&(h_<.03)&(h_>-deep)&~((abs(n_[:,1])>.7)&(abs(P.mean(1)[:,1]-level)<.03))
            else:                                                         # a boot of its own: the shelf of the salon ends at the front edge of the lid
                e_=lid.reshape(-1,3); e_=e_[e_[:,1]>e_[:,1].max()-.20]; w_=abs(e_[:,0]).max()-.08; zf_=lambda x: np.array([e_[np.argsort(abs(e_[:,0]-v))[:max(9,int((abs(e_[:,0]-v)<.06).sum()))]][:,2].max() for v in np.clip(x.ravel(),-w_,w_)]).reshape(x.shape); high=lambda: ~(r|l)&stay&(P[...,2].min(1)<lid[...,2].max())&(P[...,1].min(1)>.62)
                for x_ in(-.5,-.25,0,.25,.5): X,r,l,stay=split(X,high(),back(np.array([x_,0,0])),back(np.array([1.,0,0])),(r,l,stay)); P=U(X[0])
                X,r,l,stay=split(X,high(),P[...,2]-zf_(P[...,0]),None,(r,l,stay)); P=U(X[0]); stay&=~(high()&(P.mean(1)[:,2]<zf_(P.mean(1)[:,0]))); b=np.zeros(len(P),bool)
                d_,h_=flat.where(P.mean(1)); stay&=~((d_>.004)&(h_<.004)&(h_>-.5)&(P.mean(1)[:,2]<lid[...,2].max()-.01))
        print('LINING',i,f'shelf {level:.3f} seats {back_:.3f}' if hatch else '','in front of the door',int(ahead.sum()),'of the tailgate',int(b.sum()),'left out',int((~stay).sum()),flush=True); X=tuple(q[stay] for q in X); P,r,l,b=P[stay],r[stay],l[stay],b[stay]
    else: b=np.zeros(len(P),bool)
    C=X[3].copy(); C[...,3]=np.where(r[:,None],(DOORR*16+8)/255.,np.where(b[:,None],(BOOT*16+8)/255.,1.)); X=(X[0],X[1],X[2],C)
    if l.any():
        c=o.copy(); c.data=o.data.copy(); c.name='DoorCard'; bpy.context.scene.collection.objects.link(c); c.location=(-pv['x'],-pv['z'],pv['y']); bpy.context.view_layer.update(); write(c,tuple(a[l] for a in X))
    if made and i in ROOMS: c=O['DoorCard']; Y=read(c); stay=U(Y[0]).mean(1)[:,2]<=D[...,2].max()-.012; write(c,tuple(a[stay] for a in Y))
    write(o,tuple(a[~l] for a in X)); fbx.save(f); print('LINING',i,'made' if made else 'cut out','left',int(l.sum()),'right',int(r.sum()),'of',len(P),flush=True)
ROOMS=('l9','gklass','e34','x5','f90','spark','cobalt','yuanup','chazor','han','s07','l07')                                                 # cars whose engine bay and boot are built completely
DEEP=dict()                                                                       # how far the lining of a door is from the door itself
def table(X,G,DX,J):
    """for the game: where each part is, how large, and around what it turns"""
    r=[]; v=lambda q: dict(zip('xyz',[round(float(a),3) for a in q]))
    P,lab=X; g,gl=G; d,dl=DX
    for k in range(1,14):
        q=np.concatenate([a[b==k].reshape(-1,3) for a,b in((P,lab),(g,gl),(d,dl)) if (b==k).any()] or [np.zeros((0,3))])
        if len(q)<6: continue
        lo,hi=np.percentile(q,.5,axis=0),np.percentile(q,99.5,axis=0); m,z=(lo+hi)/2,hi-lo; hinge=m.copy(); axis=(1,0,0)
        if k==HOOD: e=q[q[:,2]<lo[2]+.12]; hinge=np.array([0,np.median(e[:,1]),lo[2]])
        elif k==BOOT and CAR[J['id']].get('side'): hinge=np.array([CAR[J['id']]['side'],m[1],lo[2]+.02 if lo[2]>m[2] else np.percentile(q[:,2],90)]); axis=(0,1,0)                      # a door at the back: it swings to the side
        elif k==BOOT: e=q[q[:,2]>hi[2]-.10] if hi[1]<J['boundsMax']['y']-.25 else q[q[:,1]>hi[1]-.08]; hinge=np.array([0,np.median(e[:,1]),np.median(e[:,2])+.02])
        elif k==DOORL: hinge=np.array([J['doorPivot'][a] for a in 'xyz']); axis=(0,1,0)
        elif k==DOORR: hinge=np.array([-J['doorPivot']['x'],J['doorPivot']['y'],J['doorPivot']['z']]); axis=(0,1,0)
        elif k in(FRONT,BACK): hinge=np.array([hi[0]-.04,m[1],m[2]]); axis=(0,0,1)
        r.append(dict(part=int(k),center=v(m),size=v(np.maximum(z,.02)),hinge=v(hinge),axis=v(axis)))
    return r
def main(A,ids):
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx'; S=salon(f[:-4]+'_cabin.fbx') if i in ROOMS else None; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; J=json.load(open(f[:-3]+'json')); pv=J['doorPivot']
        for n in('Door_LOD0','Door_LOD1','DoorGlass'):
            if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update(); u=lambda n: (lambda X:(U(X[0]),U(X[1]),X[2],X[3]))(read(O[n])); w=lambda X:(back(X[0]),back(X[1]),X[2],X[3]); old=lambda X: tuple(q[X[3][:,0,3]*255//16!=INNER] for q in X)
        A_,M_=np.array(Image.open(f[:-4]+'_albedo.png').convert('RGB')).astype(float),np.array(Image.open(f[:-4]+'_mask.png').convert('RGBA')).astype(float)
        X=old(u('Body_LOD0')); D=u('Door_LOD0'); DG=u('DoorGlass'); G=u('Glass'); G=split(G,G[0].mean(1)[:,0]>.3,np.array([0,0,DG[0][...,2].min()-.012]),np.array([0,0,1.])); 
        for z in CAR[i].get('roof',()): G=split(G,abs(G[0].mean(1)[:,0])<9,np.array([0,0,z]),np.array([0,0,1.]))
        F=[]
        if not J.get('cut'):                                                      # the added gaps only once
            for g in CUTS.get(i,()): X,q=gap(X,*g); F+=q
        else: F=[z for g in CUTS.get(i,()) for z in fences(*g)]
        painted=lambda X: (lambda t_: M_[((1-t_[:,1])*1024).astype(int).clip(0,1023),(t_[:,0]*1024).astype(int).clip(0,1023),0]>128)(X[2].mean(1))
        if CAR[i].get('seams'): X,q=seams(X,painted(X),J.pop('gaps',None)); F+=q; low=leaf(q,D[0],D[1],DG[0][...,1].min(),1)[1]; z=X[0].mean(1); X=split(X,(z[:,0]>.6)&(X[1].mean(1)[:,0]>.2)&(z[:,2]>-.5)&(z[:,2]<1.1)&~painted(X),np.array([0,low,0]),np.array([0,1.,0]))
        for lo_,hi_,p_,n_ in CAR[i].get('slice',()):                                # one sheet (a light band) that belongs to two parts: cut through without a gap
            for s_ in(1,-1): f_=np.array([s_,1,1.]); z=X[0].mean(1); X=split(X,((z>np.minimum(lo_*f_,hi_*f_))&(z<np.maximum(lo_*f_,hi_*f_))).all(1),p_*f_,n_*f_)
        paint=painted(X)
        for lo_,hi_ in DROP.get(i,()):
            k_=graph(X)[6]; stay=np.ones(len(X[0]),bool)
            for z in np.unique(k_[((X[0].mean(1)>lo_)&(X[0].mean(1)<hi_)).all(1)]): j=k_==z; q=X[0][j]; stay[j]=not(((q>np.array(lo_))&(q<np.array(hi_))).all() and np.linalg.norm(np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]),axis=1).sum()/2<.006)
            print('dropped',int((~stay).sum())); X=tuple(q[stay] for q in X); paint=paint[stay]
        lab,comp,c,n,ar,cowl=body(i,X,J,G[0],np.concatenate([D[0],DG[0]]),F,paint); right=DG[0]*np.array([-1,1,1]); e=np.concatenate([D[0],DG[0]]).reshape(-1,3); out=(X[0][...,2].min(1)<e[:,2].min()-.03)|(X[0][...,2].max(1)>e[:,2].max()+.05)|(X[0][...,1].min(1)<e[:,1].min()-.04); lab[(lab==DOORR)&out]=REST; lab=same(X,lab,[z for z in F if len(z)!=4],D[0],D[1],DG[0][...,1].min(),paint) if CAR[i].get('seams') else lab; frame(X[0],lab,D[0],DG[0],paint if CAR[i].get('trust') else None); lab=mirrors(X[0],lab,DOORR,MIRR,comp,right,CAR[i].get('mirror')); dl=mirrors(D[0],np.full(len(D[0]),DOORL),DOORL,MIRL,graph(D)[6],DG[0],CAR[i].get('mirror')); gl=windows(G[0],DG[0],CAR[i].get('roof'))
        lids={}
        if S is not None:
            lamp_=(lambda q:(q>0)&(q!=10))(np.floor(X[3][:,0,2]*255/16).astype(int)); rear=G[0][gl==WINB]; hatch=tailgate(X[0][lab==BOOT],rear)
            for z in(HOOD,BOOT):
                if (lab==z).sum()<9: continue
                more=[rear] if z==BOOT and hatch else []; flat=lambda: Flat(np.concatenate([X[0][lab==z]]+more),np.r_[paint[lab==z],np.zeros(sum(map(len,more)),bool)]); f_=flat(); o_=(lab==z)&~paint&~lamp_; o_[o_]=f_.where(X[0][o_].mean(1))[1]<-.06; k_=np.flatnonzero(o_); lab[k_[unseen(X[0],k_,(D[0],G[0]),.05)]]=COVER; X,lab,paint,lamp_,k_=clean(X,lab,z,flat(),paint,lamp_); lids[z]=flat(); print('CLEAN',i,NAMES[z],k_,'tailgate' if hatch and z==BOOT else '')
        new,rooms=inner(i,X[0],lab,J,A_,M_,cowl,S,X[0][lamp_].reshape(-1,3) if S is not None and lamp_.any() else None); m=X[0].mean(1); W=J['wheels']; g=G[0].reshape(-1,3); g=g[abs(g[:,0])<.35]; low=np.where(m[:,2]>0,g[(g[:,2]>0)&(g[:,1]>.6)][:,1].min(),g[g[:,2]<-.6][:,1].min()); bay=(abs(m[:,0])<.85)&(m[:,1]>.40)&((m[:,2]>cowl-.30)|(m[:,2]<W[2]['z']-.05)); code=np.floor(X[3][:,0,2]*255/16).astype(int); ask=(lab==REST)&bay&~((code>0)&(code!=10))
        roof=tree(np.concatenate([X[0],G[0][gl==WINF]]))
        for k in np.flatnonzero(ask&paint&(abs(m[:,0])<.68)&(m[:,2]>0)&(m[:,2]<J['boundsMax']['z']-.25)):          # painted sheets under the hood or the windscreen
            if roof.ray_cast(Vector(m[k]+[0,.02,0]),Vector((0,1,0)),.6)[0] is not None: lab[k]=COVER
        ask&=lab==REST
        for z,o in((m[:,1]<low,(G[0][np.isin(gl,(WINF,WINB))],)),(m[:,1]>=low,())): lab[buried(X[0],np.flatnonzero(ask&z),(D[0],new[0])+o)]=COVER          # below the windows the glass counts as closed (the dashboard is behind it): old sheets under the hood and in the boot
        if S is not None:                                                         # the model's own sheets in the engine bay and in the boot, and painted ones nobody sees
            free=~((code>0)&(code!=10))&np.isin(lab,(REST,FRONT,BACK)); inside=np.zeros(len(m),bool)
            for r_ in rooms:
                if r_: inside|=r_(m)
            k=np.flatnonzero(free&~paint&inside); lab[k[unseen(X[0],k,(D[0],G[0]),.12)]]=COVER
            for z,f_ in lids.items():
                d_,h_=f_.where(m); u_=-np.cross(X[0][:,1]-X[0][:,0],X[0][:,2]-X[0][:,0]); u_=abs(u_@f_.B[2])/np.maximum(np.linalg.norm(u_,axis=1),1e-12); k=np.flatnonzero(free&(lab!=COVER)&(d_>.012)&(h_<-.010)&(h_>-.75)&(m[:,1]>.42)); v=share(X[0],k,(D[0],G[0])); k=k[(v<.05)|((v<.20)&(u_[k]>.40))|(inside[k]&(v<.20))|((z==BOOT)&(v<.35))]; lab[k[straight(X[0],k,(D[0],G[0]))<.30]]=COVER
        if lids:
            K_=Kit(dict(paint=cell(A_,M_,(1,1,1),paint=1,smooth=.8),dark=cell(A_,M_,(.06,.06,.06),smooth=.35)))
            seen_=tree(np.concatenate([X[0][lab!=COVER],G[0]]))
            for z,f_ in lids.items(): flange(K_,f_,(lambda p,d: d[2]>.55) if z==HOOD else (lambda p,d: False),skin=seen_)
            new=join(new,K_.out())
        new=join(new,shelf(X[0],G[0],A_,M_,max(cowl-.02,X[0][lab==HOOD][...,2].min()-.02))) if CAR[i].get('shelf') else new; new=give(new,np.full(len(new[0]),INNER)); near_=join(w(give(X,lab)),new)
        if CAR[i].get('cowl'): q=cowlsheet(X[0],lab,A_,M_); near_=join(near_,give(q,np.full(len(q[0]),REST)))
        write(O['Body_LOD0'],near_); write(O['Door_LOD0'],w(give(D,dl))); write(O['Glass'],w(give(G,gl))); write(O['DoorGlass'],w(give(DG,np.full(len(DG[0]),DOORL))))
        # the simpler bodies take the parts from the near one; their windows are painted on
        near=np.concatenate([X[0],G[0]]); nl=np.concatenate([lab,np.where(gl==REST,REST,gl)])
        for k in(1,2,3): Y=old(u(f'Body_LOD{k}')); y=follow(Y[0],near,nl); core_=(Y[3][...,0].max(1)<.13)&(Y[3][...,1].max(1)<.11); y[core_]=ALWAYS; Y=w(give(Y,y)); write(O[f'Body_LOD{k}'],join(Y,new) if k==1 else Y)
        if 'Door_LOD1' in O: Y=u('Door_LOD1'); write(O['Door_LOD1'],w(give(Y,follow(Y[0],np.concatenate([D[0],DG[0]]),np.concatenate([dl,np.full(len(DG[0]),DOORL)])))))
        J['parts']=table((X[0],lab),(G[0],gl),(np.concatenate([D[0],DG[0]]),np.concatenate([dl,np.full(len(DG[0]),DOORL)])),J); J['cut']=True; J.pop('hatch',None); J.update({'hatch':True} if CAR[i].get('hatch') else {}); J['tris'].update({n:len(O[n].data.polygons) for n in O.keys() if n in J['tris']}); fbx.save(f); json.dump(J,open(f[:-3]+'json','w'))
        lid=X[0][lab==BOOT]; rear=G[0][gl==WINB]; hatch=S is not None and tailgate(lid,rear); lining(A,i,J,np.concatenate([D[0],DG[0]]),DG[0][...,1].min(),np.concatenate([lid,rear]) if hatch else lid if len(lid) else None,hatch,lids.get(BOOT))
        print('PARTS',i,'body',len(X[0]),'behind',len(new[0]),{NAMES[q['part']]:tuple(q['size'].values()) for q in J['parts']},flush=True)
def cabins(A,ids):
    """only the inside is new: gives the right door its lining again"""
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx'; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; J=json.load(open(f[:-3]+'json')); D,G=U(read(O['Door_LOD0'])[0]),U(read(O['DoorGlass'])[0]); lining(A,i,J,np.concatenate([D,G]),G[...,1].min())
if __name__=='__main__': cabins(sys.argv[2],sys.argv[3:]) if sys.argv[1]=='--lining' else main(sys.argv[1],sys.argv[2:])
