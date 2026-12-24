# UZ Drive: open world design

Date: 2026-12-23. Owner: Shermuhammad. He asked for the work to go ahead without questions, so every
choice marked **(call)** was made for him and can be changed.

## Intent
A realistic, GTA-like open world driving game set in a simplified Tashkent. It must look professionally
made, drive like a professional car game, and run easily on regular phones.
"I'm not expecting GTA 6 level, but car driving physics like a professionally made car game."

## Goals
1. **Driving** that feels real: engine with gears, tyre grip and slides, weight transfer, visible body roll
   and wheel movement, believable steering on a touch screen.
2. **Cars**: Nexia 2 (existing, polish it), Nexia 1, Nexia 3, Spark, Cobalt, Tracker, Tico, Damas. Asked for later the same day:
   Onix, then Malibu 1 and 2, Equinox, Lacetti, Gentra, Labo. **Each car has a gearbox**, automatic or manual, the player's
   choice, and it must feel like a real one: gear lever with an H pattern, revs, engine braking, optional clutch pedal.
3. **World**: open map, "Tashkent, some parts or a simplified version", with NPC cars and NPC people.
4. **On foot**: walk, enter and leave cars, take NPC cars. Asked for later the same day: two heroes to choose from,
   **Bolta** (man, default) and **Aziza** (woman); the driver's door opens and closes when the hero or city people
   get in and out; the camera button switches between first person and third person, on foot and in the car (cockpit).
5. **Sound**: engine that follows RPM and load, tyres, wind, impacts, horn, steps, city.
6. **Brand**: logo, app icon, start menu.
7. **Home with a garage** (asked for later the same day, "like GTA 6"): the player's own house in the mahalla with a garage
   that keeps 3 cars, any car with its colour, also after the game is closed. The house door saves the game. The start menu
   shows the chosen car in front of this house.
8. **Speed**: 60 fps target, never below 30, on Infinix X6855 (Helio G99, Mali-G57 MC2, 2436x1080).

## Two versions
**First APK:** the city, driving, gearboxes, heroes, doors, home and garage, taxi. All cars are open to try.
**Second APK** (his words: "guns in markets", "police with arms, no real IIV signs", "cars buy or find from the city like gta",
"if robs the car police need to notice"):
- Four invented guns (pistol, small automatic, hunting shotgun, rifle), sold in "Ovchi" shops near the bazaars for taxi money.
- Invented "PATRUL" police: plain star, white and blue cars with siren, armed officers on foot and in cars, five wanted stars.
  Stealing a car in sight of police or people, shooting and hurting people bring stars. Out of sight they fade.
- Hurt: start again at a clinic, pay a bill. Caught: start again at a police post, pay a fine, guns are gone.
- Showroom "Avtosalon": buy cars with money, choose gearbox and colour. The game starts with one car, Legenda 2. Any car can be taken
  from the street and kept in the garage; city cars are automatic or manual by chance, as common as in real life (`manualShare`).
- No blood. Children are never hurt.

## Non-goals
Story missions, online play, iOS build, night cycle, interiors of houses, shooting out of cars.

## Anti-goals
Looks like a toy or a low-poly demo. Floaty or on-rails car. A pretty city that drops to 20 fps.

## Calls made for him
- **(call)** Look: realistic materials and light, not low-poly style. Late-afternoon sun, clear sky, mountains.
- **(call)** Names are invented Uzbek words that do not sound like the real cars (the first, closer ones were too much
  "Chevrolet" for him). Legenda 1, 2, 3 (Nexias, his choice), Chaqqon (Spark), Sardor (Cobalt), Lochin (Onix), Burgut (Tracker),
  Chumoli (Tico), Karvon (Damas), Mehnatkash (Labo, his choice), Jayron (Lacetti), Safar (Gentra), Sulton 1 and 2 (Malibu),
  Qoplon (Equinox), To‘rtlik (VAZ-2104, only as a city car). Two invented makes with own badges: DEV and TULPOR.
  All names and prices sit in one table in `GameBuilder.cs`.
