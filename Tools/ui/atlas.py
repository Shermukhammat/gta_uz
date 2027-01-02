"""Draws every HUD and menu picture into one 2048 atlas + a text file with the rectangles (read by UiSkin.cs)."""
import cairocffi as C, math, numpy as np, os
from PIL import Image
from logo import mark, star, lin, rad, surf, TEAL, TEAL_L, TEAL_D, SUN, SUN_L, RED, INK
FONTS=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../Game/Assets/UI/Fonts/')
P=math.pi; ITEMS=[]     # name, w, h, painter(c,w,h), border
def item(name,w,h=None,b=0):
    def deco(f): ITEMS.append((name,w,h or w,f,b)); return f
    return deco
def rr(c,x,y,w,h,r):
    c.new_sub_path(); c.arc(x+w-r,y+r,r,-P/2,0); c.arc(x+w-r,y+h-r,r,0,P/2); c.arc(x+r,y+h-r,r,P/2,P); c.arc(x+r,y+r,r,P,1.5*P); c.close_path()
# ------------------------------------------------------------------ icons, drawn in a 100 x 100 box, white
def icon(name,size=128):
    def deco(f):
        def paint(c,w,h):
            c.scale(w/100,h/100); c.set_source_rgb(1,1,1); c.set_line_width(7.5); c.set_line_cap(C.LINE_CAP_ROUND); c.set_line_join(C.LINE_JOIN_ROUND); f(c)
        ITEMS.append((name,size,size,paint,0)); return f
    return deco
def poly(c,*p,close=True):
    c.move_to(*p[0]); [c.line_to(*q) for q in p[1:]]
    if close: c.close_path()
def cut(c): c.set_operator(C.OPERATOR_DEST_OUT)
def over(c): c.set_operator(C.OPERATOR_OVER)
@icon('left',160)
def _(c): poly(c,(66,20),(66,80),(24,50)); c.fill_preserve(); c.set_line_width(10); c.stroke()
@icon('right',160)
def _(c): poly(c,(34,20),(34,80),(76,50)); c.fill_preserve(); c.set_line_width(10); c.stroke()
@icon('handbrake',160)
def _(c):
    c.set_line_width(7); c.arc(50,50,25,0,2*P); c.stroke()
    for s in (0,P): c.new_sub_path(); c.arc(50,50,38,s-P*.30,s+P*.30); c.stroke()
    c.select_font_face('Barlow Condensed',C.FONT_SLANT_NORMAL,C.FONT_WEIGHT_BOLD); c.set_font_size(42); e=c.text_extents('P'); c.move_to(50-e[2]/2-e[0],50-e[3]/2-e[1]); c.show_text('P')
@icon('horn')
def _(c):
    poly(c,(20,40),(20,60),(34,60),(58,78),(58,22),(34,40)); c.fill_preserve(); c.stroke()
    for r in (16,29): c.new_sub_path(); c.arc(62,50,r,-P*.27,P*.27); c.stroke()
@icon('lights')
def _(c):
    c.move_to(52,20); c.curve_to(88,20,88,80,52,80); c.curve_to(44,66,44,34,52,20); c.close_path(); c.fill_preserve(); c.stroke()
    for y in (26,42,58,74): c.move_to(34,y+3); c.line_to(12,y+9); c.stroke()
@icon('engine')
def _(c): c.set_line_width(9); c.new_sub_path(); c.arc(50,54,30,-P*.5+.62,P*1.5-.62); c.stroke(); c.move_to(50,14); c.line_to(50,48); c.stroke()      # the sign on start buttons
@icon('camera')
def _(c):
    rr(c,14,32,54,40,8); c.fill(); poly(c,(73,46),(88,36),(88,68),(73,58)); c.fill_preserve(); c.set_line_width(4); c.stroke(); cut(c); c.arc(41,52,11,0,2*P); c.fill(); over(c); c.arc(41,52,5,0,2*P); c.fill()
@icon('pause')
def _(c): rr(c,28,22,15,56,5); c.fill(); rr(c,57,22,15,56,5); c.fill()
def carfront(c,x,y,s):
    c.save(); c.translate(x,y); c.scale(s,s)
    c.move_to(-26,-4); c.curve_to(-22,-22,-18,-26,-12,-26); c.line_to(12,-26); c.curve_to(18,-26,22,-22,26,-4); c.close_path(); c.fill()
    rr(c,-32,-7,64,27,8); c.fill(); rr(c,-29,14,13,14,3); c.fill(); rr(c,16,14,13,14,3); c.fill()
    cut(c); c.move_to(-19,-7); c.curve_to(-16,-18,-14,-20,-10,-20); c.line_to(10,-20); c.curve_to(14,-20,16,-18,19,-7); c.close_path(); c.fill()
    for q in (-21,21): c.arc(q,5,5,0,2*P); c.fill()
    rr(c,-10,3,20,5,2); c.fill(); over(c); c.restore()
@icon('car')
def _(c): carfront(c,50,52,1.28)
@icon('taxi')
def _(c):
    carfront(c,50,60,1.22); rr(c,34,13,32,13,4); c.fill()
@icon('home')
def _(c):
    poly(c,(10,50),(50,16),(90,50),close=False); c.set_line_width(9); c.stroke(); poly(c,(22,48),(50,25),(78,48),(78,84),(22,84)); c.fill(); cut(c); rr(c,40,56,20,30,3); c.fill(); over(c)
@icon('garage')
def _(c):
    poly(c,(10,40),(50,16),(90,40),(90,86),(10,86)); c.fill(); cut(c); rr(c,21,47,58,40,3); c.fill(); over(c); carfront(c,50,70,.80)
@icon('enter_car',160)
def _(c): carfront(c,62,60,.92); c.set_line_width(7); c.move_to(8,30); c.line_to(32,30); c.stroke(); poly(c,(24,19),(36,30),(24,41),close=False); c.stroke()
@icon('exit_car',160)
def _(c):
    c.set_line_width(7); rr(c,16,16,42,68,6); c.stroke(); cut(c); c.rectangle(50,36,16,28); c.fill(); over(c); c.move_to(42,50); c.line_to(84,50); c.stroke(); poly(c,(70,35),(85,50),(70,65),close=False); c.stroke()
def man(c,run):
    c.arc(56 if run else 50,18,9,0,2*P); c.fill(); c.set_line_width(9)
    if run:
        poly(c,(53,32),(44,56),close=False); c.stroke(); poly(c,(44,56),(58,68),(52,86),close=False); c.stroke(); poly(c,(44,56),(33,70),(16,70),close=False); c.stroke()
        c.set_line_width(7.5); poly(c,(52,34),(66,46),(80,41),close=False); c.stroke(); poly(c,(51,34),(35,37),(29,50),close=False); c.stroke()
    else:
        c.set_line_width(13); poly(c,(50,34),(50,56),close=False); c.stroke(); c.set_line_width(9); poly(c,(47,58),(42,86),close=False); c.stroke(); poly(c,(53,58),(58,86),close=False); c.stroke(); c.set_line_width(7.5); poly(c,(44,33),(34,56),close=False); c.stroke(); poly(c,(56,33),(66,56),close=False); c.stroke()
@icon('run',160)
def _(c): man(c,True)
@icon('walk')
def _(c): man(c,False)
@icon('jump',160)
def _(c): poly(c,(22,56),(50,28),(78,56),close=False); c.set_line_width(11); c.stroke(); poly(c,(22,80),(50,52),(78,80),close=False); c.stroke()
@icon('reset')
def _(c):
    c.set_line_width(9); c.arc(50,52,27,-P*.28,P*1.32); c.stroke(); poly(c,(62,12),(66,36),(86,24)); c.fill_preserve(); c.set_line_width(4); c.stroke()
@icon('settings')
def _(c):
    for i in range(8):
        c.save(); c.translate(50,50); c.rotate(i*P/4); rr(c,-8,-42,16,20,4); c.fill(); c.restore()
    c.arc(50,50,29,0,2*P); c.fill(); cut(c); c.arc(50,50,13,0,2*P); c.fill(); over(c)
@icon('map')
def _(c):
    poly(c,(14,26),(37,16),(37,74),(14,84)); c.fill(); poly(c,(41,16),(60,26),(60,84),(41,74)); c.fill(); poly(c,(64,26),(87,16),(87,74),(64,84)); c.fill()
