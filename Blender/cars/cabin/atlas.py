"""Draws the new parts of the cabin texture (Cars/Models/cabin_albedo.png and cabin_mask.png, 1024 x 1024, one for all cars)
into its free places. What was there before stays as it is.   python3 atlas.py <Assets>
mask: R paint, G metal, B glow (only where the vertex colour has lamp code 11 = lit with the ignition), A smoothness"""
import sys,math
from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageChops
S=4
# palette cells of 24 px in the bottom row: number -> colour, metal, glow, smoothness
CELLS={42:((84,122,124),0,0,.05),27:((74,75,79),0,0,.26),28:((104,105,108),0,0,.30),29:((150,150,147),0,0,.28),30:((186,184,178),0,0,.05),31:((56,58,64),0,0,.05),32:((116,118,124),0,0,.05),
 33:((190,193,197),.22,0,.55),34:((50,50,53),0,0,.02),35:((128,126,120),0,0,.10),36:((12,12,14),0,0,.92),37:((255,92,30),0,1,.3),38:((168,160,146),0,0,.10),39:((92,30,34),0,0,.12),40:((214,216,220),.75,0,.86),41:((36,37,40),0,0,.40)}
# pictures: name -> box in the atlas (x0,y0,x1,y1)
BOX=dict(wood=(270,522,474,556),wood_oak=(936,464,1020,556),radio_o1=(4,484,232,554),clima_o1=(4,560,232,642),dial_spark=(612,564,804,756),lcd_spark=(812,564,956,664),gate=(964,564,1020,692),dials_n2=(2,772,432,922),radio_spark=(440,772,668,908),clima_spark=(440,914,668,984),
 radio_n2=(676,772,904,842),clima_n2=(676,848,904,930),vent=(912,772,1020,856),vent_round=(936,4,1020,88),speaker=(936,94,1020,178),windows=(936,184,1020,226),mirror=(2,928,178,976),
 clus_tracker=(480,184,928,368),screen_map=(268,560,592,752),digits=(4,4,290,44),clus_cobalt=(4,48,424,190),clus_gentra=(4,194,444,338),clus_nexia1=(4,342,444,476),clus_modern=(478,4,930,154),clus_damas=(480,372,700,482),radio_2din=(704,372,932,490),radio_n1=(480,494,708,550),clima_slide=(712,494,932,550),
 seat=(2,664,98,760),seat2=(104,664,200,760),clock=(188,932,268,962),airbag=(276,932,346,954),lights=(812,672,956,756),pedal=(936,232,976,292),grain=(936,300,1020,384),seat_n2=(204,664,264,760),air_n2=(676,935,836,997),audio_n2=(840,935,948,997),hazard=(956,937,982,959),wheel_mark=(936,392,1000,456),seat_t=(908,860,972,924),seat_mz=(974,860,1020,924))
