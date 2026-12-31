"""add.py <name>...: puts pictures drawn by atlas.py into the sheet of the game (Assets/UI/ui_atlas) without touching what is in it.
The sheet holds a few pictures that came from elsewhere (kick, seat), so it must not be drawn anew as a whole. A name that is there already is
drawn over its old place."""
import cairocffi as C, numpy as np, os, sys
from PIL import Image
import atlas
UI=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../Game/Assets/UI/ui_atlas')
items={i[0]:i for i in atlas.ITEMS}
sheet=np.array(Image.open(UI+'.png').convert('RGBA')); rows=[l.split() for l in open(UI+'.txt') if l.strip()]
def draw(name):
    _,w,h,f,b=items[name]; s=C.ImageSurface(C.FORMAT_ARGB32,w,h); f(C.Context(s),w,h)
    a=np.frombuffer(s.get_data(),np.uint8).reshape(h,s.get_stride()//4,4)[:,:w].astype(np.float32); al=a[...,3:4]
    return np.dstack([np.clip(np.where(al>0,a[...,[2,1,0]]*255/np.maximum(al,1),255),0,255),al]).astype(np.uint8),b
def free(w,h):
    global sheet
    H,W=sheet.shape[:2]; used=np.zeros((H,W),bool)
    for r in rows: x,y,rw,rh=map(int,r[1:5]); used[max(0,H-y-rh-2):H-y+2,max(0,x-2):x+rw+2]=True
    for y in range(2,H-h-2,2):
        x=2
        while x+w+2<=W:
            hit=np.flatnonzero(used[y:y+h,x:x+w].any(0))
            if not len(hit): return x,y
            x+=int(hit[-1])+1
    more=np.full(((h+4+15)//16*16,W,4),(255,255,255,0),np.uint8); sheet=np.vstack([more,sheet]); return 2,2      # new rows on top: the places count from below
for n in sys.argv[1:]:
    pic,b=draw(n); h,w=pic.shape[:2]; old=next((r for r in rows if r[0]==n),None)
    if old: x,y=int(old[1]),sheet.shape[0]-int(old[2])-int(old[4]); assert (w,h)==(int(old[3]),int(old[4])),n
    else: x,y=free(w,h); rows.append([n,str(x),str(sheet.shape[0]-y-h),str(w),str(h),str(b)])
    sheet[y:y+h,x:x+w]=pic; print(n,'at',x,y)
Image.fromarray(sheet).save(UI+'.png'); open(UI+'.txt','w').write('\n'.join(' '.join(r) for r in rows)); print('sheet',sheet.shape[1],'x',sheet.shape[0],len(rows),'pictures')
