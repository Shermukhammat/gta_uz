# Task A (driving): credits

No third-party models, textures, sounds or code are used in this part.

- `Assets/Data/Cars/Effects/*.png` (smoke, skid, shadow): drawn in code by `Editor/Vehicles/CarEffectBuilder.cs`. Own work.
- `Assets/Data/Cars/Effects/*.shader`: own work.
- `Assets/Data/Cars/Test/`: test scene only, uses the existing Nexia 2 model (uzb_rx7, CC BY 4.0). Not part of the game.

Facts about the real cars (power, torque, mass, sizes, gear ratios, 0-100, top speed) were read in December 2026 on:
auto-data.net, drom.ru, zr.ru, favorit-motors.ru, autoentusiastas.com.br, vazbook.ru, opelbook.ru, chevrolet.uz, kun.uz, spot.uz,
mercedes-benz-bus.com. `Editor/Vehicles/CarSpecLibrary.cs` says which number came from where and which ones are our own choice.