W=(238,240,242)
def main(A):
    M=A+'/Cars/Models/';al=Image.open(M+'cabin_albedo.png').convert('RGB');ma=Image.open(M+'cabin_mask.png').convert('RGBA');F=A+'/UI/Fonts/BarlowCondensed-'
    font=lambda px,w='SemiBold':ImageFont.truetype(F+w+'.ttf',int(px*S))
    for k,(c,m,g,s) in CELLS.items(): b=(k*24,1000,min(k*24+24,1024),1024);al.paste(c,b);ma.paste((0,int(m*255),int(g*255),int(s*255)),b)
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
    def dial(p,cx,cy,r,top,step,label,num,unit,red=None,a0=-128,a1=128,tint=W,minor=2,div=1,needle=False,lr=.62):
        n=round(top/step)
        for i in range(n*minor+1):
            v=i*step/minor;a=a0+(a1-a0)*v/top;big=i%minor==0;hot=red is not None and v>=red-1e-6;c=(255,60,40) if hot else tint
            p.line([P(cx,cy,r*(.80 if big else .87),a),P(cx,cy,r*.95,a)],c,1.7 if big else .9,glow=.85)
            if big and i//minor%label==0: x,y=P(cx,cy,r*lr,a);p.text(x,y,str(round(v/div)),num,c)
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
    # ---- Legenda 2, after a photo: rev counter on the left, big speedometer with a bright ring in the middle, temperature and fuel on the right
    p=Pic('dials_n2',(11,11,12),.6);lime=(222,236,120);soft=(232,238,196)
    for cx,cy,r in((84,100,62),(352,100,62)): p.disc(cx,cy,r,(122,125,130),metal=.8,smooth=.6);p.disc(cx,cy,r-2,(9,9,10),metal=0,smooth=.55);p.rect(cx-r-2,141,cx+r+2,150,(11,11,12),metal=0)
    P_=lambda cx,cy,r,a:P(cx,cy,r,a)
    for i in range(33):
        a=-90+128*i/32;hot=i>=26;big=i%4==0;c=(255,70,50) if hot else lime;p.line([P_(84,108,50 if big else 53,a),P_(84,108,57,a)],c,2 if big else 1,glow=.85)
        if big: x,y=P_(84,108,42,a);p.text(x,y,str(i//4),12,c if hot else soft,.85)
    p.text(66,128,'x 1000 rpm',9,soft,.7,'Medium')
    p.disc(215,76,75,(150,153,158),metal=.85,smooth=.7);p.disc(215,76,72,(224,232,176),metal=0,glow=.42,smooth=.4);p.disc(215,76,54,(9,9,10),glow=0,smooth=.55)
    for i in range(41):
        a=-110+220*i/40;big=i%4==0;p.line([P(215,76,56 if big else 62,a),P(215,76,71,a)],(18,18,18),2.4 if big else 1.1,glow=0)
        if big: x,y=P(215,76,43,a);p.text(x,y,str(i*5),12.5,soft,.85)
    p.text(215,56,'km/h',10,soft,.75,'Medium');p.rect(186,107,244,122,(206,226,96),2,glow=.5);p.text(215,114.5,'148206',12.5,(30,34,14),.1)
    for px,py,l0,l1,a0,a1,an,red in((336,86,'C','H',-55,42,-8,1),(362,122,'E','F',-68,34,12,0)):
        for i in range(5):
            a=a0+(a1-a0)*i/4;c=(255,70,50) if (i==4 and red) or (i==0 and not red) else lime;p.line([P(px,py,27,a),P(px,py,33,a)],c,2.2,glow=.85)
        p.on(lambda d,f:d.arc(((px-33)*S,(py-33)*S,(px+33)*S,(py+33)*S),a0-90,a1-90,fill=f,width=int(1.2*S)),lime,.7);x,y=P(px,py,31,a0-20);p.text(x,y,l0,11,soft,.8);x,y=P(px,py,33,a1+17);p.text(x,y,l1,11,soft,.8);p.line([(px,py),P(px,py,25,an)],(255,70,40),2.2,glow=.9);p.disc(px,py,3.4,(36,37,40))
    p.poly([(140,20),(150,13),(150,27)],(20,80,40),glow=.08);p.poly([(290,20),(280,13),(280,27)],(20,80,40),glow=.08);p.save()
    p=Pic('hazard',(200,203,208),.6,.3);p.poly([(13,3),(23,19),(3,19)],(205,30,26),glow=.15);p.poly([(13,8.5),(18.6,17),(7.4,17)],(200,203,208),glow=0);p.save()
    # air conditioner with a small display between two round button pads; radio with a silver volume knob and a slot
    p=Pic('air_n2',(20,20,22),.72);p.shade(0,0,160,62,(34,34,37),(15,15,17));p.rect(52,14,108,48,(26,34,38),3,smooth=.95,metal=0);p.text(80,25,'24',19,(150,205,230),.7);p.text(80,41,'AUTO',9,(150,205,230),.6,'Medium')
    for cx in(24,136):
        p.disc(cx,32,20,(10,10,11));p.disc(cx,32,18.5,(44,45,48),smooth=.5);p.disc(cx,32,7,(22,22,24))
        for a in(0,90,180,270): x,y=P(cx,32,13,a);p.disc(x,y,1.7,W,glow=.5)
        p.text(cx,32,'A' if cx<80 else 'C',9,W,.7)
    for x in(68,92): p.rect(x-9,52,x+9,58,(48,49,52),1.5);p.disc(x,55,1.2,W,glow=.5)
    p.text(80,7,'CLIMATE',6.5,(150,152,156),.3,'Medium');p.save()
    p=Pic('audio_n2',(20,20,22),.75);p.shade(0,0,108,62,(32,32,35),(14,14,16));p.rect(40,0,68,62,(150,153,158),0,metal=.6,smooth=.55)
    for i in range(4):
        y=3+i*14.5
        for x in(3,91): p.rect(x,y,x+14,y+11,(46,47,50),1.5,smooth=.45);p.rect(x+4,y+4.5,x+10,y+6.2,(120,190,255) if i==2 else W,glow=.7)
    p.text(29,21,'<<',9,W,.6);p.text(79,21,'>>',9,W,.6);p.rect(20,38,88,42,(4,4,5),1,metal=0,smooth=.3);p.rect(20,45,38,58,(40,41,44),1.5);p.rect(70,45,88,58,(40,41,44),1.5);p.text(54,52,'FM/AM',7,(30,31,34),.05);p.save()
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
    # ---- figures of a digital speedometer (CabinGauges puts three of them side by side), the last place is empty
    p=Pic('digits',(9,14,22),.9)
    for i in range(10): p.text(13+i*26,20.5,str(i),43,(232,244,255),1)
    p.save()
    # ---- Sardor: rev counter with a hand, speed in figures on a display beside it
    p=Pic('clus_cobalt',(12,13,15),.6);p.disc(74,71,69,(52,54,58),metal=.6,smooth=.7);p.disc(74,71,65,(15,16,19),metal=0,smooth=.55);p.ring(74,71,69,(196,199,204),2.2,metal=.9,smooth=.8);p.ring(74,71,42,(60,110,150),.8,glow=.4)
    dial(p,74,71,63,8,1,1,17,'x1000 r/min',red=6.5,tint=(226,240,250),minor=2);b=(150,215,250);p.rect(156,8,412,134,(150,153,158),10,metal=.7,smooth=.6);p.rect(159,11,409,131,(9,14,22),8,smooth=.92,metal=0)
    p.text(352,74,'km/h',18,b,.8,'Medium');p.text(172,28,'D',22,(235,248,255),.95);p.text(396,28,'12:40',20,b,.85,anchor='rm');p.text(284,28,'24°C',18,b,.75);p.line([(170,42),(398,42)],(40,70,90),1,glow=.4);p.line([(170,103),(398,103)],(40,70,90),1,glow=.4)
    p.text(172,117,'38512 km',17,b,.8,anchor='lm');p.text(276,117,'E',14,b,.8);p.text(396,117,'F',14,b,.8)
    for i in range(8):p.rect(286+i*12.4,110,296+i*12.4,124,b if i<6 else (24,62,84),1,glow=.8 if i<6 else .15)
    p.save()
    # ---- Safar and Jayron: rev counter, big speedometer, fuel and temperature, all in silver rings
    p=Pic('clus_gentra',(13,13,15),.55)
    for cx,r in((66,58),(220,69),(374,58)): p.disc(cx,72,r+2,(52,54,58),metal=.6,smooth=.7);p.disc(cx,72,r-1.5,(16,17,19),metal=0,smooth=.5);p.ring(cx,72,r+2,(196,199,204),2.2,metal=.9,smooth=.8)
    g=(226,238,232);dial(p,66,72,55,8,1,1,14,'x1000',red=6.5,tint=g);dial(p,220,72,66,220,20,1,12.5,'km/h',tint=g,lr=.67);p.rect(196,112,244,125,(6,7,8),2,smooth=.8);p.text(220,118.5,'096420',12,(190,236,200),.8,'Medium')
    for cy,l0,l1,ic in((58,'E','F','fuel'),(104,'C','H','temp')):
        p.on(lambda d,f:d.arc(((374-30)*S,(cy-24)*S,(374+30)*S,(cy+36)*S),220,320,fill=f,width=int(1.8*S)),g,.8)
        for a_ in(-50,-25,0,25,50):p.line([P(374,cy+6,24,a_),P(374,cy+6,30,a_)],(255,70,50) if (a_==50 and ic=='temp') or (a_==-50 and ic=='fuel') else g,1.4,glow=.8)
        p.text(374-32,cy+2,l0,13,g);p.text(374+32,cy+2,l1,13,g);p.line([(374,cy+6),P(374,cy+6,26,18 if ic=='fuel' else -6)],(255,100,40),2,glow=.9);p.disc(374,cy+6,4,(40,41,44))
    p.poly([(150,16),(139,9),(139,23)][::1],(20,70,36),glow=.08);p.poly([(290,16),(301,9),(301,23)],(20,70,36),glow=.08);p.save()
    # ---- Legenda 1: flat black panel, white figures, no rings
    p=Pic('clus_nexia1',(11,11,12),.5);p.frame(2,2,438,132,(40,41,43),1.5,8);g=(238,236,226)
    dial(p,306,72,60,200,20,1,13.5,'km/h',tint=g);dial(p,150,72,60,8,1,1,15,'x1000 r/min',red=6,tint=g);p.rect(283,110,329,123,(6,6,7),2,smooth=.8);p.text(306,116.5,'231774',11.5,g,.7,'Medium')
    for cx,l0,l1,t_,an in((44,'C','H','TEMP',-10),(402,'E','F','FUEL',14)):
        for a_ in(-60,-30,0,30,60):p.line([P(cx,84,30,a_),P(cx,84,36,a_)],(255,70,50) if (a_==60 and t_=='TEMP') or (a_==-60 and t_=='FUEL') else g,1.5,glow=.8)
        p.text(cx-26,92,l0,13,g);p.text(cx+26,92,l1,13,g);p.text(cx,108,t_,10,(150,150,146),.5,'Medium');p.line([(cx,84),P(cx,84,30,an)],(255,100,40),2,glow=.9);p.disc(cx,84,5,(40,41,44))
    for i,c in enumerate(((60,14,12),(60,14,12),(58,44,8),(16,44,60))): p.rect(196+i*17,10,209+i*17,19,c,2,glow=.05)
    p.save()
    # ---- newer cars: two dials with a display between them, hands of its own
    p=Pic('clus_modern',(9,10,12),.7);b=(120,190,240)
    for cx in(78,374): p.disc(cx,77,72,(16,18,22));p.ring(cx,77,72,b,1.6,glow=.7);p.ring(cx,77,44,(40,66,88),.8,glow=.35)
    dial(p,78,77,66,8,1,1,18,'x1000',red=6.5,tint=(230,240,250));dial(p,374,77,66,220,20,1,12.5,'km/h',tint=(230,240,250),lr=.67);p.rect(166,10,286,144,(13,19,27),6,smooth=.92);p.text(226,30,'12:40',22,W,.9);p.text(226,54,'24°C',18,b,.85);p.text(226,120,'38 512 km',15,W,.7,'Medium');p.text(226,78,'TOSHKENT',12,b,.7,'Medium')
    for i in range(8):p.rect(182+i*11.4,94,191+i*11.4,104,(120,220,140) if i<6 else (30,40,46),1,glow=.7 if i<6 else .1)
    p.save()
    # ---- Burgut: the picture that its dashboard always had, without the painted hands (CabinGauges moves real ones)
    p=Pic('clus_tracker',(8,9,11),.8);b=(150,205,235)
    for cx in(96,351): p.disc(cx,97,76,(13,15,18));p.ring(cx,97,76,b,2.4,glow=.7)
    dial(p,96,97,72,8,1,1,18,'x1000',red=6.5,tint=(232,242,250),lr=.66);dial(p,351,97,72,220,20,1,14,'km/h',tint=(232,242,250),lr=.68);p.rect(181,28,266,158,(12,18,26),4,smooth=.92);p.text(223.5,52,'12:40',22,W,.9);p.text(223.5,88,'24°C',20,b,.85);p.text(223.5,116,'38 512 km',14.5,W,.75,'Medium')
    for i in range(8):p.rect(190+i*8.6,136,196.5+i*8.6,143,(120,220,140) if i<6 else (30,40,46),glow=.75 if i<6 else .1)
    p.save()
    # ---- Karvon: one round speedometer, fuel and temperature under it at the sides
    p=Pic('clus_damas',(12,12,13),.45);p.frame(1.5,1.5,218.5,108.5,(38,39,41),1.5,7);g=(238,236,226);dial(p,110,58,50,140,20,1,14,'km/h',tint=g);p.rect(90,90,130,102,(6,6,7),2,smooth=.8);p.text(110,96,'184305',11,g,.7,'Medium')
    for cx,l0,l1,t_,an in((30,'E','F','FUEL',10),(190,'C','H','TEMP',-12)):
        for a_ in(-55,0,55):p.line([P(cx,66,20,a_),P(cx,66,26,a_)],(255,70,50) if (a_==55 and t_=='TEMP') or (a_==-55 and t_=='FUEL') else g,1.5,glow=.8)
        p.text(cx-20,74,l0,12,g);p.text(cx+20,74,l1,12,g);p.text(cx,88,t_,9.5,(150,150,146),.5,'Medium');p.line([(cx,66),P(cx,66,21,an)],(255,100,40),2,glow=.9);p.disc(cx,66,4,(40,41,44))
    p.save()
    # ---- radios and heaters of the older cars
    p=Pic('radio_2din',(120,122,126),.5,.45);p.shade(0,0,228,118,(150,152,156),(104,106,110));p.rect(12,8,216,42,(5,12,16),4,smooth=.95,metal=0,glow=.04);c=(120,225,190);p.text(22,19,'FM2   103.0',17,c,.9,anchor='lm');p.text(206,19,'12:40',17,c,.9,anchor='rm');p.text(22,34,'TOSHKENT  MP3',11,c,.7,'Medium','lm');p.rect(38,48,190,53,(4,4,5),2,metal=0)
    for x in(30,198):p.disc(x,80,18,(12,12,13),metal=0);p.disc(x,80,16,(66,68,72),metal=.6,smooth=.6);p.disc(x,80,11,(34,35,38),metal=.1);p.line([P(x,80,4,-40),P(x,80,10,-40)],W,2,glow=.6)
    for r_ in range(2):
        for i in range(4):x=57+i*29;y=61+r_*25;p.rect(x,y,x+26,y+19,(44,45,48),3,smooth=.4,metal=0);p.text(x+13,y+9.5,(('1','2','3','4'),('AM','FM','CD','AS'))[r_][i],12,(214,232,226),.7,'Medium')
    p.save()
    p=Pic('radio_n1',(18,18,19),.55);p.frame(1,1,227,55,(62,63,66),1.2,3);p.rect(56,7,172,24,(6,14,8),2,smooth=.9,glow=.04);p.text(62,15.5,'FM 101.5',14,(120,235,130),.9,anchor='lm');p.text(166,15.5,'12:40',12,(120,235,130),.85,anchor='rm');p.rect(56,29,172,38,(3,3,4),1.5)
    for x in(27,201):p.disc(x,24,17,(8,8,9));p.disc(x,24,14.5,(54,55,58),metal=.4,smooth=.6);p.line([P(x,24,5,-60),P(x,24,13,-60)],W,2,glow=.5)
    for i in range(6):p.rect(58+i*19,42,74+i*19,51,(44,45,48),1.5);p.text(66+i*19,46.5,str(i+1),9.5,W,.7)
    p.save()
    p=Pic('clima_slide',(24,24,26),.35)
    for y,cA,cB,k in((16,(70,130,235),(255,80,60),62),(38,(190,190,186),(190,190,186),34)):
        p.rect(14,y-3,148,y+3,(5,5,6),2)
        for i in range(9):p.line([(18+i*15.8,y+6),(18+i*15.8,y+10)],tuple(int(cA[j]+(cB[j]-cA[j])*i/8) for j in range(3)),1.6,glow=.7)
        p.rect(14+k,y-7,24+k,y+7,(74,75,78),2,smooth=.5);p.line([(19+k,y-6),(19+k,y+6)],W,1.2,glow=.5)
    for a_ in range(-90,91,45):p.line([P(186,30,22,a_),P(186,30,26,a_)],W,1.8,glow=.75)
    p.text(186,50,'0 1 2 3 4',9,(160,160,156),.5,'Medium');p.disc(186,30,19,(12,12,13));p.disc(186,30,17,(48,49,52),smooth=.5);p.line([P(186,30,5,-45),P(186,30,16,-45)],W,2.2,glow=.6);p.save()
    im=Image.effect_noise((96*S//2,96*S//2),26).resize((96*S,96*S)).filter(ImageFilter.GaussianBlur(1.2))
    for name,base,l1,l2 in(('seat',(62,64,70),(92,96,106),(40,42,48)),('seat2',(140,140,138),(118,120,124),(166,165,160))):
        p=Pic(name,base,.04)
        if name=='seat':
            for i in range(-12,13):p.line([(i*12,0),(i*12+96,96)],l1,1.1);p.line([(i*12+96,0),(i*12,96)],l2,1.1)
        else:
            for i in range(13):p.rect(i*8,0,i*8+3,96,l1);p.rect(i*8+4.6,0,i*8+5.6,96,l2)
        p.a=ImageChops.overlay(p.a,Image.merge('RGB',(im,im,im)));p.save()
    p=Pic('seat_t',(112,109,113),.05);rs=__import__('numpy').random.default_rng(7)           # Tico made in Asaka: grey cloth with small light, rose and blue flecks
    for i in range(16):p.rect(0,i*4+3,64,i*4+3.7,(92,89,94))
    for i in range(150):
        x,y=rs.uniform(0,64,2);l=rs.uniform(1.6,4.2);p.line([(x,y),(x+l,y+rs.uniform(-1.2,1.2))],[(176,170,170),(158,128,136),(116,124,150),(70,68,74)][rs.integers(4)],.8)
    p.a=ImageChops.overlay(p.a,Image.merge('RGB',(im,im,im)).resize(p.a.size));p.save()
    p=Pic('seat_mz',(66,68,78),.05);rs=__import__('numpy').random.default_rng(11)          # Matiz: dark grey blue cloth, thin dark curves, small green and orange flecks
    for i in range(26):
        x,y=rs.uniform(0,46),rs.uniform(0,64);a=rs.uniform(0,360);r=rs.uniform(8,22);p.on(lambda d,f:d.arc(((x-r)*S,(y-r)*S,(x+r)*S,(y+r)*S),a,a+rs.uniform(50,110),fill=f,width=int(.8*S)),[(34,36,44),(112,116,130)][i%2])
    for i in range(16):
        x,y=rs.uniform(1,44),rs.uniform(1,62);p.line([(x,y),(x+1.8,y+1.2)],[(60,190,150),(226,140,70),(110,110,220)][i%3],1.5)
    p.a=ImageChops.overlay(p.a,Image.merge('RGB',(im,im,im)).resize(p.a.size));p.save()
    # ---- Legenda 1 after photos: speedometer in the middle, temperature on the left, fuel on the right; heater with three knobs; cassette radio
    p=Pic('clus_nexia1',(24,22,21),.5);g=(236,236,230);arc=lambda x,y,r,a,b,c,w:p.on(lambda d,f:d.arc(((x-r)*S,(y-r)*S,(x+r)*S,(y+r)*S),a-90,b-90,fill=f,width=int(w*S)),c,.7)
    p.rect(8,14,134,112,(17,16,16),24);p.rect(306,14,432,112,(17,16,16),24);p.disc(220,84,82,(17,16,16));p.rect(138,112,302,134,(24,22,21));p.rect(8,114,432,130,(15,14,14),6)
    for i in range(41):
        a=-90+202*i/40;big=i%4==0;p.line([P(220,84,64 if big else 69,a),P(220,84,76,a)],g,2.2 if big else 1.2,glow=.8)
        if big: x,y=P(220,84,51,a);p.text(x,y,str(i*5),13.5,g,.85)
    p.text(172,106,'km/h',9,g,.7,'Medium');p.rect(196,58,244,69,(8,8,8),1);p.text(220,63.5,'138630',11,(214,210,196),.6);p.rect(204,92,238,102,(8,8,8),1);p.text(221,97,'406',9.5,(214,210,196),.6)
    for px,py,l0,l1,a0,a1,an,hot in((92,92,'C','H',-78,8,-40,1),(348,92,'F','E',-8,78,40,1)):
        arc(px,py,56,a0,a1,g,1.6);n_=1 if px<200 else 0
        for i in range(5): a=a0+(a1-a0)*i/4;p.line([P(px,py,48,a),P(px,py,57,a)],(230,50,36) if i==4 else g,2.2,glow=.8)
        x,y=P(px,py,66,a0-4 if px>200 else a0-12);p.text(x+(6 if px>200 else 0),y+4,l0,11,g,.8);x,y=P(px,py,66,a1+(12 if px<200 else 10));p.text(x,y,l1,11,g,.8);p.line([(px,py),P(px,py,46,an)],g,2.4,glow=.8);p.disc(px,py,5,(60,58,56))
    p.poly([(150,24),(160,17),(160,31)],(20,90,40),glow=.1);p.poly([(290,24),(280,17),(280,31)],(20,90,40),glow=.1)
    for x,c in((80,(120,60,10)),(98,(110,16,12)),(116,(110,16,12)),(134,(110,16,12)),(360,(110,16,12))): p.rect(x-5,118,x+5,126,c,2,glow=.12)
    p.save()
    p=Pic('clima_o1',(40,41,44),.35);p.frame(1,1,227,81,(24,24,26),1.4,3);BL,RD=(70,150,190),(200,60,50)
    for cx,r in((38,31),(114,33),(190,33)): p.disc(cx,50,r-6,(20,20,22))
    for i,t in enumerate(('0','1','2','3','4')): x,y=P(38,50,33,-60+38*i);p.disc(x,y,5,(26,27,29));p.text(x,y,t,7,W,.5)
    for i in range(5): x,y=P(114,50,35,-80+40*i);p.disc(x,y,5,(26,27,29));p.disc(x,y,1.6,W,glow=.5)
    for i in range(7): a=-105+35*i;p.line([P(190,50,30,a-12),P(190,50,30,a+12)],(BL,BL,(150,170,180),W,(210,150,140),RD,RD)[i],3.4,glow=.35)
    p.rect(8,5,30,14,(20,20,22),4);p.disc(14,9.5,1.4,(230,150,40),glow=.5);p.rect(52,5,76,14,(20,20,22),4);p.save()
    p=Pic('radio_o1',(20,20,21),.6);p.frame(1,1,227,69,(56,57,60),1.2,2);p.rect(84,6,222,30,(12,12,13),2);p.rect(106,10,184,26,(6,6,7),1);p.text(145,18,'AUTO REVERSE',7,(190,192,196),.3,'Medium');p.rect(90,9,100,27,(150,152,156),1,metal=.5)
    for x in(192,206): p.rect(x,10,x+12,24,(170,172,176),1,metal=.5)
    for x,t in((60,'AM/FM'),): p.rect(60,7,80,17,(36,37,39),2);p.text(70,12,'AM',6.5,W,.5);p.rect(60,20,80,30,(36,37,39),2);p.text(70,25,'BAND',6,W,.5)
    p.rect(60,35,80,64,(36,37,39),3);p.text(70,50,'TUN',7,W,.5)
    for i in range(3): p.rect(86+i*23,38,107+i*23,62,(38,39,41),2);p.text(96+i*23,45,str(i+1),8.5,W,.5)
    p.rect(160,37,220,63,(12,12,13),2);p.rect(166,41,214,59,(112,112,92),1,glow=.06,smooth=.9);p.text(190,50,'101.5',13,(28,30,20),0)
    for x in(16,42): p.disc(x,12,5,(44,45,48))
    p.disc(29,44,20,(32,33,35));p.save()
    p=Pic('seat_n2',(54,54,58),.05)                     # dark cloth with a fine grid and one seam
    for y in range(0,96,3):
        for x in range(0,60,3): p.rect(x+.3+(y//3%2)*.8,y+.3,x+1.7+(y//3%2)*.8,y+1.8,(86,86,91))
    p.line([(0,58),(60,58)],(26,26,28),1.6);p.line([(0,59.6),(60,59.6)],(98,98,103),.7);p.save()
    p=Pic('clock',(6,12,16),.9);p.text(40,15,'12:40',24,(110,220,190),.95);p.save()
    p=Pic('airbag',(74,75,79),.26);p.text(35,11,'AIRBAG',15,(112,113,117),None,'Medium');p.save()
    p=Pic('lights',(24,24,26),.6);p.disc(42,42,34,(10,10,11));p.disc(42,42,30,(60,61,64),metal=.4,smooth=.5);p.line([P(42,42,10,-30),P(42,42,27,-30)],W,3,glow=.7);p.rect(90,16,136,38,(46,47,50),3);p.rect(90,46,136,68,(46,47,50),3);p.text(113,27,'0  1  2',12,W,.6,'Medium');p.text(113,57,'FOG',12,W,.6,'Medium');p.save()
    p=Pic('pedal',(18,18,19),.2);[p.rect(5,6+i*11,35,11+i*11,(46,46,48),2) for i in range(5)];p.save()
    p=Pic('grain',(74,75,79),.26);p.a=ImageChops.overlay(p.a,Image.merge('RGB',[im.resize((84*S,84*S))]*3));p.save()
    p=Pic('wood',(98,44,22),.86);import numpy as np;h_,w_=p.a.height,p.a.width;yy,xx=np.mgrid[0:h_,0:w_]/h_;rs=np.random.RandomState(4);u=yy*2.2+.35*np.sin(xx*1.9)+.22*np.sin(xx*4.3+yy*3)
    for _ in range(9): cx,cy,r_=rs.rand()*w_/h_,rs.rand(),.10+.16*rs.rand();u+=.9*np.exp(-(((xx-cx)/r_)**2+((yy-cy)/r_/.8)**2))
    t_=.5+.5*np.sin(u*9+.9*np.sin(xx*7+yy*5)+.8*np.sin(xx*17-yy*9));t_=(.34*t_+.66*np.asarray(Image.fromarray((rs.rand(h_//3,w_//10)*255).astype('uint8')).resize((w_,h_),3))/255.)[...,None];p.a=Image.fromarray((np.array([58,20,10])*(1-t_)+np.array([150,74,34])*t_).astype('uint8'));p.save()
    p=Pic('wood_oak',(150,116,84),.30);h_,w_=p.a.height,p.a.width;yy,xx=np.mgrid[0:h_,0:w_]/h_;rs=np.random.RandomState(7);u=yy*5+.5*np.sin(xx*2.1+1)+.25*np.sin(xx*5.3+yy*4);t_=.5+.5*np.sin(u*8)
    n_=np.asarray(Image.fromarray((rs.rand(h_,w_//40)*255).astype('uint8')).resize((w_,h_),3))/255.;t_=np.clip(.35*t_+.65*n_,0,1)[...,None];p.a=Image.fromarray((np.array([112,82,56])*(1-t_)+np.array([176,140,102])*t_).astype('uint8'));p.save()
    p=Pic('wheel_mark',(14,14,16),.9);p.ring(32,32,29,(200,203,208),3,metal=1,smooth=.9)
    for q in(1,-1):p.poly([(32+q*2,48),(32+q*20,20),(32+q*2,33)],(200,203,208),metal=1,smooth=.9);p.poly([(32+q*2,28),(32+q*20,17),(32+q*2,16)],(200,203,208),metal=1,smooth=.9)
    p.save()
    al.save(M+'cabin_albedo.png');ma.save(M+'cabin_mask.png')
BOX['ev']=(166,62,410,176);BOX['map_in']=(278,570,582,746)          # parts of pictures above, for the screens of electric cars
if __name__=='__main__': main(sys.argv[1])
