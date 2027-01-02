# Cars: from the finished model to the game

The cars thread delivers for each car `<id>.fbx` (near model, near wheels), `<id>_cabin.fbx`, `<id>.json`, `<id>_albedo.png` and `<id>_mask.png`.
These steps make the rest. They run in this order, each as `python3 <step>.py <Assets> <id>…` on a copy of `Cars/Models` (Blender as Python
module `bpy`, numpy, scipy, Pillow; `MESHOPT=<libmeshopt.so>` for `levels.py`):

| step | what it does |
|---|---|
| `gaps.py` | only cars with `seams` in `parts.py` (gaps drawn as dark strips): cuts the skin along them |
| `doors.py` | the driver's door as an own mesh |
| `strip.py` | throws away what nobody sees |
| `parts.py` | which triangle belongs to which part that can break off (table `CARS`), covers, engine bay, boot, lining of the right door |
| `mirrors.py` | glass and case of the mirrors |
| `plates.py` | empty plate and figures into the top rows of the picture. **Before `levels.py`**: the far models show the number of the picture |
| `levels.py` | level 1 (from 11 m), and with `views.py` levels 2 and 3 (from 34 m and 85 m): the near model painted from five sides on a simple closed shape. `--far` only makes 2 and 3 again |
| `far.py` | wheels of the far levels |
| `hinges.py` | hinge of the door (new cars) |
| `tuck.py` | the inside does not stick out of the skin (not for the Han) |
| `inside.py` | the inner side of the driver's door |
| `reardoor.py` | only the police car (Malibu 2): its left rear door as a piece of its own, and the place on the back seat |
| `police.py` | the plastic bench and the bars of the rear windows (`People/Police/malibu2_*.bytes`), any time after `reardoor.py` |

`python3 fbx.py --check <file>…` last: every file has to be written with `fbx.save`, else Unity turns the parts.
Only a new inside: `parts.py --lining <Assets> <id>…`, `tuck.py`, `inside.py`, check.

Look at the result without Unity with `Tools/shade` (README there): all sides, levels 0 to 3, lamps on, parts gone (`_Gone`), open door.
Vertex colours: R shade, G dust, B lamp (code × 16 + 8), A part (number × 16 + 8). Everything in the files is in Blender axes: x = −Unity x, y = −Unity z, z = Unity y.
Then Unity: job `cars` before `scene` in `Tools/ci/request.txt`.
