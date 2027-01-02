# Real Tashkent, step one: the main roads (2 January 2027)

The user wants the real city at real size: main roads first with simple houses beside them, more in later steps; real heights, bridges
and underpasses; maps that load in pieces while one drives, later also New Tashkent and Chorvoq.

## Decisions
- **Data**: OpenStreetMap (streets with lanes, bridges, tunnels), Overture Maps (houses, water, places), elevation tiles (ground height).
  Credit on the "Mualliflar" page: "© OpenStreetMap contributors (ODbL)", "Overture Maps Foundation", ground heights SRTM.
- **Area**: 9.9 x 10.1 km, from Chilonzor and Chorsu to the big ring, from Minor to the airport. Origin = Amir Temur square, x east, z north, 1 unit = 1 metre.
  About 150 km of main roads (motorway, trunk, primary, secondary) and the houses within 120 m of them.
- **Made without Unity** by `Tools/map/*.py`: the result is finished binary files. So it can be made, looked at and tested in the cloud, and
  the same way serves New Tashkent and Chorvoq.
- **Pieces**: squares of 256 m, each one file (ground, colliders, houses, trees, lamps), packed. `Scripts/Map/MapTiles.cs` reads and unpacks them on a
  second thread and gives the graphics card a little per frame. Far away there is one coarse mesh per 1 km.
- **Roads** stay one `RoadNetwork` for the whole map (small), so the way finding, the radar, traffic, people and police work as they are.
- The old small city stays until the real one has everything (home, shops, police, hospital, races). Until then the real one is a second scene that can be chosen
  in the menu.

## Steps
1. `net.py`: streets, junctions, lanes, lights. 2. `height.py`: ground and the heights of roads at bridges and underpasses. 3. `mesh.py`: asphalt, kerbs, pavements, paint, walls,
decks, colliders. 4. `houses.py`: simple houses from real outlines, trees, lamps. 5. Loading in pieces, scene, menu. 6. Places (home, shops, stations), real landmarks. 7. Map picture.
