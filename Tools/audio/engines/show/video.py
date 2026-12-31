import sys,os,subprocess; sys.path.insert(0,'/tmp/eng/smp')
from mix import *
from PIL import Image,ImageDraw,ImageFont
P='/tmp/b22/t/out/cars/'; F='/home/user/gta_uz/Game/Assets/UI/Fonts/BarlowCondensed-'; f=lambda n,s:ImageFont.truetype(F+n+'.ttf',s)
big,mid,small=f('ExtraBoldItalic',76),f('SemiBold',38),f('Medium',30)
# file, picture, title, line below, seconds, inside, old sound
L=[('cobalt','cobalt_front','Cobalt','Eski ovoz (0.3.7)',8.9,0,('i4_small',.38,1.0)),('cobalt','cobalt_front','Cobalt','Yangi ovoz',12.2,0,None),('nexia2','nexia2_front','Nexia 2','Yangi ovoz',10.3,0,None),('nexia1','nexia1_front','Nexia 1','Yangi ovoz, eski mashina',10.3,0,None),
 ('tico','tico_front','Tico','Yangi ovoz, 3 silindrli kichik motor',10.3,0,None),('malibu2','malibu2_front','Malibu 2','Yangi ovoz, katta motor',10.3,0,None),('tesla','tesla_front','Tesla','Yangi ovoz, elektromobil',10.3,0,None),('nexia2_seat','nexia2_eye','Nexia 2','Yangi ovoz, salon ichida',10.3,1,None)]
FPS=12; out=sys.argv[1]; sound=[]; pipe=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s','1280x720','-r',str(FPS),'-i','-','-c:v','libx264','-preset','veryfast','-crf','24','-pix_fmt','yuv420p','/tmp/eng/smp/v.mp4'],stdin=subprocess.PIPE); total=0
for car,pic,title,line,sec,inside,old in L:
    c,x=made('/tmp/eng/r/x_'+car,bool(inside),old); n=int(sec*SR); x=x[:n].copy(); k=int(.25*SR); x[-k:]*=np.cos(np.linspace(0,np.pi/2,k))**2; frames=int(round(sec*FPS)); x=np.r_[x,np.zeros(max(0,frames*SR//FPS-len(x)))][:frames*SR//FPS]; sound.append(x)
    print('%2d:%02d  %s, %s'%(total//60,total%60,title,line)); total+=frames/FPS
    base=Image.new('RGB',(1280,720),(14,17,24)); im=Image.open(P+pic+'.png').convert('RGB').resize((1280,567),Image.LANCZOS); base.paste(im,(0,0)); d=ImageDraw.Draw(base)
    d.rectangle((0,567,1280,720),fill=(14,17,24)); new=old is None; d.rectangle((40,592,50,694),fill=(255,125,46) if new else (120,126,138))
    d.text((74,574),title,font=big,fill=(255,255,255)); d.text((76,654),line,font=mid,fill=(255,170,110) if new else (170,176,188))
    for i in range(frames):
        g=base.copy(); d=ImageDraw.Draw(g); t=min(int(i/FPS/.02),len(c)-1); v=abs(c['kmh'][t]); r=c['rpm'][t] if c['on'][t] else 0; top=6500 if car!='tesla' else 9000; w=min(1,r/top)
        d.text((1240,574),'%d'%round(v),font=big,fill=(255,255,255),anchor='ra'); d.text((1240,656),'km/h',font=small,fill=(170,176,188),anchor='ra')
        d.rectangle((640,640,1090,662),fill=(40,45,58)); d.rectangle((640,640,640+int(450*w),662),fill=(255,125,46) if w<.86 else (240,60,60)); d.text((640,596),'%d ayl/daq'%(round(r/50)*50),font=small,fill=(170,176,188))
        if c['load'][t]>.5: d.text((1090,596),'to‘liq gaz',font=small,fill=(255,170,110),anchor='ra')
        pipe.stdin.write(g.tobytes())
pipe.stdin.close(); pipe.wait(); s=np.concatenate(sound); sf.write('/tmp/eng/smp/a.wav',np.stack([s,s],1),SR,subtype='PCM_16')
subprocess.run(['ffmpeg','-y','-loglevel','error','-i','/tmp/eng/smp/v.mp4','-i','/tmp/eng/smp/a.wav','-c:v','copy','-c:a','aac','-b:a','192k','-movflags','+faststart','-shortest',out],check=True); print('%.1f s'%total)
