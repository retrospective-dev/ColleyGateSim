# Colley Gate

A walk/drive simulator of Colley Gate, Cradley (Halesowen), on its own C# engine. About 2.5 × 2.4 km, built from real map data.

Drawn like a sunny PS2-era platformer. The older comic-book look ends at commit `7b1ef8b`. Every shop has a carved name board, raised letters and a hanging emblem to suit its trade: `src/Game/Emblems.cs` models them, `src/Game/Shopfront.cs` builds the fronts and `src/Game/ShopNames.cs` holds the made-up names.

- `engine/Shaders/scene.frag` - soft wrapped light with violet shade, and the hand-painted stone, brick, tile, paving, grass and leaves
- `engine/Shaders/post.frag` - soft shading in corners and the final colours; there are no outlines
- `src/Game/Undergrowth.cs` - grass clumps, ferns, flowers and toadstools near the camera
- `src/Game/Figure.cs` - the cartoon proportions are the constants `Big`, `Paw`, `Boot`, `Shoulder`, `Waist` and `Forearm`

Updates come from the `windows` folder on `main`.

## Run
Windows: run `ColleyGate.exe`. Needs a graphics driver with OpenGL 4.5. If it fails to start, see `%LOCALAPPDATA%\ColleyGate\crash.log`.

From source (.NET 10 SDK):

    dotnet run -c Release
    dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist/win-x64

The Windows build is in [`windows`](windows): download the whole folder (or the repository zip) and run `ColleyGate.exe`. Keep the `content` folder beside it.

Controls are listed on the start screen (Esc brings it back). F3 shows the frame rate and debug information.

**Speed.** "Hold 100 fps" in the menu lowers edge smoothing first, then resolution, when the graphics card can't keep up, and puts them back when it can. `Benchmark.cmd` times eight fixed views and writes `benchmark.txt`. A building's rooms are only built and drawn once one of its doors opens.

## Going inside

Walk up to any door and press E. Every building in the map can be entered, and every room in it reached. Interiors are generated from the real footprint the first time a door is opened: rooms, stairs and furniture to suit the type of building, with the windows you see from the street looking out on the same street. The same building always comes out the same. Space climbs garden fences.

- `src/Game/Shells.cs` - records each door and window as the outside is built, and adds a door where a building has none that can be used
- `src/Game/Interior.cs` - rooms, stairs, collision, and the check that everything can be reached
- `src/Game/Furnish.cs` - furniture and geometry; `src/Game/Dressing.cs` - pictures, radiators, rugs, cupboards, beams and the fittings particular trades need; `src/Game/InsideView.cs` - drawing, and cutting the outside open
- `src/Game/InteriorTest.cs` - generates every building and walks a player through doors

Playing together, doors are shared: one that somebody opens is open for everyone.

The camera follows over your shoulder indoors, keeps out of walls and furniture, and moves to your own eyes when a room is too tight. V switches between the two.

## Controller

Any Xbox-style controller works through XInput on Windows, menus included. Plug it in whenever you like; the prompts change to match whatever you touched last, and the game pauses if the controller is unplugged. Stick speed, rumble and inverted look are in the menu. For a PlayStation or other controller, start the game through Steam, which makes it look like an Xbox one.

| | On foot | In a car |
|---|---|---|
| Left stick | Walk, all the way to run | Steer |
| Right stick | Look | Look |
| RT / LT | Hit or fire / aim or block | Accelerate / brake and reverse |
| A | Jump, or dodge while blocking | Drift |
| B | Close a list | Boost |
| X | Doors, cars, people, boards | Get out, start a race |
| Y | Change view | Change view |
| LB / RB | Previous / next weapon | Horn / drift |
| D-pad | Up: answer. Left: lights. Right: taxi light. Hold down: give up a job | The same |
| Right stick click | | Back to the road |
| Back / Start | Full map / menu | The same |
| D-pad up, with nobody ringing | Bag | The same |

In menus: D-pad or left stick to move, A to choose, B to go back, X for upgrades at a phone box. When a name is asked for, up and down change the letter and right adds one.

## Driving, racing and trouble

