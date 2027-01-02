# Bank robbery with friends (planned for 0.3.18, code 21)

State on 2027-01-02: **paused at the user's request.** Done: the place, the name, the design below, and the sheet of surfaces
(`Blender/rooms/surfaces.py`). Nothing of it is in the game yet, no scene or script of the game uses it. Next step: the building.

The wish: "bank robing missoons to with some frends like real one". Friends are driven by the computer, not by other players.
Nobody has to be hurt, no blood, only game money, an invented bank.

## Place
- Free lot between two shops, 344 m from home: middle (-485, 93), front to the west (yaw 268), free from z 73 to z 112.
  Neighbours: `shop_c_c` (-484.1, 117.4) and `shop_b_b` (-481.9, 64.1). Front line about x -490, back about x -470, floor at y about -1.80
  (higher than the ground everywhere, so no hole in the ground is needed; two or three steps in front, the foot goes .6 m down).
- Lanes: 376 at x -499.9 (outermost, heading +z), 375 at -503.4, opposite 373/374. Kerb at x about -497.5. A pedestrian crossing at
  z 90 to 92 leads to the entrance. Lamps (-497.4, 110.1), (-495.9, 76.8).
- To hide with `RoadGap`: poplar (-475.5, 80.6), chinar_b (-473.5, 94.4), poplar (-475.3, 109.5), bush (-472.8, 104.8), bush (-483.3, 74.0),
  poplar (-474.5, 117.5), chinar_b (-467.4, 82.1), poplar (-468.9, 98.6), as far as they stand in the house.

## Look
"Boychechak Bank" (a spring flower; a web search found no such bank). Sign: a flower of six pointed petals with six small ones between them,
brass on emerald green. The same petal is the pointed arch of the front. Light marble, emerald marble, brass, walnut, travertine.

Axes of the house: x right, y up, z to the street, zero at the floor in the glass front. Coming in one looks to -z and has -x at the right hand.

**Outside:** 24 m wide (x -12 to 12), z -20 to 0, portico z 0 to 3.6. Arcade of five equal bays of 4.8 m: pillars .8 x .9 m with a brass ring at 3.3 m,
openings 4.0 m with equilateral pointed arches 3.46 m high (top 6.76); both ends of the portico with an arch of 2.6 m. Ceiling of the portico 7.0,
frieze to 8.7 with the name in bronze letters and the sign. Glass wall at z 0 up to 5.9 in dark bronze frames, sliding doors 3.0 x 2.6 m that open by
themselves, a brass lattice above it to 7.0. Roof 8.2, parapet 8.8. Side walls with four pointed niches of dark glass, plain back with a steel
door and air conditioners, paved strips with plants, at the north side three places for cars (the ring for parking, about 12 m from the door).

**Inside:** hall x -11.6 to 11.6, z -11.2 to -.15, 6.0 m high. Marble floor with green bands, the round flower of 5 m at (0, 0, -5.6), a round luminous
ceiling of 6.4 m above it. Four round columns (.7 m) at (+-4.6, -2.6) and (+-4.6, -8.6) that open to 2.6 m at the ceiling. Counter along x -8.6,
z -10.4 to -1.6, four places with glass, walnut wall and clock behind, a low gate at its end. Other side: two benches, plants, posters, two cash
machines at x 11.6, two desks at z -9 to -6. Back wall z -11.2 with an opening 6.4 m wide and 3.6 m high, sign and letters above. Lobby of the vault
z -14.6 to -11.2 with a bar gate, the round vault door of 2.6 m at z -14.6, vault x -5 to 5, z -19.6 to -15.2, 3.2 m high: deposit boxes, tables
and trolleys with money, a few gold bars. Two closed doors ("DIREKTOR", "XIZMAT XONASI").

## How it is made
- **One material for the whole house, outside and inside**: a new shader "UZ/Room" (`Kit/Shaders/Room.shader`; passes ForwardLit, ShadowCaster, DepthOnly;
  pattern: `KitBuilding.shader` and `KitCommon.hlsl`) with the surfaces as a Texture2DArray of 512 dots a picture, which repeats by itself.
  Alpha: below half = stone, wood, paint (shine x 2), above = metal. `u = (layer + 16 if outside) * 32 + 8 + u in repeats`, `v` in repeats.
