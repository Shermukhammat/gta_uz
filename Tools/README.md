# Tools

Small programs that make game files. None of them is needed to open or build the project.

| Folder | Makes | How to run |
|---|---|---|
| `unity.ps1` | Runs Unity without a window: compile, editor methods, tests, pictures | see the notes at the top of the file |
| `audio/` | `Game/Assets/Audio`: engine loops, effects, city sound, menu music | `gcc -O3 -march=native -ffast-math -shared -fPIC -o libeng.so engsynth.c -lm`, then `python post.py`, `python sfx.py`, `python world.py`, `python music.py` (numpy, scipy, soundfile). Output goes to `out/` |
| `ui/` | `Game/Assets/UI`: logo, app icon, buttons in one picture | `python logo.py`, `python atlas.py` (cairocffi, fonttools). Fonts in `fonts/`, output in `out/` |

The engine sounds are calculated, not recorded: `engsynth.c` simulates cylinder pressure, valves, exhaust and intake pipes.
All sounds and the menu melody were made for this game, so there is nobody to ask or credit.