- **Drifting:** at speed, steer and tap Space. Steer into the slide to tighten it, ease off to widen it, hold the other way to flick into the next bend, and let go to straighten up. Slides fill the boost bar (Shift).
- **Jobs:** twenty-two of them, told as two stories: the Gnome King, then Slick Homes, who want to flatten the high street. Whoever has the next one stands in a pink ring (pink dot on the map): press E to talk. Fetching, collecting, following, chasing, racing, fighting, holding out, carrying things that spill and shaking off the police. If one goes wrong, E tries again. Three need a particular car. After the last, they come round again for half the money. The people are made up.
- **Golden gnomes:** thirty hidden round town, with a prize for finding them all. The full map (M) keeps count.
- **Making a living:** two ways, and you can switch between them. The full map (M) numbers every place and lists what it costs. All of it is off when playing together.
  - **Business:** walk up to a For Sale board and press E. Nine shops, three warehouses and five homes, all in real buildings with made-up names. A shop takes money while it has stock: fetch it from the Cash and Carry, or pay double to have it delivered. Expand it, or hire people to run it. A warehouse keeps every shop you own stocked; a van carries four loads, a bus six. Press N when a shop rings to say it has been robbed, and stop the van to get the money back. Live in a home (sleep until morning, change clothes, wake there after a knock) or let it out for rent.
  - **Police:** sign up at the Cradley Nick board. You get a uniform and a patrol car, and calls come over the radio: N takes one. Pull cars over by ramming them or boxing them in, and get out to grab people on foot. Points bring promotion through six ranks, with better pay and a faster car. Cause trouble and you are sent home.
  - **The Grubbs:** a made-up family who already run seven of the places you want (purple boards, purple on the map).
    - **Taking a place:** buy them out, wreck their van or start on the lads outside to loosen their grip, then turf them out and have it cheap. Trading well next door wears them down too.
    - **What they do back:** bricks through windows, price wars, stolen vans, "insurance", and moving in when a shop's hold runs out.
    - **As a police officer:** calls about them build evidence. Three gets a warrant for one place.
    - **Big Nev:** once only Overend Depot is left, or you are a Chief Inspector with five evidence, go and finish it.
  - **Staff:** shopkeepers bank the takings, security sees trouble off and drivers fill warehouses. New faces every morning. Read what it says about them: some are robbing you. Do not pay them for ten hours and they walk.
  - **Shopfronts:** pick the colour, the name and an awning. The window shows what is really in stock.
  - **Dodgy gear:** 70% more takings, until the police notice. You cannot sell it and be in the police.
- **Street furniture:** lamp posts, signs, signals, bus stops, walls and fences break if hit at over 30 mph, and are put back once you are well away. Buildings, trees and phone boxes don't.
- **Cars and bikes:** seventeen of them, ordered from the red phone boxes (blue dots on the map): press E at one, pick with left and right, paint with up and down, Enter to choose. The first, a little white 80s-style hot hatch, is free, thirteen are bought, and one is the prize for winning every race. Your car is brought round to the kerb. Blow it up and it has to be paid for before you can have it again. Cars, paint and damage bills are saved. You can still jump into any parked or slow-moving car you see, but you don't get to keep it.
- **Upgrades:** at a phone box, press Tab on a car you own. Engine, tyres, armour and boost, three stages each, dearer on dearer cars. They show on the car, survive a wreck and are saved. Everyone drives standard cars when playing together.
- **Cash:** race prizes, crates, bins and cones to smash, wrecked cars, and money lying about.
- **Racing:** eight people stand by their cars round town. Drive up to one and press E to take them on. The road is cleared of traffic until it is over, and R puts you back on the route. Each race has three grades, and there is a street league that goes on for as long as you do.
- **Helicopters:** stand on a helipad and press E. There are ring courses to fly, and some side jobs can be done from the air.
- **Things to find:** forty made-up landmarks in five sets, six of them lookouts that show you what is nearby. Food heals you, and torn maps lead to buried treasure. Three small tasks a day, worth more the longer you keep them up.
- **Side stories:** Elsie, Dev, Marge, Pip and Big Len, four chapters each. Finishing one pays you every day after, and all five lead into the same ending. After that they keep finding you odd jobs.
- **Map, bag and progress:** M opens the map (drag, zoom, filter, and click to set a route). I opens the bag. *Progress* on the start and pause menus counts everything.
- **Fighting:** everyone winds up before they hit, with a "!" over their head. Hold right click to block, block at the last moment to parry and leave them open, and press Space while blocking to dodge. Three punches in a row floor somebody. Lads are ordinary, lads with bats reach further, big ones shrug off light punches and hit through a block, and some hang back and throw bottles. *Fights* in the menu sets how hard they are.
- **Side work:**
  - **Taxi:** J in any car turns the light on. Quick fares tip, and tips grow with every fare in a row.
  - **The Pit:** ten rounds of bare-knuckle fighting (orange dot on the map), paid by the round.
  - **Speed cameras:** twelve. Cash for setting each off at 45 and again at 60, and your best is kept.
  - **Slick Homes boards:** forty to knock down, with a prize for the lot.
  - **Call-outs:** people ring with small jobs. N takes one.
  - **Takeaway deliveries:** press E at a takeaway. Quicker is better paid.
  - **Time trials and drift runs:** blue and green dots. Bronze, silver and gold, with your best run as a ghost to chase. The names on the boards are made up: there is no online table.
  - **Demolition derby:** last one moving wins, on the estate. It gets harder each time you win.
  - **Pub games:** darts, pool and three arcade cabinets, indoors at the pubs and the arcade.
