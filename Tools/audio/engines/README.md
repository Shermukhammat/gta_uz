# Engine sounds from real recordings

The petrol engines and the bus are cut out of free recordings of real cars, turn by turn, and played back turn by turn in the
order of the recording. Electric motors are calculated while driving. Nothing here is needed to build the game: the finished
files are in `Game/Assets/Audio/Engine`.

## In the game
- `<engine>.bytes`: every crankshaft turn of an engine at many speeds, outside and from the seat, with and without gas, and its
  starter and switch-off. Read by `Scripts/Audio/EngineFile.cs`, played by `EngineVoice.cs` (your own car).
- `<engine>_loop_<rpm>.wav`: short loops for the cars around you (`TrafficAudio.cs`). `ev_*` are the motors.
- Which car has which engine: `engineSound` and `enginePitch` in `Editor/Vehicles/CarSpecLibrary.cs`; loudness of a car:
  `CarSpec.EngineLoudness` (1 = as recorded). The whole mix goes through `Limiter.cs`.

## How they were made
All scripts use the folder `/tmp/eng` (put `build` at `/tmp/eng/t`, `pack` at `/tmp/eng/pack`, the files of `find` in `/tmp/eng`).
1. `find/`: `idx.py` reads the lists of two free collections on Hugging Face (`Fhrozen/FSD50k`, `benjamin-paine/freesound-laion-640k`),
   `find.py "<words>"` searches them, `want.py` + `fetch.py <ids>` fetch single recordings (only CC0 and CC BY), `conv.py` turns
   them into wav, `spec.py` draws them. `recordings.txt` lists what was fetched, not all of it is used.
2. `build/`: `track.py` finds the engine speed over time, `bank.py`/`make*.py` cut the turns, order them, take jumps in loudness and
   strange tones out. `fams.py` builds the six petrol engines (which recordings and which seconds: at its top), `busrec.py` +
   `bus.py` the diesel, `starts.py` the starters and switch-offs, `loops.py` the loops of the traffic (it needs `Tools/sim`).
3. `pack/pack.py <bank> <out.bytes>` packs an engine (ADPCM, `uzpack.c`: `gcc -O2 -shared -fPIC -o uzpack.so uzpack.c`).
4. Hear and check it without Unity: `Tools/sim/sim.sh measure sound <car> <engine.bytes or ev> <out> [seat]` drives a car and writes
   what is heard. `show/video.py` makes a film with captions. Tests: `EngineSoundTests`.

## Rules learned
- A phone speaker plays about 300 to 3000 Hz: loudness has to sit there, not in the bass.
- Turns must keep the order of the recording, picked at random they sound like noise.
- Aim (dB(A), full scale 0): starter -25, idling -29 to -32, full gas -23 low and -18 high, foot off -24, inside about 3 dB less.

## Recordings that are used (freesound.org/s/<number>)
| Engine | Recordings |
|---|---|
| i4_new, i4_16v, i4_old, i4_big, i3_small, i3_turbo | 162499 to 162528 Mercedes 190E on a test bench (Chippy569, CC0); 488956 MGB (sv650nut, CC0); 254221 Lada 1500 (YleArkisto, CC BY 4.0); 19024 Mazda 323 (han1, CC BY 3.0); 425656 Renault Kangoo (Soundholder, CC BY 3.0); 535944 Alfa Brera (marksayer, CC0); 555319 Hyundai ix35 (ladako, CC0); 584878 VW three-cylinder (rodrigocswm, CC0) |
| bus | 610771 Ram 5.9 Cummins (Therancher01, CC0); 500193 Citroën Jumpy 2.0 HDI (chlund, CC0); 504866 city bus (rabbydaw, CC0) |

`Tools/audio/engines.py`, `electric.py`, `engsynth.c` and `sweep.py` made the older, calculated engines (0.3.7 and before). They are
no longer used.