@icon('play')
def _(c): poly(c,(34,22),(34,78),(80,50)); c.fill_preserve(); c.stroke()
@icon('back')
def _(c): c.set_line_width(11); poly(c,(60,22),(32,50),(60,78),close=False); c.stroke()
@icon('next')
def _(c): c.set_line_width(11); poly(c,(40,22),(68,50),(40,78),close=False); c.stroke()
@icon('close')
def _(c): c.set_line_width(11); c.move_to(26,26); c.line_to(74,74); c.move_to(74,26); c.line_to(26,74); c.stroke()
@icon('check')
def _(c): c.set_line_width(12); poly(c,(22,52),(42,72),(78,30),close=False); c.stroke()
@icon('info')
def _(c): c.arc(50,50,36,0,2*P); c.stroke(); c.arc(50,31,5.5,0,2*P); c.fill(); rr(c,45,43,10,29,4); c.fill()
@icon('sound')
def _(c): poly(c,(16,40),(16,60),(30,60),(48,76),(48,24),(30,40)); c.fill_preserve(); c.stroke(); [(c.new_sub_path(),c.arc(52,50,r,-P*.25,P*.25),c.stroke()) for r in (15,28)]
@icon('music')
def _(c): c.arc(30,72,12,0,2*P); c.fill(); c.arc(70,64,12,0,2*P); c.fill(); c.move_to(38.5,72); c.line_to(38.5,26); c.line_to(78.5,18); c.line_to(78.5,64); c.stroke(); poly(c,(38.5,26),(78.5,18),(78.5,32),(38.5,40)); c.fill()
@icon('graphics')
def _(c): rr(c,12,20,76,48,7); c.stroke(); poly(c,(22,60),(40,38),(52,50),(62,40),(78,60)); c.fill(); c.move_to(34,84); c.line_to(66,84); c.stroke()
@icon('wheel')
def _(c): c.arc(50,50,35,0,2*P); c.set_line_width(9); c.stroke(); c.arc(50,52,9,0,2*P); c.fill(); c.move_to(18,48); c.line_to(82,48); c.stroke(); c.move_to(50,54); c.line_to(50,82); c.stroke()
@icon('tilt')
def _(c):
    c.save(); c.translate(50,52); c.rotate(-.35); rr(c,-32,-18,64,36,7); c.stroke(); c.restore(); c.set_line_width(6); c.new_sub_path(); c.arc(50,56,46,-P*.80,-P*.62); c.stroke(); c.new_sub_path(); c.arc(50,56,46,-P*.38,-P*.20); c.stroke()
@icon('buttons')
def _(c): rr(c,8,28,38,44,9); c.stroke(); rr(c,54,28,38,44,9); c.stroke(); poly(c,(31,40),(31,60),(19,50)); c.fill(); poly(c,(69,40),(69,60),(81,50)); c.fill()
@icon('lock')
def _(c): rr(c,24,44,52,40,8); c.fill(); c.new_sub_path(); c.arc(50,42,17,P,0); c.set_line_width(9); c.stroke()
@icon('star')
def _(c): star(c,50,50,40); c.fill()
@icon('pin')
def _(c): c.new_sub_path(); c.arc(50,40,26,P*.83,P*.17); c.line_to(50,90); c.close_path(); c.fill(); cut(c); c.arc(50,40,10.5,0,2*P); c.fill(); over(c)
@icon('arrow_me')
def _(c): poly(c,(50,8),(82,88),(50,70),(18,88)); c.set_source_rgba(0,0,0,.55); c.set_line_width(12); c.stroke_preserve(); c.set_source_rgb(1,1,1); c.fill()
@icon('dot',64)
def _(c): c.arc(50,50,34,0,2*P); c.set_source_rgba(0,0,0,.6); c.fill(); c.arc(50,50,24,0,2*P); c.set_source_rgb(1,1,1); c.fill()
@icon('exit_game')
def _(c): c.new_sub_path(); c.arc(50,54,30,-P*.32,P*1.32); c.set_line_width(9); c.stroke(); c.move_to(50,14); c.line_to(50,48); c.stroke()
# points of interest
@icon('poi_fuel',96)
def _(c): rr(c,22,16,36,68,6); c.fill(); cut(c); rr(c,29,24,22,16,3); c.fill(); over(c); c.set_line_width(6); c.move_to(58,46); c.curve_to(70,46,66,70,74,70); c.curve_to(82,70,80,50,80,40); c.line_to(68,26); c.stroke()
@icon('poi_food',96)
def _(c): c.set_line_width(6); [(c.move_to(x,16),c.line_to(x,36),c.stroke()) for x in (28,37,46)]; c.move_to(28,36); c.curve_to(28,50,46,50,46,36); c.stroke(); c.set_line_width(8); c.move_to(37,46); c.line_to(37,84); c.stroke(); c.move_to(66,84); c.line_to(66,16); c.curve_to(80,24,80,46,68,52); c.stroke()
@icon('poi_shop',96)
def _(c): poly(c,(20,34),(80,34),(74,84),(26,84)); c.fill_preserve(); c.set_line_width(5); c.stroke(); c.set_line_width(7); c.new_sub_path(); c.arc(50,34,16,P,0); c.stroke()
@icon('poi_mosque',96)
def _(c): c.move_to(24,56); c.curve_to(24,36,44,34,50,20); c.curve_to(56,34,76,36,76,56); c.close_path(); c.fill(); c.rectangle(20,58,60,26); c.fill(); cut(c); c.move_to(42,84); c.line_to(42,72); c.new_sub_path(); c.arc(50,72,8,P,0); c.line_to(58,84); c.line_to(42,84); c.fill(); over(c); c.rectangle(8,34,7,50); c.fill(); c.rectangle(85,34,7,50); c.fill(); c.move_to(50,20); c.line_to(50,9); c.set_line_width(4); c.stroke()
@icon('poi_metro',96)
def _(c): c.set_line_width(12); poly(c,(18,78),(30,26),(50,62),(70,26),(82,78),close=False); c.stroke()
@icon('poi_bus',96)
def _(c): rr(c,20,14,60,62,9); c.fill(); rr(c,26,72,12,14,3); c.fill(); rr(c,62,72,12,14,3); c.fill(); cut(c); rr(c,27,24,46,24,4); c.fill(); c.arc(33,62,5,0,7); c.fill(); c.arc(67,62,5,0,7); c.fill(); over(c)
@icon('poi_park',96)
def _(c): c.arc(50,34,20,0,7); c.fill(); c.arc(34,48,16,0,7); c.fill(); c.arc(66,48,16,0,7); c.fill(); c.rectangle(45,56,10,30); c.fill()
@icon('poi_station',96)
def _(c): rr(c,26,12,48,58,12); c.fill(); cut(c); rr(c,33,24,34,20,4); c.fill(); c.arc(38,58,4.5,0,7); c.fill(); c.arc(62,58,4.5,0,7); c.fill(); over(c); c.set_line_width(7); c.move_to(34,74); c.line_to(24,88); c.move_to(66,74); c.line_to(76,88); c.stroke()
@icon('poi_service',96)
def _(c): c.set_line_width(13); c.move_to(30,72); c.line_to(58,44); c.stroke(); c.arc(66,34,20,0,7); c.fill(); cut(c); poly(c,(66,34),(74,8),(96,26)); c.fill(); over(c)
@icon('poi_charge',96)            # charging station: a post with a bolt and its cable
def _(c): rr(c,20,14,40,72,8); c.fill(); cut(c); poly(c,(45,24),(29,51),(39,51),(35,74),(53,45),(43,45)); c.fill(); over(c); c.set_line_width(6); c.move_to(60,44); c.curve_to(73,44,64,74,73,76); c.curve_to(82,76,80,60,80,48); c.stroke(); rr(c,72,34,16,17,3); c.fill(); c.set_line_width(4.5); [(c.move_to(x,34),c.line_to(x,24),c.stroke()) for x in (76.5,83.5)]
@icon('sun',96)                   # beside the clock
def _(c):
    c.arc(50,50,18.5,0,7); c.fill(); c.set_line_width(8)
    for i in range(8): a=i*P/4; c.move_to(50+30*math.cos(a),50+30*math.sin(a)); c.line_to(50+41*math.cos(a),50+41*math.sin(a)); c.stroke()
@icon('moon',96)
def _(c): c.arc(50,50,37,0,7); c.fill(); cut(c); c.arc(66,38,32,0,7); c.fill(); over(c)
@icon('bolt',96)
def _(c): poly(c,(59,9),(25,55),(47,55),(40,91),(75,43),(53,43)); c.fill_preserve(); c.set_line_width(6); c.stroke()
@icon('gas_bottle',96)            # propane, methane
def _(c): rr(c,27,31,46,58,17); c.fill(); c.rectangle(44,22,12,12); c.fill(); c.set_line_width(6); rr(c,36,11,28,15,5); c.stroke(); cut(c); c.rectangle(27,51,46,5.5); c.fill(); over(c)
@icon('poi_jet',96)               # the player's hangar: a fighter jet from above
def _(c):
    r=[(50,3),(54.5,19),(57,37),(62,45),(95,70),(95,79),(63,75),(61.5,81),(75,91),(75,97),(54,94)]
    poly(c,*r,*[(100-x,y) for x,y in reversed(r[1:])]); c.set_line_width(2.5); c.fill_preserve(); c.stroke()
    cut(c); c.save(); c.translate(50,31); c.scale(2.6,9); c.arc(0,0,1,0,2*P); c.restore(); c.fill(); over(c)