- **Achievements:** fifty-two, listed in the menu.
- **You:** face, hair, build and clothes, picked at the start and changed at a mirror at home, a clothes shop or a barber.
- **Mates:** Gaz, Priya, Jez and Norm (green dots). Do each two favours and they come along, ride with you and fight beside you. G, or the horn on foot, whistles for one.
- **Home:** buy furniture, carry it, turn it and put it where you like. A cabinet shows your trophies, and a garage keeps every car you own at home.
- **Heists:** three, planned at the purple dot, all against people who had it coming. Pick a crew, go quiet or loud, crack the safe and get away.
- **Car theft ring:** Sparky wants particular cars from particular streets, undamaged. Bring them to the yard.
- **Styling:** spoilers, wheels, decals, horns and underglow at a phone box.
- **Bikes:** a moped and a motorbike. Lean back for a wheelie, and don't hit anything.
- **Radio and voices:** B changes station: music, adverts, and news about what you have been up to. People shout, in made-up speech with subtitles. Everything is synthesised by the game.
- **Detective work:** as a police officer, take a case from the board by the station, search the scene, question people and arrest the right one.
- **Chases:** the longer they last the more turns up: roadblocks, stingers and a helicopter with a searchlight.
- **The town:** regulars go to work, the pub and home, and remember how you treated them. There are market days, a bonfire, a carnival, snow and power cuts.
- **Photo mode:** P, or the pause menu. Move the camera, zoom, tilt, and pick from six looks. Pictures go in your Pictures folder.
- **Weapons:** fists, a pistol that never runs out, and a shotgun and SMG that use ammunition found around town. They don't work indoors or near schools.
- **Police:** trouble fills the ring round the minimap. When it is full they come after you. Stay out of sight to empty it; stop near them and you are nicked and fined.
- Nobody dies. People who are hit get up again.

- `src/Game/Vehicle.cs` - driving and drifting; `src/Game/Roads.cs` - route finding and computer drivers
- `src/Game/Race.cs`, `src/Game/Police.cs`, `src/Game/Weapons.cs` - the rules; `src/Game/Action.cs` - effects and HUD
- `src/Game/Missions.cs`, `src/Game/MissionView.cs` - jobs and conversations; `src/Game/MissionTest.cs` plays them all
- `src/Game/Garage.cs`, `src/Game/GarageView.cs` - phone boxes and the cars you own; `src/Game/ComicCars.cs`, `src/Game/FineCars.cs` - how cars look
- `src/Game/Folk.cs` - the people, sculpted in code: bodies, clothes, hair, faces; `src/Game/Figure.cs` - how they move and what they wear
- `src/Game/Empire.cs` - property and trade; `src/Game/Beat.cs` - police work; `src/Game/PlaceView.cs` - their boards and pages; `src/Game/EmpireTest.cs` plays them
- `src/Game/Turf.cs` - the Grubbs; `src/Game/Staff.cs` - staff, dodgy gear and the books; `src/Game/Fronts.cs` - shopfronts that change; `src/Game/TurfTest.cs` plays them
- `src/Game/Combat.cs` - fighting on foot; `src/Game/Extras.cs`, `src/Game/ExtrasView.cs` - side work and achievements; `src/Game/ExtrasTest.cs` plays them
- `src/Game/Fixtures.cs` - street furniture that breaks
- `src/Game/RaceHosts.cs`, `Choppers.cs`, `Finds.cs`, `Tales.cs` - the race people, helicopters, landmarks and treasure, side stories; `src/Game/TalesTest.cs` plays the stories
- `src/Game/Pages.cs` - the map, the bag and the progress page
- `src/Game/ToonCars.cs` - bends every car into its cartoon proportions
- `src/Game/Feature.cs` - what every add-on activity is built on; `src/Game/Actors.cs`, `src/Game/Board.cs` - the people, cars and lists they use; `src/Game/MoreTest.cs` plays each of them
- `src/Game/Looks.cs`, `Scenes.cs`, `Mates.cs`, `Homes.cs`, `Heists.cs`, `Trials.cs`, `Bikes.cs`, `Bodywork.cs`, `Pursuit.cs`, `Detective.cs`, `Routines.cs`, `Events.cs`, `PubGames.cs`, `Chatter.cs`, `Wireless.cs`, `Photo.cs` - one each
- `src/Game/ActionTest.cs` - plays all of it without a screen

