# python3 sheet.py folder out.jpg cols cellwidth [names]
import sys,glob,os
from PIL import Image,ImageDraw
d,o,c,w=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4]); fs=[f'{d}/{n}.png' for n in sys.argv[5].split(',')] if len(sys.argv)>5 else sorted(glob.glob(d+'/*.png'))
ims=[Image.open(f).convert('RGB') for f in fs]; h=int(w*ims[0].height/ims[0].width); s=Image.new('RGB',(c*w,((len(ims)+c-1)//c)*h)); dr=ImageDraw.Draw(s)
for i,m in enumerate(ims): x,y=(i%c)*w,(i//c)*h; s.paste(m.resize((w,h),Image.LANCZOS),(x,y)); dr.text((x+6,y+4),os.path.basename(fs[i])[:-4],fill='white')
s.save(o,quality=87); print(s.size)