@icon('legs')                     # the wheels of a plane, seen from the front
def _(c):
    rr(c,10,12,80,13,6.5); c.fill(); c.rectangle(44.5,22,11,50); c.fill(); c.set_line_width(6); c.move_to(24,24); c.line_to(48,54); c.stroke()
    c.set_line_width(8); c.move_to(32,74); c.line_to(68,74); c.stroke()
    for x in (18,63): rr(c,x,55,19,37,7.5); c.fill()
@icon('landing')                  # a plane that comes down to the runway
def _(c):
    c.set_line_width(8); c.move_to(12,90); c.line_to(88,90); c.stroke(); c.save(); c.translate(49,45); c.rotate(.30); c.set_line_width(4)
    for p in (((-41,-5),(-46,-25),(-38,-25),(-22,-6)),((-2,-3),(-13,-23),(-4,-23),(17,-4)),((-3,3),(-22,29),(-10,29),(20,3))): poly(c,*p); c.fill_preserve(); c.stroke()
    rr(c,-43,-8,87,16,8); c.fill(); c.restore()
@icon('hover')                    # a fighter that stands in the air on its jets, seen from the front
def _(c):
    c.set_line_width(3)
    for k in (1,-1):
        X=lambda x: 50+k*x
        poly(c,(X(0),33),(X(45),45),(X(45),50),(X(0),47)); c.fill_preserve(); c.stroke(); poly(c,(X(7),34),(X(20),9),(X(25),9),(X(15),38)); c.fill_preserve(); c.stroke()
    c.save(); c.translate(50,38); c.scale(13,12); c.arc(0,0,1,0,2*P); c.restore(); c.fill()
    for x in (33,67): c.rectangle(x-4.5,59,9,16); c.fill(); poly(c,(x-13,74),(x+13,74),(x,91)); c.fill_preserve(); c.stroke()
@icon('eject')                    # a parachute with somebody below it
def _(c):
    c.move_to(8,46); c.curve_to(10,0,90,0,92,46); c.curve_to(85,37,71,37,64,46); c.curve_to(58,37,42,37,36,46); c.curve_to(29,37,15,37,8,46); c.close_path(); c.fill()
    c.set_line_width(4)
    for x,t in ((10,47),(36,49),(64,51),(90,53)): c.move_to(x,46); c.line_to(t,70); c.stroke()
    c.arc(50,71,7,0,2*P); c.fill(); rr(c,42,79,16,17,6); c.fill()
@icon('tow')                      # tow truck with its hook
def _(c):
    poly(c,(56,34),(74,34),(84,52),(94,56),(94,74),(8,74),(8,60),(56,60)); c.fill_preserve(); c.set_line_width(4); c.stroke(); cut(c); poly(c,(63,41),(71,41),(77,52),(63,52)); c.fill()
    for x in (26,76): c.arc(x,75,13,0,7); c.fill()
    over(c)
    for x in (26,76): c.arc(x,75,9,0,7); c.fill()
    c.set_line_width(7); poly(c,(50,58),(18,22),close=False); c.stroke(); c.set_line_width(4.5); c.move_to(18,22); c.line_to(18,38); c.stroke(); c.new_sub_path(); c.arc(14.5,43,5.5,-P*.35,P*.95); c.stroke()
@icon('poi_race',96)              # street races: a chequered flag in the wind
def _(c):
    w=lambda x: 4.5*math.sin((x-25)/64*2*P); X=[25+16*i for i in range(5)]; Y=[12,28,44,60]; c.set_line_width(7.5); c.move_to(20,10); c.line_to(20,93); c.stroke()
    for i in range(4):
        for j in range(3):
            q=[(X[i],Y[j]+w(X[i])),(X[i+1],Y[j]+w(X[i+1])),(X[i+1],Y[j+1]+w(X[i+1])),(X[i],Y[j+1]+w(X[i]))]
            if (i+j)%2==0: poly(c,*q); c.fill()
    c.set_line_width(3.5)
    for y in (12,60): poly(c,*[(25+4*k,y+w(25+4*k)) for k in range(17)],close=False); c.stroke()
    c.move_to(89,12+w(89)); c.line_to(89,60+w(89)); c.stroke()
@icon('poi_bazaar',96)
def _(c): poly(c,(16,20),(84,20),(92,42),(8,42)); c.fill(); [(c.new_sub_path(),c.arc(18.5+i*21,42,10.5,0,P),c.fill()) for i in range(4)]; c.rectangle(18,56,64,28); c.fill(); cut(c); c.rectangle(28,62,18,22); c.fill(); over(c)
# ------------------------------------------------------------------ the phone of the hero
@icon('phone')
def _(c):
    c.save(); c.translate(50,50); c.rotate(.21); rr(c,-22,-40,44,80,9); c.fill(); cut(c); rr(c,-16,-33,32,60,3); c.fill(); over(c); rr(c,-7,30,14,3.5,1.7); cut(c); c.fill(); over(c)
    for x in (-7,7):
        for y in (-20,-5,10): rr(c,x-4.5,y-4.5,9,9,2.5); c.fill()
    c.restore()
@icon('eye')
def _(c):
    c.move_to(8,50); c.curve_to(26,18,74,18,92,50); c.curve_to(74,82,26,82,8,50); c.close_path(); c.set_line_width(8); c.stroke()
    c.arc(50,50,15,0,2*P); c.fill(); cut(c); c.arc(55,45,4.5,0,2*P); c.fill(); over(c)
@icon('poi_thief',96)
def _(c):
    c.move_to(6,36); c.curve_to(20,26,38,28,50,37); c.curve_to(62,28,80,26,94,36); c.curve_to(95,54,86,70,70,70); c.curve_to(60,70,56,60,50,60); c.curve_to(44,60,40,70,30,70); c.curve_to(14,70,5,54,6,36); c.close_path(); c.fill()
    cut(c)
    for s in (-1,1): c.save(); c.translate(50+s*21,49); c.rotate(s*-.16); c.scale(1,.62); c.arc(0,0,11.5,0,2*P); c.restore(); c.fill()
    over(c)
@icon('notes')                                                            # money that is paid out at once
def _(c):
    for x,y in ((21,16),(5,32)):
        rr(c,x,y,74,46,6); cut(c); c.set_line_width(8); c.stroke_preserve(); over(c); c.fill()
    cut(c); c.arc(42,55,11.5,0,2*P); c.fill()
    for x in (17,67): c.arc(x,55,4,0,2*P); c.fill()
    over(c)
@icon('plates')                                                           # another number: the new one lies on the old one
def _(c):
    c.set_line_width(6); rr(c,24,20,70,28,6); c.stroke()
    rr(c,4,38,80,42,8); cut(c); c.set_line_width(9); c.stroke_preserve(); over(c); c.fill(); cut(c); c.rectangle(25,42,4.5,34); c.fill()
    for x,w in ((11,8),(36,9),(50,8),(61,8),(72,6)): rr(c,x,50,w,18,2); c.fill()
    over(c)
@icon('skip')
def _(c): poly(c,(24,26),(24,74),(60,50)); c.fill_preserve(); c.stroke(); rr(c,68,22,10,56,4); c.fill()
@icon('shuffle')
def _(c):
    c.set_line_width(8)
    c.move_to(12,30); c.line_to(24,30); c.curve_to(46,30,48,70,68,70); c.line_to(80,70); c.stroke()
    c.move_to(12,70); c.line_to(24,70); c.curve_to(31,70,36,65,40,59); c.stroke(); c.move_to(52,41); c.curve_to(56,35,61,30,68,30); c.line_to(80,30); c.stroke()
    for y in (30,70): poly(c,(74,y-13),(88,y),(74,y+13)); c.fill_preserve(); c.set_line_width(3); c.stroke()
@icon('bank')
def _(c):
    rr(c,10,26,80,50,9); c.fill(); cut(c); c.rectangle(10,38,80,9); c.fill(); rr(c,18,57,22,7,3); c.fill(); over(c)
@icon('give')
def _(c):                                                                # a car comes to him: pin and car
    carfront(c,36,66,.88); c.new_sub_path(); c.arc(73,27,15,P*.80,P*2.20); c.line_to(73,56); c.close_path(); c.fill(); cut(c); c.arc(73,27,6,0,2*P); c.fill(); over(c)