## Starting out

Press anything on the title, then *Start*, or *Continue* once you have a save. *Saved games* has three slots; an empty one starts a new game and keeps this one. *New game* starts this slot again: it asks first, keeps your options and achievements, and leaves the old save as `settings.before-new-game.json` in `%LOCALAPPDATA%\ColleyGate`. Each save is written whole before it replaces the last, and the one before is kept beside it. Esc or Start pauses; *Main menu* there saves and goes back to the title. `src/Game/FrontEnd.cs` has all of it, and `engine/Song.cs` plays the title tune from written notes.

The story opens with a short playable part: off the 243, into Nan's house for her letter, out in her car, and a first scrap with the Grubbs. It teaches walking, doors, drifting, boost and blocking as you go. **Esc > Skip the opening** goes straight to the first job. Saves from before v0.22 carry on as they were.

## Updates

The Windows game looks for a newer version when it starts, fetches only the files that changed, checks each against its SHA-256 and puts them in when you quit (or at once, with *Restart and update* on the Updates page of the main menu, which also shows progress, checks again and says what went wrong if it couldn't). Anything in `content/` that you have edited, added or deleted is left alone. *Auto update* on that page turns it off. `ColleyGate.exe --update` does it without opening the game.

Updates come from the `windows` folder on `main`. To send one out: raise `<Version>` in `ColleyGate.csproj`, publish, run `python tools/package.py <published folder> windows`, then commit and push. The checks prove a file arrived intact, not who wrote it, so anyone who can push to `main` can update everybody's game.

## Steam

Not on Steam yet. What is ready, and what it needs:
- **Achievements:** put Valve's `steam_api64.dll` (from the Steamworks SDK, 1.61 or later) beside the exe and the game reports them. `ColleyGate.exe --achievements` lists the names to enter on Steam's site. Tried only against a stand-in, not the real library.
- **Cloud saves:** no code needed. In Steamworks, turn on Auto-Cloud for `%LOCALAPPDATA%\ColleyGate`, files `*.json`.
- **Updates:** the game's own updater switches itself off when that library is there, because Steam does it.

## Bostin Engine

The engine is its own library in `engine/` and knows nothing about Colley Gate. A game implements `IStage` (ground height and how to draw itself) and gets the rest.

- `engine/Renderer.cs`, `engine/Shaders` - comic cel renderer: flat bright colour in two tones, pen lines and swelling brush-pen contours, ink hatching in the shade, 3 shadow cascades
- `engine/Gltf.cs` - reads glTF 2.0 (`.glb`, or `.gltf` with its files beside it): meshes, transforms, normals, vertex and base colours, PNG/JPEG base textures. Not animation, bones, lines, strips or Draco/meshopt compression
- `engine/Clay.cs` - sculpting with shapes that melt together, turned into smooth meshes; `engine/Skin.cs` - meshes that bend with a skeleton
- `engine/Scene.cs` - the content folder (`content/world.json` and `content/models`), placed entities, collision outlines
- `engine/Updater.cs` - fetches, checks and swaps in new versions
- `engine/Pad.cs` - controllers through XInput: dead zones, held-button repeat, rumble
- `engine/Net.cs` - UDP: connection handshake, ordered reliable messages, newest-wins updates
- `editor/` - the Bostin Editor
- `src/Game` - the game: map, vehicles, traffic, pedestrians, multiplayer session (`Online.cs`), HUD

### Editor

Run `Bostin Editor.cmd` in the Windows build, or `dotnet run -c Release --project ColleyGate.csproj -- --editor`.

1. Drop a `.glb` on the window or press Import model. In Blender: File > Export > glTF 2.0.
2. Click the ground to place it. Shift places several; Q and E turn it.
3. Set scale, style, tint and collision on the left, and exact position on the right.
4. Save. A running game updates itself. Exporting a model again over its file in `content/models` updates the editor too.

Right mouse + WASD flies, wheel changes speed. Collision is a box or a circle around the whole model, so an arch or doorway is solid.

### Modules and scripts

The game is a list of modules: traffic, police, races, jobs and so on each run on their own, in order. If one goes wrong it is switched off and says why, and the rest carry on. **F4** shows them all, how long each takes, and switches them on and off.

A script is a module in a plain `.cs` file in `content/scripts`. Save it and the game compiles and swaps it while you play, with no rebuild. A mistake is shown with its line number, and the last version that worked stays in.

1. Copy `_Template.cs` to a new name without the underscore, and change the class name.
2. Edit it in any text editor. For suggestions as you type, open the `content/scripts` folder in VS Code or Visual Studio with the .NET 10 SDK installed.
3. Save.

`StuntJumps.cs` is a working example, and `_BigBall.cs` starts working once its underscore is removed. Scripts can listen for crashes, drifts, races, jobs, arrests and places changing hands (`TurfChanged`); add cars and people; draw shapes, labels and imported models; read keys; put text on screen; and keep numbers between games. `src/Game/Scripting.cs` lists everything. To replace a built-in part, switch it off with `Host.Switch(Host.Find("Police")!, false)` and do its work in the script.

A script is a full program with the same access to your computer as the game, so only use ones you trust. Scripts are off while playing together, unless they say `Online => true`.

### Playing together

One player picks Host a game; the others pick Join a game and type the host's address. Everyone needs the same version and the same `content` folder. On one network, use the host's local address and allow the game through Windows Firewall. Over the internet, the host forwards UDP port 27750. Up to 16 players. Everyone sees everyone else as they have dressed.

**G** (or the horn on foot) opens *Play together*, for any player:
- **Race** any of the eight courses against each other.
- **Police chase:** one runs, everybody else is the police. Two and a half minutes to get away, or be boxed in.
- **Jobs from the story:** seven of them, done as a team. More people means more to collect and a tougher van to stop, and everybody is paid.

The rest of the game (traffic, pedestrians, property, guns, heists and so on) is for one player and is off while playing together. Traffic between players is not encrypted. The host limits how fast others can move, but this is not full cheat protection.

- `assets` – baked map, embedded in the exe
- `tools` – the bake: `fetch_map.py` (download), `bake_map.py`, `bake_font.py`

OpenTK supplies only the OpenGL/GLFW bindings, StbImageSharp reads pictures inside models, and Microsoft's Roslyn compiles scripts.

## Test
    dotnet run -c Release -- --selftest
    dotnet run -c Release -- --selftest --inside     # or --walk, --reach, --engine, --town, --action, --empire, --race, --jobs, --pad, --more, --scripts for one part
    dotnet run -c Release -- --shot out.png --car --hour 21 --weather 2 --sim 5 --throttle 0.6
    dotnet run -c Release -- --shot out.png --scene drift --sim 1.1   # or race, chase, shoot, boom, police, nicked, phone, booth, lineup, faces, leap, tumble, talk, giver, job, gnome, smash, place, cop, mine, front, grubb, page, ending

## What is real and what is not
Roads, street names, building footprints, most building heights, terrain (4 m grid from the 2 m LIDAR survey), tree positions and heights, woods, streams, the railway, bus stops, post boxes, crossings and shop positions come from open data. The names of shops, pubs, schools and churches are all made up. Facades, roofs, colours, gardens, fences, parked cars, lamp posts and everything indoors are generated. Two pubs with the shops joined to them and the boarded-up row at the Colley Lane corner are modelled from photographs (`src/Game/Landmarks.cs`); the parts no photograph shows are guessed. A shopfront's real colours and layout go in `tools/shops.json`. To change a made-up name, edit `MADE_UP` in `tools/bake_map.py` and bake again.

## Data credits
- Map data © OpenStreetMap contributors, ODbL, via Overture Maps Foundation (also Microsoft building footprints, ODbL, and Overture places)
- Terrain Tiles on AWS (Mapzen/Tilezen and their sources)
- Ground heights: Environment Agency LIDAR 2 m terrain model, © Environment Agency copyright and/or database right, Open Government Licence v3.0 (via Terrain Tiles)
- Trees and woodland: High Resolution Canopy Height Maps by WRI and Meta, CC BY 4.0
- Modelled by eye from photographs on Geograph (CC BY-SA 2.0): a pub and a shopfront from [6140144](https://www.geograph.org.uk/photo/6140144) and [1537822](https://www.geograph.org.uk/photo/1537822); a second pub from [1537821](https://www.geograph.org.uk/photo/1537821) and [6140136](https://www.geograph.org.uk/photo/6140136); the row at the Colley Lane corner from [7415088](https://www.geograph.org.uk/photo/7415088). No photographs are included in the game.
- Fonts: Inter, and Bangers by The Bangers Project Authors for the comic lettering (`licences/Bangers-OFL.txt`), both SIL Open Font License

## Licence
The code is under the [MIT licence](LICENSE). The baked data in `assets` is not: it keeps the licences of its sources, listed above.
