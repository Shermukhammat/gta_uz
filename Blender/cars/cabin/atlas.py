"""Draws the new parts of the cabin texture (Cars/Models/cabin_albedo.png and cabin_mask.png, 1024 x 1024, one for all cars)
into its free places. What was there before stays as it is.   python3 atlas.py <Assets>
mask: R paint, G metal, B glow (only where the vertex colour has lamp code 11 = lit with the ignition), A smoothness"""
import sys,math
from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageChops
S=4
# palette cells of 24 px in the bottom row: number -> colour, metal, glow, smoothness
CELLS={27:((74,75,79),0,0,.26),28:((104,105,108),0,0,.30),29:((150,150,147),0,0,.28),30:((186,184,178),0,0,.05),31:((56,58,64),0,0,.05),32:((116,118,124),0,0,.05),
 33:((186,189,194),.55,0,.62),34:((50,50,53),0,0,.02),35:((128,126,120),0,0,.10),36:((12,12,14),0,0,.92),37:((255,92,30),0,1,.3),38:((168,160,146),0,0,.10),39:((92,30,34),0,0,.12),40:((214,216,220),.75,0,.86),41:((36,37,40),0,0,.40)}
# pictures: name -> box in the atlas (x0,y0,x1,y1)
BOX=dict(dial_spark=(612,564,804,756),lcd_spark=(812,564,956,664),gate=(964,564,1020,692),dials_n2=(2,772,432,922),radio_spark=(440,772,668,908),clima_spark=(440,914,668,984),
 radio_n2=(676,772,904,842),clima_n2=(676,848,904,930),vent=(912,772,1020,856),vent_round=(936,4,1020,88),speaker=(936,94,1020,178),windows=(936,184,1020,226),mirror=(2,928,178,976),
 seat=(2,664,98,760),seat2=(104,664,200,760),clock=(188,932,268,962),airbag=(276,932,346,954),lights=(812,672,956,756),pedal=(936,232,976,292),grain=(936,300,1020,384),wheel_mark=(936,392,1000,456))
