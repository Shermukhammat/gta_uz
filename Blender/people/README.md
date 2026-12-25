# People pipeline
1. `pipeline/build.py all` builds every person (MakeHuman data in `dl/`, see CREDITS.md) into `cast/`: three LODs, one 1024 atlas, 2 bone weights.
2. `pipeline/clips.py` makes the clips from CMU motion capture and from hand-made poses.
3. `pipeline/export.py` writes `export/people.bin` and the atlases in `Assets/People/Textures`.
4. In Unity: menu UZ > Life > 0. Build people (or `-Method PeopleBuilder.BuildAll`) makes meshes, clips, materials, prefabs, `Player.prefab` and `LifeSystems.prefab`.
Unity needs only step 4. The Python steps run with Python 3.11, numpy, scipy, numba, opencv and bpy; the paths at the top of the scripts are those of the build machine.
