"""Parks and water of the area as outlines."""
import numpy as np,shapely,pyarrow.parquet as pq
import net
def poly(g):
    """from degrees to metres"""
    return shapely.transform(g,lambda a:np.c_[(a[:,0]-net.LON)*net.KX,(a[:,1]-net.LAT)*net.KY])
def read(f,cols=()): t=pq.read_table(net.D+'/'+f+'.parquet',columns=['geometry','class','subtype',*cols]).to_pydict(); return t
def areas(f,ok,more=150):
    t=read(f); b=net.BOX; box=shapely.box(b[0]-more,b[1]-more,b[2]+more,b[3]+more); g=[shapely.make_valid(poly(shapely.from_wkb(x))) for x,c,s in zip(t['geometry'],t['class'],t['subtype']) if ok(c,s)]; g=[x for x in g if x.area>60 and x.intersects(box)]; return shapely.union_all([x.intersection(box) for x in g])
def parks(): return areas('land_use',lambda c,s:c in('grass','park','cemetery','garden','meadow','orchard','pitch','golf','green','fairway','recreation_ground','farmland','stadium','flowerbed','theme_park')).buffer(-.3).buffer(.3).simplify(.4)
def water(): return areas('water',lambda c,s:s in('river','canal','lake','pond','reservoir') or c=='water').buffer(.5).buffer(-.5).simplify(.4)