- **(call)** Logo: U and Z drawn as one line like a race track, DRIVE under it, white and orange. Script: `Tools/ui/logo.py`.
- **(call)** Only models with a believable free licence. Every free Spark, Cobalt and Tracker found on
  Sketchfab was a re-upload of a paid model (one shows the shop's name on its plate), so those three and
  the Onix get our own designs, built from the licensed meshes. A bought model can replace them later through the same importer.
- **(call)** The map is invented but follows the real city: main streets, landmarks and their directions
  from each other are right, distances are compressed about 3 times.
- **(call)** Taxi work as something to do in the city: one button, passengers at the kerb, a route, money and stars.
- **(call)** UI language is Uzbek (Latin), as in the current HUD.
- **(call)** Work stays on the local branch `open-world`. Nothing is pushed.

## Approaches considered
| | Trade-off | |
|---|---|---|
| WheelCollider tuned harder | Quick, but grip, slides and low-speed feel are limited by PhysX | no |
| **Own ray-cast wheel physics** with a combined-slip tyre curve | More work, full control, cheap on phones, testable | **chosen** |
| Import a real OSM extract of Tashkent | True streets, but messy junctions and no time to clean them | no |
| **Generated map from a hand-planned street graph** | Clean junctions, lanes for traffic come for free | **chosen** |
| Realtime lights everywhere | Too slow on Mali | no |
| **One realtime sun near the player, baked light and AO for the rest** | Best look per millisecond | **chosen** |

## Budgets (per frame, on the test phone, medium quality)
- 250k triangles, 180 draw calls, render scale 0.75 to 0.85, one shadow cascade up to 40 m.
- Player car LOD0 up to 35k triangles, then 12k / 4k / 900. Traffic uses LOD1 and lower.
- Person 3.5k / 1k / 250 triangles. Tree 1.2k / 300 / 2 crossed cards.
- Building 0.5k to 6k near, under 200 far. Textures 1024 or smaller, ASTC, total under 250 MB. APK under 200 MB.
- No garbage per frame in gameplay scripts (`FindObjectsOfType`, LINQ, `new[]` and string building stay out of Update).

## Map plan (metres, +x east, +z north, origin = Amir Temur square)
Area about 1900 x 1700. Order of importance: driveable and good-looking roads first, then variety.
- **Amir Temur xiyoboni** (0,0): round park, radius 70, ring road around it, statue in the middle, chinar trees.
  **Mehmonxona O'zbekiston** (wide, slightly curved lattice slab) on its east side near (135,10).
- **Amir Temur shoh ko'chasi**: x=0 from z=-700 to z=800, 6 lanes with a green median.
- **Teleminora** (TV tower) near (120,720). **Minor-style white mosque** near (-160,560) by the canal.
- **Mustaqillik maydoni** (-330,120): paved square, fountains, colonnade arch with storks (ezgulik arkasi style).
- **Navoiy ko'chasi**: runs west from Mustaqillik maydoni to Chorsu, 4 to 6 lanes.
- **Chorsu bozori** (-820,330): big blue-turquoise ribbed dome, stalls. **Sirk** (-620,230): round blue roof.
- **Mahalla / eski shahar** (-850..-600, 350..620): narrow streets, low clay and brick houses, gates, aryk ditches.
- **Tashkent City, Nest One** (-560,-120): glass towers. **Oliy Majlis** and park (-700,-330).
- **Navoiy teatri** (-160,-140) with a fountain square.
- **Anhor canal**: north to south near x=-240, with road bridges.
- **Temir yo'l vokzali** (150,-640).
- **Chilonzor** (-900..-400,-800..-450) and **Yunusobod** (200..750, 200..800): 4, 5, 7 and 9 storey panel blocks with yards.
- **Kichik halqa yo'li**: ring road along the edge, 6 lanes, 80 km/h, one overpass on the north side.
- Fuel stations (2), bus stops, shops with Uzbek signs (Oziq-ovqat, Dorixona, Choyxona, Osh markazi, Avto ehtiyot qismlar, Non).
- Outside the ring: fields, poplars, then haze and the Chimgan mountains in the sky.

## Success
He installs the APK, starts in his Legenda 2 at his home by Chorsu, drives through a living city, gets out, takes a
Karvon from traffic, and it stays smooth.
