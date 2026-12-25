"""Every piece of the city kit: name, category, size (w, h, d), zones, weight, layer, LOD distances. Names and sizes are fixed for the city task."""
BUILDING, PROP, GROUND = 7, 10, 6
CONCRETE, PAVING, GRASS, WATER = 1, 2, 4, 6            # SurfaceType

def _p(name, cat, w, h, d, zones, weight=1.0, layer=BUILDING, far=None, pivot='middle', **k):
    if far is None:
        half = 0.5 * (w * w + d * d) ** 0.5
        far = [half + 55, half + 130, 1400 if h > 25 else 900] if layer == BUILDING else [18, 45, 100]
    else: far = [round(far[0] * 1.35), round(far[1] * 1.35), max(far[2], round(far[1] * 1.7))]
    if name in ('nest_one', 'city_tower_a', 'city_tower_b'): far = [170, 260, 1400]                # their simple shape is only for the distance
    return dict(name=name, category=cat, size=[w, h, d], zones=zones, weight=weight, layer=layer, far=far, pivot=pivot, **k)

HOMES_ALL = ['chilonzor', 'yunusobod', 'ring']
PIECES = [
    # homes
    _p('panel4', 'home', 58.0, 13.6, 13.6, ['chilonzor', 'yunusobod', 'station'], 1.4),
    _p('khrush5', 'home', 39.4, 17.6, 13.8, ['chilonzor', 'station', 'navoi'], 1.0),
    _p('panel5', 'home', 48.4, 16.8, 14.0, ['chilonzor', 'yunusobod', 'station'], 1.2),
    _p('panel7', 'home', 38.4, 25.2, 14.2, HOMES_ALL, 0.9),
    _p('panel9a', 'home', 43.6, 30.6, 14.8, HOMES_ALL, 1.2),
    _p('panel9b', 'home', 24.6, 31.6, 17.2, HOMES_ALL + ['station'], 0.8),
    _p('tower16', 'home', 28.4, 52.0, 18.4, ['yunusobod', 'ring', 'city'], 0.5),
    _p('stalin3', 'home', 34.6, 15.6, 15.4, ['centre', 'navoi', 'station'], 1.0),
    _p('brick3u', 'home', 62.0, 13.8, 30.0, ['centre', 'navoi', 'station'], 0.5),
    _p('oldsoviet5', 'home', 36.4, 19.4, 15.0, ['centre', 'navoi', 'station'], 0.8),
    # modern
    _p('office_a', 'office', 36.0, 24.0, 18.4, ['centre', 'city', 'navoi', 'ring'], 1.0),
    _p('office_b', 'office', 26.0, 37.0, 22.4, ['centre', 'city', 'yunusobod'], 0.8),
    _p('office_c', 'office', 44.0, 19.5, 18.6, ['centre', 'navoi', 'city'], 0.8),
    _p('mall', 'shop_big', 72.0, 18.0, 48.0, ['city', 'yunusobod', 'chilonzor', 'ring'], 0.4),
    _p('hotel_uzbekistan', 'landmark', 98.0, 64.0, 27.0, ['centre'], 0.0),
    _p('nest_one', 'landmark', 52.0, 168.0, 46.0, ['city'], 0.0),
    _p('city_tower_a', 'tower', 31.0, 98.0, 31.0, ['city'], 1.0),
    _p('city_tower_b', 'tower', 40.0, 76.0, 25.0, ['city', 'ring'], 1.0),
    _p('school', 'public', 62.0, 13.6, 18.6, ['chilonzor', 'yunusobod', 'mahalla', 'station'], 0.3),
    _p('hospital', 'public', 66.0, 27.5, 21.0, ['chilonzor', 'yunusobod', 'ring'], 0.2),
    # shops
    _p('shop_a', 'shop', 10.4, 4.9, 9.6, ['chilonzor', 'yunusobod', 'navoi', 'chorsu', 'mahalla', 'station'], 1.2),
    _p('shop_b', 'shop', 14.4, 5.4, 10.8, ['chilonzor', 'yunusobod', 'navoi', 'chorsu', 'station', 'ring'], 1.0),
    _p('shop_c', 'shop', 12.4, 8.8, 11.8, ['chilonzor', 'yunusobod', 'navoi', 'chorsu', 'station'], 0.9),
    _p('shop_d', 'shop', 22.4, 5.2, 10.6, ['chilonzor', 'yunusobod', 'chorsu', 'station', 'ring'], 1.0),
    _p('supermarket', 'shop_big', 34.0, 9.0, 27.0, ['chilonzor', 'yunusobod', 'ring'], 0.6),
    _p('choyxona', 'food', 20.0, 7.2, 15.6, ['chorsu', 'mahalla', 'chilonzor', 'yunusobod', 'ring'], 0.6),
    _p('fuel_station', 'fuel', 28.0, 6.8, 22.0, ['ring', 'yunusobod', 'chilonzor'], 0.0),
    _p('kiosk', 'kiosk', 3.6, 3.3, 3.0, ['chilonzor', 'yunusobod', 'centre', 'station', 'chorsu', 'navoi'], 1.0, far=[24, 60, 220]),
    _p('market_stall', 'stall', 3.2, 2.9, 2.8, ['chorsu', 'mahalla', 'station'], 1.0, far=[18, 45, 140]),
    # mahalla
    _p('house_a', 'mahalla', 14.0, 5.6, 10.6, ['mahalla'], 1.2),
    _p('house_b', 'mahalla', 12.0, 8.4, 11.0, ['mahalla'], 1.0),
    _p('house_c', 'mahalla', 16.0, 6.0, 11.6, ['mahalla', 'ring'], 1.0),
    _p('house_d', 'mahalla', 11.0, 4.9, 9.6, ['mahalla'], 1.0),
    _p('wall_3m', 'wall', 3.0, 2.6, 0.4, ['mahalla'], 1.0, far=[26, 60, 200]),
    _p('wall_gate', 'wall', 4.4, 3.3, 0.7, ['mahalla'], 0.4, far=[30, 70, 220]),
    # landmarks
    _p('chorsu_dome', 'landmark', 78.0, 31.0, 78.0, ['chorsu'], 0.0),
    _p('tv_tower', 'landmark', 58.0, 230.0, 58.0, ['yunusobod'], 0.0, ),
    _p('minor_mosque', 'landmark', 64.0, 46.0, 60.0, ['yunusobod'], 0.0),
    _p('oliy_majlis', 'landmark', 86.0, 37.0, 80.0, ['park'], 0.0),
    _p('navoi_theatre', 'landmark', 56.0, 24.0, 84.0, ['centre'], 0.0),
    _p('ezgulik_arch', 'landmark', 64.0, 17.5, 8.0, ['centre'], 0.0),
    _p('circus', 'landmark', 74.0, 29.0, 74.0, ['navoi'], 0.0),
    _p('station', 'landmark', 112.0, 25.0, 32.0, ['station'], 0.0),
    _p('temur_statue', 'landmark', 15.0, 13.6, 15.0, ['centre'], 0.0, far=[45, 110, 600]),
    _p('metro_entrance', 'metro', 7.2, 3.8, 12.0, ['centre', 'chilonzor', 'navoi', 'yunusobod', 'station', 'chorsu'], 0.0, far=[32, 80, 260]),
    _p('fountain', 'fountain', 18.0, 5.4, 18.0, ['centre', 'park', 'city'], 0.0, far=[45, 110, 350]),
    # the player's own house with three garage bays; empty child transforms mark the car places, the door and the menu car
    _p('home_garage', 'landmark', 24.0, 6.0, 17.0, ['mahalla', 'centre'], 0.0, far=[55, 120, 500],
       points=[dict(name='Spot1', p=[-10.0, 0.0, -5.05]), dict(name='Spot2', p=[-6.25, 0.0, -5.05]), dict(name='Spot3', p=[-2.5, 0.0, -5.05]),
               dict(name='Door', p=[3.1, 0.0, 1.15]), dict(name='MenuSpot', p=[-5.6, 0.0, 3.5])]),
    # second version: places the player visits. Door = where a person stands, Park1.. = car places (+Z = the way out to the street)
    _p('shop_ovchi', 'landmark', 9.4, 5.0, 8.8, ['chorsu', 'ring', 'mahalla'], 0.0, points=[dict(name='Door', p=[0.0, 0.0, 3.75])]),
    _p('avtosalon', 'landmark', 26.0, 8.4, 22.0, ['ring', 'yunusobod', 'chilonzor'], 0.0, points=[dict(name='Door', p=[-5.4, 0.0, 2.3])] + [dict(name=f'Park{i + 1}', p=[x, 0.0, 4.8]) for i, x in enumerate((1.6, 4.4, 7.2, 10.0))]),
    _p('patrul_post', 'landmark', 14.4, 5.4, 9.0, ['ring', 'chorsu', 'station', 'yunusobod'], 0.0, points=[dict(name='Door', p=[2.1, 0.0, 1.0]), dict(name='Park1', p=[-2.0, 0.0, -1.5]), dict(name='Park2', p=[-4.8, 0.0, -1.5])]),
    _p('shifoxona', 'landmark', 18.8, 8.8, 13.0, ['chilonzor', 'yunusobod', 'mahalla', 'centre'], 0.0, points=[dict(name='Door', p=[-1.5, 0.0, 5.8])]),
    # street
    _p('lamp_single', 'lamp', 0.5, 9.2, 3.0, ['any'], 1.0, PROP, [26, 70, 260], 'pole'),
    _p('lamp_double', 'lamp', 0.5, 9.8, 5.4, ['any'], 1.0, PROP, [26, 70, 280], 'pole'),
    _p('signal_vehicle', 'signal', 5.4, 6.4, 0.7, ['any'], 1.0, PROP, [24, 65, 220], 'pole', signal='vehicle'),
    _p('signal_walk', 'signal', 0.5, 3.3, 0.5, ['any'], 1.0, PROP, [18, 45, 130], 'pole', signal='walk'),
    _p('bus_stop', 'bus_stop', 5.4, 2.9, 2.2, ['any'], 1.0, PROP, [24, 60, 200]),
    _p('bench', 'bench', 1.9, 0.9, 0.75, ['any'], 1.0, PROP, [14, 34, 90]),
    _p('bin', 'bin', 0.55, 1.05, 0.5, ['any'], 1.0, PROP, [12, 28, 70]),
    _p('billboard', 'billboard', 6.4, 8.4, 1.0, ['any'], 1.0, PROP, [35, 95, 420], 'pole'),
    _p('fence_3m', 'fence', 3.0, 1.15, 0.1, ['any'], 1.0, PROP, [16, 45, 120]),
    _p('guardrail_4m', 'fence', 4.0, 0.8, 0.4, ['ring'], 1.0, PROP, [18, 50, 160]),
    _p('bollard', 'bollard', 0.26, 0.95, 0.26, ['any'], 1.0, PROP, [12, 28, 70]),
    _p('utility_pole', 'pole', 1.9, 8.8, 0.5, ['mahalla', 'chilonzor', 'ring'], 1.0, PROP, [24, 65, 220], 'pole'),
    _p('sign_crosswalk', 'sign', 0.75, 3.0, 0.16, ['any'], 1.0, PROP, [18, 48, 140], 'pole'),
    _p('sign_speed60', 'sign', 0.75, 3.0, 0.16, ['any'], 1.0, PROP, [18, 48, 140], 'pole'),
    _p('sign_give_way', 'sign', 0.85, 3.0, 0.16, ['any'], 1.0, PROP, [18, 48, 140], 'pole'),
    _p('sign_no_entry', 'sign', 0.75, 3.0, 0.16, ['any'], 1.0, PROP, [18, 48, 140], 'pole'),
    _p('flower_bed', 'green', 3.0, 0.95, 1.5, ['centre', 'park', 'city', 'any'], 1.0, PROP, [18, 45, 130]),
    _p('container_bins', 'bin', 4.4, 1.9, 1.9, ['chilonzor', 'yunusobod', 'mahalla', 'station'], 1.0, PROP, [18, 45, 130]),
    # green
    _p('chinar_a', 'tree', 13.0, 15.0, 13.0, ['centre', 'navoi', 'chilonzor', 'park', 'any'], 1.0, PROP, [30, 75, 520], 'pole'),
    _p('chinar_b', 'tree', 9.6, 11.4, 9.6, ['centre', 'navoi', 'chilonzor', 'yunusobod', 'any'], 1.2, PROP, [28, 70, 460], 'pole'),
    _p('poplar', 'tree', 4.4, 17.0, 4.4, ['ring', 'mahalla', 'yunusobod', 'park'], 0.8, PROP, [30, 75, 600], 'pole'),
    _p('pine', 'tree', 6.4, 11.6, 6.4, ['centre', 'park', 'yunusobod', 'city'], 0.6, PROP, [28, 70, 460], 'pole'),
    _p('mulberry', 'tree', 7.0, 6.6, 7.0, ['mahalla', 'chilonzor', 'chorsu', 'ring'], 1.0, PROP, [24, 60, 360], 'pole'),
    _p('bush', 'bush', 1.7, 1.35, 1.7, ['any'], 1.0, PROP, [14, 34, 110], 'pole'),
    _p('hedge_2m', 'hedge', 2.0, 1.05, 0.85, ['any'], 1.0, PROP, [16, 40, 130]),
]
BY_NAME = {p['name']: p for p in PIECES}