# ------------------------------------------------------------------ rubber stamps, white: the game gives them the colour of the ink
def stamp(words,seed):
    """A frame of two lines and a word, pressed on by hand: the ink is thin in places, missing in others and thick at one side."""
    def f(c,w,h):
        from PIL import ImageFont, ImageDraw
        tall=h*.47; font=ImageFont.truetype(FONTS+'BarlowCondensed-SemiBold.ttf',round(tall/.70)); gap=tall*.085; cap=font.getbbox('H')
        wide=[font.getlength(x) for x in words]; most=sum(wide)+gap*(len(words)-1); page=Image.new('L',(w,h)); d=ImageDraw.Draw(page); x=(w-most)/2
        for l,a in zip(words,wide): d.text((x,h/2-(cap[1]+cap[3])/2),l,255,font,stroke_width=1); x+=a+gap
        def mask(a,op):                                                    # paints or wipes through a picture of 0 to 255
            st=C.ImageSurface.format_stride_for_width(C.FORMAT_A8,w); buf=np.zeros((h,st),np.uint8); buf[:,:w]=a
            m=C.ImageSurface.create_for_data(bytearray(buf.tobytes()),C.FORMAT_A8,w,h,st); c.set_operator(op); c.set_source_rgb(1,1,1); c.mask_surface(m,0,0); over(c)
        c.set_source_rgb(1,1,1); c.set_line_width(h*.060); rr(c,h*.06,h*.06,w-h*.12,h-h*.12,h*.13); c.stroke()
        c.set_line_width(h*.022); rr(c,h*.145,h*.145,w-h*.29,h-h*.29,h*.07); c.stroke(); mask(np.array(page),C.OPERATOR_OVER)
        r=np.random.default_rng(seed)                                     # what the rubber left out
        def soft(n): q=r.random((h//n+3,w//n+3)).astype(np.float32); q=np.asarray(Image.fromarray(q).resize((q.shape[1]*n,q.shape[0]*n),Image.BICUBIC)); return q[n:n+h,n:n+w]
        y,x=np.mgrid[0:h,0:w]; press=.5+.5*np.sin((x/w*1.1+y/h*.5+seed)*3.)                 # not pressed down evenly
        worn=soft(26)*.55+soft(7)*.30+soft(2)*.25-.20*press; gone=np.clip((worn-.64)*6,0,1)*.9; thin=np.clip(.06+.26*soft(18)-.12*press,0,.4)
        mask((np.clip(1-(1-gone)*(1-thin),0,1)*255).astype(np.uint8),C.OPERATOR_DEST_OUT)
    return f
item('stamp_hot',416,118)(stamp('QIDIRUVDA',4)); item('stamp_papers',416,118)(stamp('HUJJATSIZ',9))
@item('tile',112,b=44)
def _(c,w,h): rr(c,2,2,w-4,h-4,34); c.set_source_rgb(1,1,1); c.fill()
@item('handset',168,b=78)
def _(c,w,h): rr(c,2,2,w-4,h-4,66); c.set_source_rgb(1,1,1); c.fill()
@item('ridge',512,96)
def _(c,w,h):                                                            # the mountains behind the city
    c.set_source_rgb(1,1,1); c.move_to(0,h); pts=[(0,58),(38,44),(70,52),(112,26),(140,38),(176,12),(214,34),(246,24),(292,46),(330,30),(366,40),(404,18),(438,36),(474,28),(512,50)]
    for q in pts: c.line_to(*q)
    c.line_to(w,h); c.close_path(); c.fill()
@item('skyline',512,236)
def _(c,w,h):                                                            # Tashkent: poplars, flats, the blue dome, the hotel, the television tower
    g=h; c.set_source_rgb(1,1,1); c.rectangle(0,g-22,w,22); c.fill()
    def house(x,y,ww): c.rectangle(x,g-y,ww,y); c.fill()
    for x,y,ww in ((0,58,34),(40,44,40),(118,66,30),(186,48,30),(330,54,36),(374,88,26),(408,62,40),(470,76,42)): house(x,y,ww)
    for x,t in ((36,62),(84,74),(96,58),(160,70),(176,54),(322,66),(366,58),(456,70)):                        # poplars
        c.save(); c.translate(x,g-22-t/2+6); c.scale(6.5,t/2); c.arc(0,0,1,0,2*P); c.restore(); c.fill()
    c.save(); c.translate(221,g-50); c.rectangle(-34,0,68,50); c.fill(); c.rectangle(-27,-14,54,16); c.fill(); c.move_to(-27,-12); c.curve_to(-32,-34,-14,-46,0,-60); c.curve_to(14,-46,32,-34,27,-12); c.close_path(); c.fill(); c.set_line_width(2.5); c.move_to(0,-58); c.line_to(0,-72); c.stroke(); c.restore()
    for x in (182,260): c.rectangle(x-4,g-104,8,104); c.fill(); c.rectangle(x-6.5,g-96,13,5); c.fill(); c.move_to(x-5,g-104); c.curve_to(x-7,g-112,x-2,g-116,x,g-124); c.curve_to(x+2,g-116,x+7,g-112,x+5,g-104); c.close_path(); c.fill()
    c.save(); c.translate(430,g); c.move_to(-30,0); c.curve_to(-24,-36,-24,-62,-30,-98); c.line_to(30,-98); c.curve_to(24,-62,24,-36,30,0); c.close_path(); c.fill(); c.restore()      # the hotel, bent like an open book
    c.save(); c.translate(296,g)                                         # the tower on its three legs
    for q in (-1,1): poly(c,(q*26,0),(q*19,0),(q*2,-92),(q*6,-92)); c.fill()
    poly(c,(-6,0),(6,0),(4,-120),(-4,-120)); c.fill(); rr(c,-11,-92,22,7,3); c.fill(); rr(c,-10,-122,20,9,4); c.fill(); rr(c,-8,-132,16,7,3); c.fill(); poly(c,(-3,-130),(3,-130),(1.3,-182),(-1.3,-182)); c.fill(); c.set_line_width(1.8); c.move_to(0,-180); c.line_to(0,-226); c.stroke(); c.restore()
# ------------------------------------------------------------------ guns, police, health
@icon('aim',160)
def _(c):
    c.set_line_width(7); c.arc(50,50,25,0,2*P); c.stroke()
    for a in range(4): c.move_to(50+17*math.cos(a*P/2),50+17*math.sin(a*P/2)); c.line_to(50+38*math.cos(a*P/2),50+38*math.sin(a*P/2)); c.stroke()
    c.arc(50,50,4,0,7); c.fill()
def bullet(c,s=1.0):
    c.move_to(-11*s,8*s); c.line_to(-11*s,-10*s); c.curve_to(-11*s,-26*s,-4*s,-34*s,0,-38*s); c.curve_to(4*s,-34*s,11*s,-26*s,11*s,-10*s); c.line_to(11*s,8*s); c.close_path(); c.fill()
    rr(c,-11*s,12*s,22*s,20*s,2*s); c.fill(); rr(c,-13.5*s,34*s,27*s,6*s,2*s); c.fill()
@icon('fire',192)
def _(c): c.save(); c.translate(50,49); c.rotate(P/4); bullet(c,1.0); c.restore()
@icon('reload')
def _(c):
    c.set_line_width(8); c.arc(50,50,34,-P*.30,P*1.18); c.stroke(); poly(c,(66,8),(70,34),(92,20)); c.fill_preserve(); c.set_line_width(3); c.stroke()
    c.save(); c.translate(50,50); bullet(c,.50); c.restore()
@icon('swap')
def _(c):
    c.set_line_width(8); poly(c,(16,36),(80,36),close=False); c.stroke(); poly(c,(64,18),(82,36),(64,54),close=False); c.stroke()
    poly(c,(84,66),(20,66),close=False); c.stroke(); poly(c,(36,48),(18,66),(36,84),close=False); c.stroke()
def star5(c,R,r=.46):
    for i in range(10): a=-P/2+i*P/5; q=R if i%2==0 else R*r; (c.move_to if i==0 else c.line_to)(50+q*math.cos(a),53+q*math.sin(a))
    c.close_path()
@icon('wanted',96)
def _(c): star5(c,38); c.fill_preserve(); c.set_line_width(7); c.stroke()
@icon('wanted_line',96)
def _(c): star5(c,38); c.set_line_width(6); c.stroke()
@icon('heart',96)
def _(c): c.move_to(50,84); c.curve_to(6,54,10,18,34,18); c.curve_to(44,18,50,28,50,32); c.curve_to(50,28,56,18,66,18); c.curve_to(90,18,94,54,50,84); c.close_path(); c.fill()
@icon('key')
def _(c): c.arc(32,50,19,0,7); c.set_line_width(11); c.stroke(); c.move_to(51,50); c.line_to(90,50); c.move_to(74,50); c.line_to(74,66); c.move_to(88,50); c.line_to(88,64); c.stroke()
@icon('poi_guns',96)
def _(c): c.save(); c.translate(6,20); c.scale(.33,.50); pistol(c); c.restore()
@icon('poi_dealer',96)
def _(c): carfront(c,50,62,.98); c.set_line_width(5); c.move_to(50,8); c.line_to(50,24); c.stroke(); rr(c,34,8,32,16,4); c.fill()
@icon('poi_police',96)
def _(c):
    c.move_to(50,8); c.curve_to(62,16,74,19,86,19); c.curve_to(88,54,74,78,50,92); c.curve_to(26,78,12,54,14,19); c.curve_to(26,19,38,16,50,8); c.close_path(); c.fill(); cut(c); c.save(); c.translate(50,49); c.scale(.58,.58); c.translate(-50,-53); star5(c,38); c.fill(); c.restore(); over(c)
@icon('poi_hospital',96)
def _(c): rr(c,37,12,26,76,5); c.fill(); rr(c,12,37,76,26,5); c.fill()
@icon('poi_pill',96)              # chemist: a capsule, one half empty
def _(c): c.save(); c.translate(50,50); c.rotate(-P/4); rr(c,-40,-19,80,38,19); c.fill(); cut(c); c.rectangle(-3,-22,6,44); c.fill(); c.new_path(); c.move_to(6,-11.5); c.line_to(20,-11.5); c.arc(20,0,11.5,-P/2,P/2); c.line_to(6,11.5); c.close_path(); c.fill(); over(c); c.restore()
@icon('poi_hangar',96)            # hangar: an arched hall with its gate open and a plane in it
def _(c):
    c.move_to(6,84); c.line_to(6,58); c.curve_to(6,6,94,6,94,58); c.line_to(94,84); c.close_path(); c.fill(); cut(c); c.move_to(18,84); c.line_to(18,62); c.curve_to(18,26,82,26,82,62); c.line_to(82,84); c.close_path(); c.fill(); over(c)
    c.new_sub_path(); c.arc(50,66,8,0,2*P); c.fill(); poly(c,(50,64),(76,75),(76,80),(50,72),(24,80),(24,75)); c.fill(); poly(c,(47,46),(53,46),(54,62),(46,62)); c.fill()
@icon('plus',96)
def _(c): c.set_line_width(13); c.move_to(50,20); c.line_to(50,80); c.move_to(20,50); c.line_to(80,50); c.stroke()
@icon('minus',96)
def _(c): c.set_line_width(13); c.move_to(20,50); c.line_to(80,50); c.stroke()
# guns from the side, 300 x 130
def pistol(c):
    poly(c,(58,30),(236,30),(240,34),(240,62),(58,62)); c.fill(); c.rectangle(222,24,8,8); c.fill(); c.rectangle(64,24,12,8); c.fill(); poly(c,(66,60),(212,60),(212,74),(66,74)); c.fill()
    poly(c,(62,60),(122,60),(106,124),(48,124),(56,96)); c.fill(); c.set_line_width(7); c.move_to(118,72); c.curve_to(118,104,164,104,164,72); c.stroke(); c.move_to(136,74); c.line_to(130,88); c.set_line_width(5); c.stroke()
    cut(c); c.set_line_width(2.5); c.set_line_cap(C.LINE_CAP_BUTT)
    for x in range(70,100,7): c.move_to(x,36); c.line_to(x,56); c.stroke()
    c.rectangle(152,34,34,10); c.fill(); over(c)
def smg(c):
    poly(c,(72,36),(214,36),(214,70),(72,70)); c.fill(); c.rectangle(214,46,42,11); c.fill(); c.rectangle(250,42,10,19); c.fill(); rr(c,14,44,60,9,3); c.fill(); poly(c,(14,40),(26,40),(26,86),(16,86)); c.fill()
    poly(c,(100,68),(130,68),(122,114),(94,114)); c.fill(); poly(c,(164,68),(190,68),(190,126),(166,126)); c.fill(); rr(c,104,26,60,8,3); c.fill(); c.rectangle(110,30,6,8); c.fill(); c.rectangle(152,30,6,8); c.fill()
    c.set_line_width(6); c.move_to(128,70); c.curve_to(128,94,160,94,160,70); c.stroke(); cut(c); c.rectangle(176,44,30,6); c.fill(); over(c)
def rifle(c):
    poly(c,(6,52),(84,44),(84,68),(56,70),(10,88)); c.fill(); poly(c,(82,40),(176,40),(176,68),(82,68)); c.fill(); poly(c,(174,44),(238,46),(238,63),(174,65)); c.fill(); c.rectangle(236,50,58,7); c.fill(); poly(c,(266,50),(270,34),(276,34),(280,50)); c.fill(); rr(c,284,47,12,13,2); c.fill()
    poly(c,(100,66),(122,66),(110,102),(90,102)); c.fill(); c.move_to(138,66); c.line_to(164,66); c.curve_to(164,90,172,104,182,116); c.line_to(158,124); c.curve_to(146,108,138,92,138,66); c.close_path(); c.fill()
    c.set_line_width(5); c.move_to(120,68); c.curve_to(120,88,142,88,142,68); c.stroke(); c.rectangle(150,34,14,8); c.fill(); cut(c); [ (c.rectangle(184+i*13,51,7,5),c.fill()) for i in range(4)]; over(c)
def shotgun(c):
    poly(c,(4,62),(86,44),(112,44),(112,64),(66,72),(8,94)); c.fill(); poly(c,(104,40),(166,40),(172,46),(172,66),(104,66)); c.fill(); c.rectangle(166,42,130,8); c.fill(); c.rectangle(166,53,104,8); c.fill(); rr(c,190,49,58,18,5); c.fill(); c.rectangle(288,37,5,6); c.fill()
    c.set_line_width(5); c.move_to(104,64); c.curve_to(104,86,134,86,134,64); c.stroke(); cut(c); c.set_line_width(2.5); c.set_line_cap(C.LINE_CAP_BUTT); [(c.move_to(198+i*8,53),c.line_to(198+i*8,63),c.stroke()) for i in range(6)]; c.rectangle(126,45,28,8); c.fill(); over(c)
for _n,_f in (('gun_pistol',pistol),('gun_smg',smg),('gun_rifle',rifle),('gun_shotgun',shotgun)):
    def _p(c,w,h,_f=_f): c.set_source_rgb(1,1,1); c.set_line_join(C.LINE_JOIN_ROUND); c.set_line_cap(C.LINE_CAP_ROUND); _f(c)
    ITEMS.append((_n,300,130,_p,0))
@icon('gun_none',128)
def _(c):                                                # a fist: nothing in the hand
    for i in range(4): rr(c,20+i*15,26,13.5,34,6.5); c.fill()
    rr(c,20,44,60,36,13); c.fill(); cut(c); rr(c,42,54,42,6,3); c.fill(); over(c); rr(c,40,50,42,15,7.5); c.fill(); rr(c,28,78,42,12,4); c.fill()
# ------------------------------------------------------------------ surfaces
@item('glass',256)
def _(c,w,h):
    r=w/2-3; c.arc(w/2,h/2,r,0,7); c.set_source(rad(w/2,h*.40,r*1.15,(0,(.13,.17,.21,.50)),(.75,(.05,.075,.10,.56)),(1,(.02,.03,.05,.66)))); c.fill()
    c.save(); c.arc(w/2,h/2,r,0,7); c.clip(); c.arc(w/2,-h*.22,w*.72,0,7); c.set_source(lin(0,0,0,h*.55,(0,(1,1,1,.16)),(1,(1,1,1,0)))); c.fill(); c.restore()
    c.arc(w/2,h/2,r-1.5,0,7); c.set_line_width(3); c.set_source(lin(0,0,0,h,(0,(1,1,1,.62)),(.5,(1,1,1,.26)),(1,(1,1,1,.38)))); c.stroke()
@item('disc',256)
def _(c,w,h): c.arc(w/2,h/2,w/2-3,0,7); c.set_source_rgb(1,1,1); c.fill()
@item('glow',256)
def _(c,w,h): c.arc(w/2,h/2,w/2,0,7); c.set_source(rad(w/2,h/2,w/2,(0,(1,1,1,1)),(.35,(1,1,1,.55)),(1,(1,1,1,0)))); c.fill()
@item('ring',256)
def _(c,w,h): c.arc(w/2,h/2,w/2-9,0,7); c.set_line_width(10); c.set_source_rgb(1,1,1); c.stroke()
@item('ring_thin',256)
def _(c,w,h): c.arc(w/2,h/2,w/2-4,0,7); c.set_line_width(4); c.set_source_rgb(1,1,1); c.stroke()
@item('panel',96,96,34)
def _(c,w,h): rr(c,1,1,w-2,h-2,28); c.set_source_rgb(1,1,1); c.fill()
@item('panel_line',96,96,34)
def _(c,w,h): rr(c,2.5,2.5,w-5,h-5,27); c.set_line_width(3); c.set_source_rgb(1,1,1); c.stroke()
@item('chip',64,64,22)
def _(c,w,h): rr(c,1,1,w-2,h-2,14); c.set_source_rgb(1,1,1); c.fill()
@item('slant',160,96,44)       # menu button with a slanted end, like the wordmark
def _(c,w,h): c.set_line_join(C.LINE_JOIN_ROUND); poly(c,(26,8),(w-8,8),(w-26,h-8),(8,h-8)); c.set_source_rgb(1,1,1); c.fill_preserve(); c.set_line_width(12); c.stroke()
@item('fade_v',8,256)
def _(c,w,h): c.rectangle(0,0,w,h); c.set_source(lin(0,0,0,h,(0,(1,1,1,1)),(1,(1,1,1,0)))); c.fill()
@item('fade_h',256,8)
def _(c,w,h): c.rectangle(0,0,w,h); c.set_source(lin(0,0,w,0,(0,(1,1,1,1)),(1,(1,1,1,0)))); c.fill()
@item('fade_mid',256,8)       # full in the middle, gone at both ends: behind a line of words
def _(c,w,h): c.rectangle(0,0,w,h); c.set_source(lin(0,0,w,0,(0,(1,1,1,0)),(.10,(1,1,1,.22)),(.26,(1,1,1,1)),(.74,(1,1,1,1)),(.90,(1,1,1,.22)),(1,(1,1,1,0)))); c.fill()
@item('vignette',256,144)     # clear in the middle, full at the edges: the player gets hurt
def _(c,w,h):
    a=np.zeros((h,w,4),np.uint8); y,x=np.mgrid[0:h,0:w]; d=np.sqrt(((x+.5)/w*2-1)**2*.86+((y+.5)/h*2-1)**2*.86); v=np.clip((d-.52)/.62,0,1)**1.7*255
    a[...]=v[...,None].astype(np.uint8); s=C.ImageSurface.create_for_data(bytearray(a.tobytes()),C.FORMAT_ARGB32,w,h,w*4); c.set_source_surface(s,0,0); c.paint()
@item('white',8)
def _(c,w,h): c.rectangle(0,0,w,h); c.set_source_rgb(1,1,1); c.fill()
@item('knob',96)
def _(c,w,h):
    c.arc(w/2,h/2+3,w/2-8,0,7); c.set_source_rgba(0,0,0,.35); c.fill(); c.arc(w/2,h/2,w/2-9,0,7); c.set_source(lin(0,0,0,h,(0,(1,1,1)),(1,(.82,.86,.90)))); c.fill()
@item('stick',220)
def _(c,w,h):
    r=w/2-10; c.arc(w/2,h/2+4,r,0,7); c.set_source_rgba(0,0,0,.30); c.fill(); c.arc(w/2,h/2,r,0,7); c.set_source(rad(w/2,h*.36,r*1.3,(0,(.92,.95,.97,.80)),(1,(.55,.62,.68,.72)))); c.fill()
    c.arc(w/2,h/2,r*.62,0,7); c.set_source(rad(w/2,h*.62,r*.8,(0,(1,1,1,.35)),(1,(.35,.42,.48,.35)))); c.fill(); c.arc(w/2,h/2,r-1.5,0,7); c.set_line_width(3); c.set_source_rgba(1,1,1,.85); c.stroke()
# ------------------------------------------------------------------ pedals: aluminium plate with rubber studs
def pedal(c,w,h,acc,rows,cols):
    c.save(); m=9; rr(c,m,m+5,w-2*m,h-2*m,26); c.set_source_rgba(0,0,0,.35); c.fill()
    rr(c,m,m,w-2*m,h-2*m,26); c.set_source(lin(0,0,w,h,(0,(.86,.88,.91)),(.35,(.60,.63,.67)),(.6,(.78,.80,.83)),(1,(.46,.48,.52)))); c.fill()
    c.save(); rr(c,m,m,w-2*m,h-2*m,26); c.clip(); rng=np.random.default_rng(3); c.set_line_width(1)      # brushed metal
    for y in range(m,h-m,2): a=rng.uniform(0,.10); c.move_to(0,y+.5); c.line_to(w,y+.5); c.set_source_rgba(*( (1,1,1) if rng.random()<.5 else (0,0,0)),a); c.stroke()
    c.restore(); i=24; rr(c,i,i,w-2*i,h-2*i,15); c.set_source(lin(0,0,0,h,(0,(.10,.11,.125)),(1,(.17,.18,.20)))); c.fill()
    c.save(); rr(c,i,i,w-2*i,h-2*i,15); c.set_line_width(3); c.set_source_rgba(0,0,0,.55); c.stroke(); c.restore()
    gx,gy=(w-2*i-26)/cols,(h-2*i-26)/rows
    for r in range(rows):
        for k in range(cols):
            x=i+13+gx*(k+.5); y=i+13+gy*(r+.5); a,b=gx*.36,gy*.30
            rr(c,x-a,y-b+2.5,2*a,2*b,min(a,b)*.9); c.set_source_rgba(0,0,0,.6); c.fill(); rr(c,x-a,y-b,2*a,2*b,min(a,b)*.9); c.set_source(lin(0,y-b,0,y+b,(0,(.42,.44,.47)),(.5,(.27,.28,.31)),(1,(.18,.19,.21)))); c.fill()
    rr(c,m+1.5,m+1.5,w-2*m-3,h-2*m-3,25); c.set_line_width(2.5); c.set_source(lin(0,0,0,h,(0,(1,1,1,.9)),(1,(1,1,1,.15)))); c.stroke()
    rr(c,w*.30,h-m-13,w*.40,6,3); c.set_source_rgb(*acc); c.fill(); c.restore()
@item('pedal_gas',200,330)
def _(c,w,h): pedal(c,w,h,(.25,.90,.45),7,2)
@item('pedal_brake',260,220)
def _(c,w,h): pedal(c,w,h,(.98,.30,.22),4,4)
@item('pedal_mask_gas',200,330)
def _(c,w,h): rr(c,9,9,w-18,h-18,26); c.set_source_rgb(1,1,1); c.fill()
@item('pedal_mask_brake',260,220)
def _(c,w,h): rr(c,9,9,w-18,h-18,26); c.set_source_rgb(1,1,1); c.fill()
# ------------------------------------------------------------------ parking brake: the key of a new car, the lever of an old one
def psign(c,x,y,s,col):                                     # the sign on every parking brake: P in a ring between two brake shoes
    c.save(); c.translate(x,y); c.scale(s,s); c.set_source_rgba(*col); c.set_line_width(5.2); c.set_line_cap(C.LINE_CAP_BUTT); c.new_sub_path(); c.arc(0,0,22,0,2*P); c.stroke()
    for q in (0,P): c.new_sub_path(); c.arc(0,0,33,q-P*.27,q+P*.27); c.stroke()
    c.select_font_face('Barlow Condensed',C.FONT_SLANT_NORMAL,C.FONT_WEIGHT_BOLD); c.set_font_size(37); e=c.text_extents('P'); c.move_to(-e[2]/2-e[0],-e[3]/2-e[1]); c.show_text('P'); c.new_path(); c.restore()
@item('epb',200)
def _(c,w,h):
    rr(c,12,18,w-24,h-24,40); c.set_source_rgba(0,0,0,.38); c.fill()
    rr(c,12,10,w-24,h-24,40); c.set_source(lin(0,10,0,h-14,(0,(.60,.62,.66)),(.12,(.20,.21,.23)),(.9,(.10,.105,.12)),(1,(.36,.37,.40)))); c.fill()
    rr(c,18,16,w-36,h-36,35); c.set_source(lin(0,16,0,h-20,(0,(.035,.038,.045)),(.55,(.115,.12,.135)),(1,(.215,.225,.25)))); c.fill()      # hollow: dark above, light below
    c.save(); rr(c,18,16,w-36,h-36,35); c.clip(); c.arc(w/2,-h*.30,h*.62,0,7); c.set_source(lin(0,0,0,h*.34,(0,(1,1,1,.13)),(1,(1,1,1,.02)))); c.fill(); c.restore()
    psign(c,w/2,84,1.30,(.93,.95,.97,1)); rr(c,w/2-27,143,54,10,5); c.set_source_rgb(.02,.02,.025); c.fill(); rr(c,w/2-24,145.5,48,5,2.5); c.set_source_rgb(.20,.045,.035); c.fill()
@item('epb_on',200)
def _(c,w,h):
    c.arc(w/2,84,80,0,7); c.set_source(rad(w/2,84,80,(0,(1,.16,.06,.42)),(.55,(1,.16,.06,.16)),(1,(1,.16,.06,0)))); c.fill()
    for k in (1.0,): psign(c,w/2,84,1.30,(1,.27,.16,1))
    c.save(); c.translate(w/2,148); c.scale(1,.42); c.arc(0,0,58,0,7); c.set_source(rad(0,0,58,(0,(1,.22,.10,.75)),(1,(1,.22,.10,0)))); c.fill(); c.restore()
    rr(c,w/2-24,145,48,6,3); c.set_source_rgb(1,.52,.36); c.fill()
@item('lever_grip',260,72)                                   # lies flat, the button at the left end, the hinge 22 from the right
def _(c,w,h):
    m=h/2
    poly(c,(150,m-11),(w-30,m-9),(w-22,m),(w-30,m+9),(150,m+11)); c.set_source(lin(0,m-11,0,m+11,(0,(.72,.74,.78)),(.35,(.95,.96,.98)),(.6,(.45,.47,.50)),(1,(.24,.25,.27)))); c.fill()
    rr(c,6,m-11,34,22,10); c.set_source(lin(0,m-11,0,m+11,(0,(.80,.82,.85)),(.4,(1,1,1)),(.65,(.55,.57,.60)),(1,(.30,.31,.33)))); c.fill()      # the button at the tip
    c.move_to(30,m-17); c.curve_to(60,m-27,110,m-24,160,m-18); c.curve_to(172,m-16,174,m-8,174,m); c.curve_to(174,m+10,170,m+17,158,m+19)
    for x in (140,112,84,56): c.curve_to(x+10,m+26,x-6+8,m+26,x-4,m+20)                     # room for four fingers
    c.curve_to(36,m+22,26,m+14,26,m); c.curve_to(26,m-10,27,m-15,30,m-17); c.close_path()
    c.set_source(lin(0,m-26,0,m+26,(0,(.30,.31,.34)),(.30,(.17,.175,.19)),(.75,(.075,.078,.088)),(1,(.15,.155,.17)))); c.fill_preserve(); c.set_line_width(1.6); c.set_source_rgba(0,0,0,.55); c.stroke()
    c.set_line_width(2); c.set_source_rgba(1,1,1,.30); c.move_to(38,m-15); c.curve_to(66,m-23,112,m-20,158,m-14); c.stroke()
    c.set_dash([4,4]); c.set_line_width(1.5); c.set_source_rgba(.85,.86,.88,.45); c.move_to(40,m+3); c.curve_to(76,m-1,120,m-1,166,m+2); c.stroke(); c.set_dash([])
@item('lever_boot',150,110)                                  # the leather around its foot, on the console
def _(c,w,h):
    rr(c,6,h-22,w-12,18,8); c.set_source(lin(0,h-22,0,h-4,(0,(.34,.35,.38)),(.25,(.13,.135,.15)),(1,(.05,.052,.06)))); c.fill()
    c.move_to(16,h-20); c.curve_to(34,h-44,46,30,62,14); c.curve_to(78,4,104,8,112,24); c.curve_to(118,46,124,h-42,w-16,h-20); c.close_path()
    c.set_source(lin(16,0,w-16,0,(0,(.075,.078,.088)),(.35,(.20,.205,.225)),(.6,(.135,.14,.155)),(1,(.05,.052,.06)))); c.fill()
    c.set_line_cap(C.LINE_CAP_ROUND)
    for k,(a,b) in enumerate(((.30,.16),(.52,.10),(.74,.05))):
        y=16+(h-40)*a; l=58-34*a; r=112+16*a; c.move_to(l,y+6); c.curve_to(l+22,y+15,r-26,y+13,r,y+2); c.set_line_width(5); c.set_source_rgba(0,0,0,.40); c.stroke()
        c.move_to(l+3,y+1); c.curve_to(l+24,y+9,r-26,y+7,r-3,y-3); c.set_line_width(2); c.set_source_rgba(1,1,1,.13); c.stroke()
# turn lights and hazard lights, as on a real dashboard
def arrow(c,s):
    c.translate(50,50); c.scale(s,1); poly(c,(-42,0),(-6,-34),(-6,-15),(40,-15),(40,15),(-6,15),(-6,34)); c.set_line_width(5); c.fill_preserve(); c.stroke()
@icon('turn_left',96)
def _(c): arrow(c,1)
@icon('turn_right',96)
def _(c): arrow(c,-1)
@icon('hazard',96)
def _(c):
    poly(c,(50,14),(91,84),(9,84)); c.set_line_width(8); c.stroke(); poly(c,(50,43),(67,71),(33,71)); c.set_line_width(7); c.stroke()
# ------------------------------------------------------------------ the car from above: doors, bonnet and boot to open
def shape(c):                                                   # outline of the body, front up, 200 x 400
    c.move_to(58,10); c.curve_to(80,4,120,4,142,10); c.curve_to(170,17,181,34,183,66); c.curve_to(184,92,180,118,180,150); c.line_to(180,268)
    c.curve_to(181,300,184,324,182,348); c.curve_to(180,374,168,388,142,392); c.curve_to(118,396,82,396,58,392); c.curve_to(32,388,20,374,18,348)
    c.curve_to(16,324,19,300,20,268); c.line_to(20,150); c.curve_to(20,118,16,92,17,66); c.curve_to(19,34,30,17,58,10); c.close_path()
def bonnet(c): c.move_to(42,40); c.curve_to(70,30,130,30,158,40); c.curve_to(166,62,166,92,160,122); c.curve_to(130,112,70,112,40,122); c.curve_to(34,92,34,62,42,40); c.close_path()
def lid(c): c.move_to(42,322); c.curve_to(70,330,130,330,158,322); c.curve_to(166,340,166,362,156,380); c.curve_to(128,387,72,387,44,380); c.curve_to(34,362,34,340,42,322); c.close_path()
SHEET=lambda x0,x1: lin(x0,0,x1,0,(0,(.62,.65,.69)),(.14,(.86,.88,.91)),(.5,(.97,.98,.99)),(.86,(.86,.88,.91)),(1,(.62,.65,.69)))
GLASS=lambda y0,y1: lin(0,y0,0,y1,(0,(.10,.14,.19)),(1,(.20,.27,.34)))
@item('top_car',200,400)
def _(c,w,h):
    shape(c); c.set_source(SHEET(16,184)); c.fill_preserve(); c.set_line_width(3); c.set_source_rgba(.05,.07,.10,.85); c.stroke()
    for m in (1,-1):                                            # lamps
        c.save(); c.translate(100,0); c.scale(m,1)
        c.move_to(44,17); c.curve_to(66,22,76,36,78,56); c.curve_to(66,48,52,36,40,26); c.close_path(); c.set_source_rgb(1,.97,.84); c.fill()
        c.move_to(50,388); c.curve_to(68,384,78,372,80,352); c.curve_to(70,362,58,372,44,378); c.close_path(); c.set_source_rgb(.86,.13,.12); c.fill()
        c.restore()
    bonnet(c); c.set_source_rgb(.055,.065,.085); c.fill()                                   # the engine under the bonnet
    rr(c,66,52,54,44,6); c.set_source(lin(0,52,0,96,(0,(.50,.53,.57)),(1,(.28,.30,.34)))); c.fill()
    for k in range(4): rr(c,71+k*12,58,8,32,3); c.set_source_rgb(.15,.17,.20); c.fill()
    rr(c,128,56,24,22,3); c.set_source_rgb(.20,.22,.26); c.fill(); c.set_source_rgb(.90,.25,.18); c.arc(133,61,3.4,0,7); c.fill(); c.set_source_rgb(.75,.78,.82); c.arc(147,61,3.4,0,7); c.fill()
    c.set_line_width(5); c.set_source_rgb(.30,.33,.38); c.move_to(50,54); c.curve_to(46,76,54,92,64,90); c.stroke(); c.arc(50,98,7,0,7); c.set_source_rgb(.20,.46,.72); c.fill()
    c.move_to(38,130); c.curve_to(70,120,130,120,162,130); c.line_to(150,170); c.curve_to(128,164,72,164,50,170); c.close_path(); c.set_source(GLASS(124,170)); c.fill()      # windows
    c.move_to(52,280); c.curve_to(74,286,126,286,148,280); c.line_to(158,314); c.curve_to(128,322,72,322,42,314); c.close_path(); c.set_source(GLASS(314,280)); c.fill()
    for m in (1,-1):
        c.save(); c.translate(100,0); c.scale(m,1)
        c.move_to(-66,140); c.line_to(-54,174); c.curve_to(-56,206,-56,246,-55,276); c.line_to(-66,306); c.curve_to(-69,250,-69,190,-66,140); c.close_path(); c.set_source(GLASS(140,300)); c.fill()
        rr(c,-81,146,13,92,4); c.set_source_rgb(.055,.065,.085); c.fill(); rr(c,-78,176,10,48,4); c.set_source_rgb(.36,.25,.17); c.fill()                                       # the gap the door leaves, and the seat
        c.move_to(-80,241); c.line_to(-68,241); c.move_to(-80,302); c.line_to(-67,296); c.set_line_width(2); c.set_source_rgba(.05,.07,.10,.55); c.stroke()
        c.restore()
    lid(c); c.set_source_rgb(.055,.065,.085); c.fill(); rr(c,52,334,96,40,7); c.set_source_rgb(.16,.18,.21); c.fill(); rr(c,104,341,34,24,4); c.set_source_rgb(.62,.20,.14); c.fill()
def plate(c,draw,dx,dy):                                        # one part that closes its opening
    c.translate(-dx,-dy); draw(c); c.set_source(SHEET(30,170)); c.fill_preserve(); c.set_line_width(2.6); c.set_source_rgba(.05,.07,.10,.75); c.stroke()
    c.set_source_rgba(.05,.07,.10,.22)
@item('top_hood',140,96)                                        # its hinge is the lower edge
def _(c,w,h): plate(c,bonnet,30,29); c.set_line_width(3); [(c.move_to(100+m*34,42),c.curve_to(100+m*40,66,100+m*42,92,100+m*38,110),c.stroke()) for m in (1,-1)]
@item('top_boot',140,74)                                        # its hinge is the upper edge
def _(c,w,h): plate(c,lid,30,317); c.set_line_width(3); c.move_to(54,362); c.curve_to(76,367,124,367,146,362); c.stroke()
@item('top_door',44,106)                                        # the left one, its hinge is the upper end, at 31 from the left
def _(c,w,h):
    c.move_to(26,4); c.line_to(38,4); c.curve_to(40,36,40,72,38,102); c.line_to(26,102); c.curve_to(23,70,23,34,26,4); c.close_path()
    c.set_source(lin(22,0,40,0,(0,(.64,.67,.71)),(.5,(.95,.96,.98)),(1,(.60,.63,.67)))); c.fill_preserve(); c.set_line_width(2.4); c.set_source_rgba(.05,.07,.10,.80); c.stroke()
    rr(c,5,10,20,11,5); c.set_source_rgb(.90,.92,.94); c.fill_preserve(); c.set_line_width(2); c.set_source_rgba(.05,.07,.10,.80); c.stroke()
    rr(c,27,82,4,12,2); c.set_source_rgba(.05,.07,.10,.55); c.fill()
@icon('doors',128)                                              # a car with its doors open
def _(c):
    c.move_to(36,26); c.curve_to(38,12,62,12,64,26); c.line_to(66,76); c.curve_to(64,90,36,90,34,76); c.close_path(); c.fill()
    c.set_line_width(7)
    for m in (1,-1): c.move_to(50+m*19,40); c.line_to(50+m*38,54); c.stroke()
    cut(c); poly(c,(40,37),(60,37),(57,45),(43,45)); c.fill(); poly(c,(42,68),(58,68),(60,74),(40,74)); c.fill(); c.rectangle(39,28,22,2.6); c.fill(); over(c)
# ------------------------------------------------------------------ steering wheel
@item('steering_wheel',512)
def _(c,w,h):
    cx=cy=w/2; R=w/2-14; T=46
    c.arc(cx,cy+6,R-T/2,0,7); c.set_line_width(T+6); c.set_source_rgba(0,0,0,.28); c.stroke()
    def spoke(pts,g): poly(c,*pts); c.set_source(g); c.fill()
    for s in (-1,1): spoke([(cx+s*60,cy-26),(cx+s*(R-T*.6),cy-30),(cx+s*(R-T*.6),cy+24),(cx+s*64,cy+44)],lin(0,cy-34,0,cy+44,(0,(.30,.32,.35)),(.5,(.17,.18,.20)),(1,(.10,.105,.12))))
    spoke([(cx-44,cy+50),(cx+44,cy+50),(cx+30,cy+R-T*.5),(cx-30,cy+R-T*.5)],lin(cx-44,0,cx+44,0,(0,(.12,.125,.14)),(.5,(.27,.285,.31)),(1,(.12,.125,.14))))
    for k in range(T//2,0,-1):                                 # round leather rim
        t=k/(T/2); v=.10+.17*(1-t)**.8; c.arc(cx,cy,R-T/2,0,7); c.set_line_width(2*k); c.set_source_rgb(v,v*1.02,v*1.07); c.stroke()
    c.save(); c.arc(cx-3,cy-5,R-T/2-3,P*1.08,P*1.92); c.set_line_width(9); c.set_line_cap(C.LINE_CAP_ROUND); c.set_source_rgba(1,1,1,.13); c.stroke(); c.restore()
    for a in np.linspace(0,2*P,120,endpoint=False): c.move_to(cx+(R-T+7)*math.cos(a),cy+(R-T+7)*math.sin(a)); c.line_to(cx+(R-T+13)*math.cos(a+.02),cy+(R-T+13)*math.sin(a+.02))
    c.set_line_width(1.6); c.set_source_rgba(.62,.66,.70,.55); c.stroke()
    c.arc(cx,cy,R-T/2,-P/2-.07,-P/2+.07); c.set_line_width(T-6); c.set_line_cap(C.LINE_CAP_BUTT); c.set_source_rgb(*SUN); c.stroke()
    rr(c,cx-88,cy-62,176,132,44); c.set_source(lin(0,cy-62,0,cy+70,(0,(.27,.285,.31)),(1,(.11,.115,.13)))); c.fill_preserve(); c.set_line_width(2.5); c.set_source_rgba(1,1,1,.14); c.stroke()
    mark(c,cx,cy+2,44,(.88,.90,.92))
# ------------------------------------------------------------------ digits of a pump's display
def lcd(c,w,h,on):
    """One digit of seven bars, leaning a little. on = letters of the bars that are lit: a top, b/c right, d bottom, e/f left, g middle."""
    t=12.; lean=9.; x0,x1,y0,y1=5.,w-lean-4.,4.,h-4.; ym=h/2; e=1.6
    def P_(x,y): return x+lean*(1-y/h),y
    def across(y): poly(c,*[P_(*q) for q in((x0+e,y),(x0+t/2+e,y-t/2),(x1-t/2-e,y-t/2),(x1-e,y),(x1-t/2-e,y+t/2),(x0+t/2+e,y+t/2))])
    def down(x,a,b): poly(c,*[P_(*q) for q in((x,a+e),(x+t/2,a+t/2+e),(x+t/2,b-t/2-e),(x,b-e),(x-t/2,b-t/2-e),(x-t/2,a+t/2+e))])
    L,R,T_,B=x0+t/2-1,x1-t/2+1,y0+t/2,y1-t/2
    bars=dict(a=lambda:across(T_),g=lambda:across(ym),d=lambda:across(B),f=lambda:down(L,T_,ym),b=lambda:down(R,T_,ym),e=lambda:down(L,ym,B),c=lambda:down(R,ym,B))
    c.set_source_rgb(1,1,1)
    for k in on: bars[k](); c.fill()
for _n,_on in enumerate(('abcdef','bc','abged','abgcd','fgbc','afgcd','afgedc','abc','abcdefg','abcdfg')):
    item(f'lcd{_n}',64,104)(lambda c,w,h,on=_on: lcd(c,w,h,on))
# ------------------------------------------------------------------ pack
def main():
    N=2048; order=sorted(ITEMS,key=lambda i:-i[2]); x=y=2; row=0; big=C.ImageSurface(C.FORMAT_ARGB32,N,N); lines=[]
    for name,w,h,f,b in order:
        if x+w+2>N: x=2; y+=row+4; row=0
        assert y+h<N,name
        s=C.ImageSurface(C.FORMAT_ARGB32,w,h); f(C.Context(s),w,h); c=C.Context(big); c.set_source_surface(s,x,y); c.rectangle(x,y,w,h); c.fill()
        lines.append(f'{name} {x} {N-y-h} {w} {h} {b}'); x+=w+4; row=max(row,h)
    H=(y+row+4+15)//16*16; lines=[' '.join([p[0],p[1],str(int(p[2])-(N-H))]+p[3:]) for p in (l.split() for l in lines)]
    print('atlas',N,H,'items',len(order)); a=np.frombuffer(big.get_data(),np.uint8).reshape(N,N,4)[:H].astype(np.float32)
    al=a[...,3:4]; rgb=np.where(al>0,a[...,[2,1,0]]*255/np.maximum(al,1),255)          # straight alpha, white where empty: no dark fringes
    Image.fromarray(np.dstack([np.clip(rgb,0,255),al]).astype(np.uint8)).save('out/ui_atlas.png'); open('out/ui_atlas.txt','w').write('\n'.join(lines))
    im=Image.open('out/ui_atlas.png'); bg=Image.new('RGB',im.size,(70,86,98)); bg.paste(im,(0,0),im); bg.resize((1400,int(1400*H/N)),Image.LANCZOS).save('out/ui_atlas_check.jpg',quality=90)
if __name__=='__main__': main()
