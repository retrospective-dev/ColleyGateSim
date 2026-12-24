# Colley Gate

A walk/drive simulator of Colley Gate, Cradley (Halesowen), on its own C# engine. About 2.5 × 2.4 km, built from real map data.

## Run
Windows: run `ColleyGate.exe`. Needs a graphics driver with OpenGL 4.5. If it fails to start, see `%LOCALAPPDATA%\ColleyGate\crash.log`.

From source (.NET 10 SDK):

    dotnet run -c Release
    dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist/win-x64

Controls are listed on the start screen (Esc brings it back). F3 shows debug information.

## Layout
- `src/Engine` – painted cel renderer (two-tone light, ink outlines from depth, normal and material buffers, 3 shadow cascades, MSAA), meshes, SDF text, UI batch, synthesised audio (WinMM), PNG writer
- `src/Shaders` – GLSL; every surface texture is procedural
- `src/Game` – map and collision, world builder, vehicle physics, traffic, pedestrians, HUD and main loop
- `assets` – baked map, embedded in the exe
- `tools` – the bake: `fetch_map.py` (download), `bake_map.py`, `bake_font.py`

OpenTK supplies only the OpenGL/GLFW bindings.

## Test
    dotnet run -c Release -- --selftest
    dotnet run -c Release -- --shot out.png --car --hour 21 --weather 2 --sim 5 --throttle 0.6

## What is real and what is not
Roads, street names, building footprints, most building heights, terrain (4 m grid from the 2 m LIDAR survey), tree positions and heights, woods, streams, the railway, bus stops, post boxes, crossings and shop names/positions come from open data. Facades, roofs, colours, gardens, fences, parked cars and lamp posts are generated. The Little Chop House and the terrace joined to it are modelled from photographs (`src/Game/Landmarks.cs`); the parts no photograph shows are guessed. A shopfront's real colours and layout go in `tools/shops.json`. To add or fix a shop sign, edit `SIGNS`/`SHORT` in `tools/bake_map.py` and bake again.

## Data credits
- Map data © OpenStreetMap contributors, ODbL, via Overture Maps Foundation (also Microsoft building footprints, ODbL, and Overture places)
- Terrain Tiles on AWS (Mapzen/Tilezen and their sources)
- Ground heights: Environment Agency LIDAR 2 m terrain model, © Environment Agency copyright and/or database right, Open Government Licence v3.0 (via Terrain Tiles)
- Trees and woodland: High Resolution Canopy Height Maps by WRI and Meta, CC BY 4.0
- The Little Chop House and the Saporito shopfront were modelled by eye from two photographs on Geograph, [6140144](https://www.geograph.org.uk/photo/6140144) and [1537822](https://www.geograph.org.uk/photo/1537822) (CC BY-SA 2.0). No photographs are included in the game.
- Font: Inter, SIL Open Font License

## Licence
The code is under the [MIT licence](LICENSE). The baked data in `assets` is not: it keeps the licences of its sources, listed above.
