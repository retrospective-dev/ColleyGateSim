# Colley Gate

A walk/drive simulator of Colley Gate, Cradley (Halesowen), on its own C# engine. About 2.5 × 2.4 km, built from real map data.

## Run
Windows: run `ColleyGate.exe`. Needs a graphics driver with OpenGL 4.5. If it fails to start, see `%LOCALAPPDATA%\ColleyGate\crash.log`.

From source (.NET 10 SDK):

    dotnet run -c Release
    dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist/win-x64

Controls are listed on the start screen (Esc brings it back). F3 shows debug information.

## Phyrexian Engine

The engine is its own library in `engine/` and knows nothing about Colley Gate. A game implements `IStage` (ground height and how to draw itself) and gets the rest.

- `engine/Renderer.cs`, `engine/Shaders` - painted cel renderer: two-tone light, ink outlines, 3 shadow cascades
- `engine/Gltf.cs` - reads glTF 2.0 (`.glb`, or `.gltf` with its files beside it): meshes, transforms, normals, vertex and base colours, PNG/JPEG base textures. Not animation, bones, lines, strips or Draco/meshopt compression
- `engine/Scene.cs` - the content folder (`content/world.json` and `content/models`), placed entities, collision outlines
- `engine/Net.cs` - UDP: connection handshake, ordered reliable messages, newest-wins updates
- `editor/` - the Phyrexian Editor
- `src/Game` - the game: map, vehicles, traffic, pedestrians, multiplayer session (`Online.cs`), HUD

### Editor

Run `Phyrexian Editor.cmd` in the Windows build, or `dotnet run -c Release --project ColleyGate.csproj -- --editor`.

1. Drop a `.glb` on the window or press Import model. In Blender: File > Export > glTF 2.0.
2. Click the ground to place it. Shift places several; Q and E turn it.
3. Set scale, style, tint and collision on the left, and exact position on the right.
4. Save. A running game updates itself. Exporting a model again over its file in `content/models` updates the editor too.

Right mouse + WASD flies, wheel changes speed. Collision is a box or a circle around the whole model, so an arch or doorway is solid.

### Playing together

One player picks Host a game; the others pick Join a game and type the host's address. Everyone needs the same version and the same `content` folder. On one network, use the host's local address and allow the game through Windows Firewall. Over the internet, the host forwards UDP port 27750. Up to 16 players. Traffic and pedestrians are off while playing together. Traffic between players is not encrypted. The host limits how fast others can move, but this is not full cheat protection.

- `assets` – baked map, embedded in the exe
- `tools` – the bake: `fetch_map.py` (download), `bake_map.py`, `bake_font.py`

OpenTK supplies only the OpenGL/GLFW bindings, and StbImageSharp reads pictures inside models.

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