W=(238,240,242)
def main(A):
    M=A+'/Cars/Models/';al=Image.open(M+'cabin_albedo.png').convert('RGB');ma=Image.open(M+'cabin_mask.png').convert('RGBA');F=A+'/UI/Fonts/BarlowCondensed-'
    font=lambda px,w='SemiBold':ImageFont.truetype(F+w+'.ttf',int(px*S))
    for k,(c,m,g,s) in CELLS.items(): b=(k*24,1000,k*24+24,1024);al.paste(c,b);ma.paste((0,int(m*255),int(g*255),int(s*255)),b)
    class Pic:
        """albedo, metal, glow and smoothness of one picture, drawn 4 times larger; coordinates in atlas pixels from its corner"""
        def __init__(s,name,bg=(14,14,16),smooth=.5,metal=0):
            s.name=name;x0,y0,x1,y1=BOX[name];s.w,s.h=x1-x0,y1-y0;z=(s.w*S,s.h*S);s.a=Image.new('RGB',z,bg);s.m=Image.new('L',z,int(metal*255));s.g=Image.new('L',z,0);s.s=Image.new('L',z,int(smooth*255))
        def on(s,f,c,glow=None,metal=None,smooth=None):
            """f(draw, fill) is drawn into the colour and, when given, into the other layers"""
            f(ImageDraw.Draw(s.a),c)
            for im,v in((s.g,glow),(s.m,metal),(s.s,smooth)):
                if v is not None:f(ImageDraw.Draw(im),int(v*255))
        def text(s,x,y,t,px,c=W,glow=.9,w='SemiBold',anchor='mm'): s.on(lambda d,f:d.text((x*S,y*S),t,font=font(px,w),fill=f,anchor=anchor),c,glow)
        def rect(s,x0,y0,x1,y1,c,r=0,**k): s.on(lambda d,f:d.rounded_rectangle((x0*S,y0*S,x1*S,y1*S),r*S,fill=f),c,**k)
        def frame(s,x0,y0,x1,y1,c,w=1,r=0,**k): s.on(lambda d,f:d.rounded_rectangle((x0*S,y0*S,x1*S,y1*S),r*S,outline=f,width=int(w*S)),c,**k)
        def disc(s,x,y,r,c,**k): s.on(lambda d,f:d.ellipse(((x-r)*S,(y-r)*S,(x+r)*S,(y+r)*S),fill=f),c,**k)
        def ring(s,x,y,r,c,w=1,**k): s.on(lambda d,f:d.ellipse(((x-r)*S,(y-r)*S,(x+r)*S,(y+r)*S),outline=f,width=max(1,int(w*S))),c,**k)
        def line(s,p,c,w=1,**k): s.on(lambda d,f:d.line([(x*S,y*S) for x,y in p],fill=f,width=max(1,int(w*S)),joint='curve'),c,**k)
        def poly(s,p,c,**k): s.on(lambda d,f:d.polygon([(x*S,y*S) for x,y in p],fill=f),c,**k)
        def shade(s,x0,y0,x1,y1,top,bottom):
            for i in range(int((y1-y0)*S)):
                t=i/((y1-y0)*S);ImageDraw.Draw(s.a).line([(x0*S,y0*S+i),(x1*S-1,y0*S+i)],fill=tuple(int(top[j]+(bottom[j]-top[j])*t) for j in range(3)))
        def save(s):
            x0,y0,x1,y1=BOX[s.name];z=(s.w,s.h);q=lambda im:im.resize(z,Image.LANCZOS);al.paste(q(s.a),(x0,y0));ma.paste(Image.merge('RGBA',(Image.new('L',z,0),q(s.m),q(s.g),q(s.s))),(x0,y0))
    P=lambda cx,cy,r,deg:(cx+r*math.sin(math.radians(deg)),cy-r*math.cos(math.radians(deg)))      # 0 = up, clockwise
    def dial(p,cx,cy,r,top,step,label,num,unit,red=None,a0=-128,a1=128,tint=W,minor=2,div=1,needle=False):
        n=round(top/step)
        for i in range(n*minor+1):
            v=i*step/minor;a=a0+(a1-a0)*v/top;big=i%minor==0;hot=red is not None and v>=red-1e-6;c=(255,60,40) if hot else tint
            p.line([P(cx,cy,r*(.80 if big else .87),a),P(cx,cy,r*.95,a)],c,1.7 if big else .9,glow=.85)
            if big and i//minor%label==0: x,y=P(cx,cy,r*.62,a);p.text(x,y,str(round(v/div)),num,c)
        if unit:p.text(cx,cy+r*.42,unit,num*.62,(170,174,180),.6,'Medium')
    # ---- Chaqqon: one big speedometer and a display beside it, like the instrument of a motorcycle
    p=Pic('dial_spark',(10,11,13),.6);p.disc(96,96,94,(17,19,23));p.disc(96,96,60,(12,13,16));p.ring(96,96,93,(150,205,240),1.6,glow=.75);dial(p,96,96,88,200,20,1,17,'km/h',tint=(226,240,250));p.ring(96,96,58,(60,86,104),.8,glow=.35);p.save()
    p=Pic('lcd_spark',(8,20,30),.85);b=(150,215,250);p.rect(4,4,140,96,(10,34,50),6,glow=.10)
    p.text(12,20,'x1000',10,b,.8,'Medium','lm')
    for i in range(16):
        h=6+i*1.1;hot=i>12;p.rect(44+i*5.6,28-h,48+i*5.6,28,((255,80,60) if hot else b) if i<4 else (24,62,84),glow=.8 if i<4 else .15)
    p.text(120,52,'D',34,(235,248,255),.95);p.text(52,50,'24°C',22,b,.85);p.text(52,72,'38 512 km',15,b,.8);p.text(18,88,'E',11,b,.8);p.text(126,88,'F',11,b,.8)
    for i in range(8):p.rect(28+i*11.4,84,37+i*11.4,92,b if i<6 else (24,62,84),glow=.8 if i<6 else .15)
    p.save()
    # ---- gate of the automatic lever
    p=Pic('gate',(20,20,22),.75);p.frame(1.5,1.5,54.5,126.5,(120,123,128),1.4,5,metal=.8,smooth=.7);p.rect(10,10,20,118,(3,3,4),4,smooth=.2)
    for i,t in enumerate('PRND'): p.text(38,24+i*22,t,19,(255,90,50) if t=='D' else W,.9)
    p.text(38,112,'L',19,W,.9);p.save()
    # ---- Legenda 2: two big round dials with silver rings, temperature and fuel small between them
    p=Pic('dials_n2',(13,13,15),.55)
    for cx in(98,332):
        p.disc(cx,76,71,(52,54,58),metal=.6,smooth=.7);p.disc(cx,76,67.5,(16,17,19),metal=0,smooth=.5);p.ring(cx,76,71,(196,199,204),2.2,metal=.9,smooth=.8)
    dial(p,98,76,64,8,1,1,15,'x1000 r/min',6.5,tint=(236,240,240),minor=2);dial(p,332,76,64,200,20,1,13,'km/h',tint=(236,240,240));p.rect(310,113,354,126,(6,7,8),2,smooth=.8);p.text(332,119.5,'148206',11,(190,236,200),.8,'Medium')
    for cy,l0,l1,ic in((46,'C','H','temp'),(108,'E','F','fuel')):
        cx=215;p.disc(cx,cy+8,27,(18,19,21));p.on(lambda d,f:d.arc(((cx-24)*S,(cy-16)*S,(cx+24)*S,(cy+32)*S),215,325,fill=f,width=int(1.6*S)),(230,234,234),.8)
        for a in(-55,-27,0,27,55):p.line([P(cx,cy+8,19,a),P(cx,cy+8,24,a)],(255,70,50) if (a==55 and ic=='temp') or (a==-55 and ic=='fuel') else W,1.3,glow=.8)
        p.text(cx-25,cy+6,l0,11);p.text(cx+25,cy+6,l1,11);an=-8 if ic=='temp' else 20;p.line([(cx,cy+8),P(cx,cy+8,20,an)],(255,100,40),1.8,glow=.9);p.disc(cx,cy+8,4,(40,41,44))
    for i,(x,c) in enumerate(((172,(60,14,12)),(258,(60,14,12)))): p.rect(x-6,132,x+6,142,c,2,glow=.05)
    p.poly([(196,14),(206,8),(206,20)],(20,70,36),glow=.08);p.poly([(234,14),(224,8),(224,20)],(20,70,36),glow=.08);p.save()
    # ---- radios
    p=Pic('radio_spark',(20,21,23),.78);p.shade(0,0,228,136,(34,35,38),(16,17,18));p.rect(14,8,214,44,(4,12,18),4,smooth=.95,glow=.04);c=(120,205,255);p.text(24,20,'FM1   101.5',17,c,.9,anchor='lm');p.text(204,20,'12:40',17,c,.9,anchor='rm');p.text(24,36,'TOSHKENT',11,c,.7,'Medium','lm')
    p.rect(40,50,188,54,(3,3,4),2)
    for i in range(6):
        x=16+(i%3)*24 if i<3 else 140+(i%3)*24;y=64
    for s_ in(0,1):
        for r_ in range(3):
            x=14 if s_==0 else 158;p.rect(x,62+r_*23,x+56,81+r_*23,(46,47,50),3,smooth=.4);p.text(x+28,71.5+r_*23,(('CD','FM/AM','AUX'),('TONE','INFO','MENU'))[s_][r_],12,(214,232,246),.7,'Medium')
    p.disc(114,96,33,(10,10,11));p.disc(114,96,31,(120,123,128),metal=.8,smooth=.55);p.disc(114,96,26,(34,35,37),metal=.1,smooth=.6);p.text(114,96,'VOL',12,(214,232,246),.7,'Medium');p.save()
    p=Pic('clima_spark',(26,27,29),.55)
    for i,cx in enumerate((38,114,190)):
        p.disc(cx,35,31,(12,12,13));p.ring(cx,35,30,(120,190,235),1.2,glow=.5)
        for a in range(-120,121,30):p.line([P(cx,35,25.5,a),P(cx,35,29,a)],((90,160,255) if a<0 else (255,90,70)) if i==0 else W,1.4,glow=.75)
        p.disc(cx,35,21,(150,153,158),metal=.8,smooth=.5);p.disc(cx,35,17,(40,41,44),metal=.1,smooth=.5);p.line([P(cx,35,6,-40),P(cx,35,19,-40)],(255,255,255),2.4,glow=.7)
    p.save()
    p=Pic('radio_n2',(18,18,20),.7);p.shade(0,0,228,70,(30,30,32),(14,14,15));p.frame(1,1,227,69,(74,75,78),1.2,4);p.rect(60,8,172,34,(4,10,22),3,smooth=.95,glow=.05);c=(110,170,255);p.text(68,21,'FM 101.5',18,c,.95,anchor='lm');p.text(166,21,'12:40',14,c,.9,anchor='rm')
    p.disc(30,30,19,(8,8,9));p.disc(30,30,16,(58,59,62),metal=.5,smooth=.6);p.line([P(30,30,6,-50),P(30,30,14,-50)],W,2,glow=.6);p.rect(182,8,220,22,(44,45,48),2);p.rect(182,26,220,40,(44,45,48),2);p.text(201,15,'MP3',11,W,.7,'Medium');p.text(201,33,'AUX',11,W,.7,'Medium')
    for i in range(6):p.rect(14+i*34,50,42+i*34,63,(44,45,48),2);p.text(28+i*34,56.5,str(i+1),12,W,.75)
    p.save()
    p=Pic('clima_n2',(86,87,89),.35)
    for i,cx in enumerate((40,114,188)):
        for a in range(-120,121,24):
            f=(a+120)/240;c=(int(70+185*f),int(130-60*f),int(235-185*f)) if i==1 else W;p.line([P(cx,42,32,a),P(cx,42,37,a)],c,2,glow=.75)
        p.disc(cx,42,28,(20,20,22));p.disc(cx,42,25.5,(38,38,40),smooth=.45);p.rect(cx-5,18,cx+5,66,(54,55,57),4,smooth=.45);p.line([(cx,20),(cx,34)],W,2.4,glow=.7)
    p.save()
    # ---- air vents
    def slats(p,x0,y0,x1,y1,n):
        p.rect(x0,y0,x1,y1,(5,5,6),3,smooth=.1);h=(y1-y0)/n
        for i in range(n):
            y=y0+(i+.5)*h;p.shade(x0+2,y-h*.30,x1-2,y+h*.12,(98,99,102),(44,45,47))
    p=Pic('vent',(58,59,62),.4);slats(p,7,7,101,77,6);p.rect(50,8,58,76,(66,67,70),2,smooth=.4);p.rect(47,32,61,52,(86,87,90),3,smooth=.5);p.save()
    p=Pic('vent_round',(5,5,6),.2);slats(p,0,0,84,84,6);p.rect(38,26,46,58,(90,91,94),3,smooth=.5)
    p.ring(42,42,41.5,(8,8,9),3.5);p.save()
    # ---- loudspeaker, window switches, mirror picture, seat cloth
    p=Pic('speaker',(52,53,56),.2)
    for y in range(0,28):
        for x in range(0,28):
            cx,cy=(x+(y%2)*.5)*3.05+1,y*3.05+1
            if (cx-42)**2+(cy-42)**2<38**2:p.disc(cx,cy,1.0,(10,10,11),smooth=0)
    p.save()
    p=Pic('windows',(22,22,24),.75)
    for x in(5,45):
        for y in(5,23):p.rect(x,y,x+34,y+14,(50,51,54),3,smooth=.45);p.rect(x+13,y+4,x+21,y+10,(170,174,180),1,glow=.3)
    p.save()
    p=Pic('mirror',(120,150,185),.9);p.shade(0,0,176,24,(136,170,208),(196,210,222));p.shade(0,24,176,48,(96,98,96),(74,75,78))
    for x,w_,h in((4,18,12),(24,12,8),(40,22,15),(66,10,7),(118,16,10),(138,20,14),(160,14,9)):p.rect(x,25-h,x+w_,25,(128,134,142))
    p.poly([(82,25),(94,25),(150,48),(26,48)],(66,67,70));p.line([(88,26),(88,48)],(200,200,196),1);p.rect(0,42,176,48,(28,28,30));p.save()
    im=Image.effect_noise((96*S//2,96*S//2),26).resize((96*S,96*S)).filter(ImageFilter.GaussianBlur(1.2))
    for name,base,l1,l2 in(('seat',(62,64,70),(92,96,106),(40,42,48)),('seat2',(140,140,138),(118,120,124),(166,165,160))):
        p=Pic(name,base,.04)
        if name=='seat':
            for i in range(-12,13):p.line([(i*12,0),(i*12+96,96)],l1,1.1);p.line([(i*12+96,0),(i*12,96)],l2,1.1)
        else:
            for i in range(13):p.rect(i*8,0,i*8+3,96,l1);p.rect(i*8+4.6,0,i*8+5.6,96,l2)
        p.a=ImageChops.overlay(p.a,Image.merge('RGB',(im,im,im)));p.save()
    p=Pic('clock',(6,12,16),.9);p.text(40,15,'12:40',24,(110,220,190),.95);p.save()
    p=Pic('airbag',(74,75,79),.26);p.text(35,11,'AIRBAG',15,(112,113,117),None,'Medium');p.save()
    p=Pic('lights',(24,24,26),.6);p.disc(42,42,34,(10,10,11));p.disc(42,42,30,(60,61,64),metal=.4,smooth=.5);p.line([P(42,42,10,-30),P(42,42,27,-30)],W,3,glow=.7);p.rect(90,16,136,38,(46,47,50),3);p.rect(90,46,136,68,(46,47,50),3);p.text(113,27,'0  1  2',12,W,.6,'Medium');p.text(113,57,'FOG',12,W,.6,'Medium');p.save()
    p=Pic('pedal',(18,18,19),.2);[p.rect(5,6+i*11,35,11+i*11,(46,46,48),2) for i in range(5)];p.save()
    p=Pic('grain',(74,75,79),.26);p.a=ImageChops.overlay(p.a,Image.merge('RGB',[im.resize((84*S,84*S))]*3));p.save()
    p=Pic('wheel_mark',(14,14,16),.9);p.ring(32,32,29,(200,203,208),3,metal=1,smooth=.9)
    for q in(1,-1):p.poly([(32+q*2,48),(32+q*20,20),(32+q*2,33)],(200,203,208),metal=1,smooth=.9);p.poly([(32+q*2,28),(32+q*20,17),(32+q*2,16)],(200,203,208),metal=1,smooth=.9)
    p.save()
    al.save(M+'cabin_albedo.png');ma.save(M+'cabin_mask.png')
if __name__=='__main__': main(sys.argv[1])