- **Baked light**, 1024 dots, stored as sqrt(v / 4): R lamps inside (always on, they light the portico at night), G daylight (outside faces divided by the
  open value of their direction, so it works as shade x sky light), B alarm lamps (red, pulsing, the others go down to 40 %), A lamps on the front (only at
  night). Its place is packed into the vertex colour as 2 x 16 bit and unpacked in the vertex shader. Unwrapped with `xatlas`, baked with Cycles (`bpy`);
  moving parts (vault door, sliding doors) keep their own light.
- Sun in real time with shadows (afternoon sun falls through the arches on the floor). Outside faces also get `UzLamps`. Lamp light is multiplied by
  2^(.35 - exposure of the hour). Shiny floor and brass: a cube of 128 dots in the same three groups of light, projected on the hall.
- People, cars and guns inside: a room box in `UZLight.hlsl` that replaces the blue light of the sky.
- Levels: to 45 m with the inside (10 to 15 thousand triangles), to 110 m only the outside, then a box. A simple mesh throws the shadows.
- Files: `Blender/rooms/surfaces.py` (done), `Blender/rooms/room.py` (faces with surfaces, unwrapping, baking, writing; later also for the home, the gun
  shop and the metro), `Blender/rooms/bank.py` (writes `bank.bytes` and `bank.json` with all boxes and points: doors, counters, money, places of
  people, the single source for builder and tests), `Editor/City/BankBuilder.cs` called by `GameBuilder.BuildScene` (pattern: `ThievesBuilder.cs`).
- New pictures and `.bytes` need their own line in `.gitattributes` (LFS cannot be written from the cloud) and complete metas.
- The app is 195.5 MB, the limit is 200 MB.

## The mission
1. The friends wait at a tea house near home: a new kind of place at the END of `PoiType`, a ring of light, a page "plan". Needs a car, no stars,
   not again within three game days.
2. They get in (front right seat; the second one waits at the bank or sits behind). The way is shown, a ring for parking.
3. In with the friends: "Hech kim qimirlamasin!" People raise their hands and kneel, the guard gives up, the alarm starts, about 75 s until the police come.
4. A friend opens the vault door (18 to 20 s) while the hero takes the bundles on the four counters (1.5 s each). Then the vault: bags at eight
   places, 2 s each. Staying longer = more money and more stars (3 to 4).
5. Out to the car, shake off the police, to the farther thieves' garage (583, -164), a page with the shares. At most 450 mln altogether, a third of it his.
   Caught, dead or car destroyed = money lost, another try later.

Code: `Scripts/Missions/{BankPlan, Heist, HeistCrew, BankHall, Actor, RoomLight}.cs`, `Scripts/UI/{MenusHeist, HeistHud}.cs`, sounds `Tools/audio/bank.py`
(alarm bell, vault door, money), Uzbek sentences of the crew from Common Voice (CC0) with `Tools/audio/voices.py`, tests
`Tests/PlayMode/Missions/HeistTests.cs` in the street configuration of `Tools/sim`, a film for the cloud build.
To use again: `Scripts/Filling/Stroll.cs` and `StationMan.cs` (walking by points), `PedestrianManager.Hire`, `GunHold`, `hud.ShowJob`, `Work`, `Radar.Gps`, `Wanted.Set`.
`Heist.On` must exclude taxi and race. Policemen must come in through the entrance.

## Small repairs planned with it
- Deepal S07 (also Chazor and L07): small dark marks beside the windscreen, seen from the driver's seat (`tuck.py`, `inside.py`).
- F-35: the dust it blows up while standing on its jets is almost invisible in the real game (`JetWash.cs`).

## Left open from build 41 (0.3.17)
The long tests ran into their limit of 25 minutes (`play 124 1500 s` in status.txt), so they gave no result; the quick tests (2989) and the films were fine.
Probably only too slow since the flying tests of the F-35 were added. With the next build: raise the limit of `play` in `Tools/ci/unity.sh` or split it in two.
