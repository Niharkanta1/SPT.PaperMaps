# Paper Maps

A paper map for SPT 5.0 raids by DeadW0Lf (`DeadW0Lf-PaperMaps`). It slides in from the right when you press **M**; tap **M** twice and it
fills the screen. The mouse wheel or Page Up and Page Down zoom. Keys, width, height and the rest can be changed in the settings (F12).

## The goal

A map that feels like a thing in the raid, not like a menu. You pull it out, it is worn, somebody has written on it, and at night you need a torch.
It still has to be useful, so it

- shows the ground as it is in the game, because it is drawn from measurements
- stays uncluttered: big names first, details only when you zoom in
- gives away nothing you did not ask for: enemies, bosses and scavs are off by default
- speaks the language of your game

## Maps

| Map | Levels | Named places | Area in metres | Good to know |
|---|---:|---:|---|---|
| Customs | 12 | 23 | 1,121 x 841 |  |
| Factory | 4 | 9 | 244 x 244 | Day and night |
| Ground Zero | 12 | 8 | 410 x 546 | With the underground garage |
| Icebreaker | 5 | 9 | 198 x 264 |  |
| Interchange | 5 | 31 | 914 x 914 |  |
| The Lab | 3 | 35 | 380 x 380 |  |
| Labyrinth | 1 | 11 | 126 x 126 | Some thin walls are missing |
| Lighthouse | 12 | 17 | 1,248 x 1,665 |  |
| Reserve | 12 | 16 | 677 x 677 | With the bunkers |
| Shoreline | 12 | 18 | 1,602 x 1,201 | The upper floors of the resort are incomplete |
| Streets of Tarkov | 12 | 44 | 685 x 685 |  |
| Terminal | 1 | 10 | 942 x 942 | Closed in SPT by default. `openTerminal` in the server settings of Outrider unlocks it |
| Woods | 5 | 18 | 1,397 x 1,397 |  |

A map keeps at most 12 levels, at the heights that fit most of its buildings.

## What it does

- **Place names**: buildings, streets, shops and landmarks, on the floor where they are. Smaller ones appear when you zoom in, and none covers
  another. They lie in `labels/<map>.json` and can be edited: `x` and `z` in metres of the game, `size` 1 (always shown) to 3 (only close).
- **Languages**: names and texts follow the language of the game (all 20 of it). The translations lie in `languages/<language>.json`, English on the left;
  correct them there. Brand names and the handwriting on the sheets stay English. `Language` in the settings (F12) keeps the map English.
- **Exits and tasks**: your exits of this raid and the places of your accepted tasks are drawn on the map. Open exits and tasks outside the shown part
  stand at its edge, with an arrow and the distance (`Point to exits and tasks` in the settings).
- **Kills and airdrops**: a skull for each of your own kills, a parachute for airdrops. Other bodies (smaller) can be switched on.
- **BTR and armored train**: where the BTR drives, which way, and when it drives on; its stops when the map is close. The armored train has a sign at its stop
  with the time until it comes, then where it is and when it leaves (`Show BTR and armored train`).
- **People**: with Fika, the other players with last name and direction (point at one for the whole name). Enemies (PMCs), bosses (with guards, cultists, raiders, rogues, Black Division) and scavs can be shown live too, but are off by default.
  Colours are those of Outrider 3D Replay, also for bodies: you and other players green, USEC blue, BEAR red, scavs yellow, bosses and guards violet,
  cultists turquoise, raiders, rogues and Black Division pink.
  Somebody more than 3 m above or below you is drawn faintly.
- **Shots**: a thin line in the color of the shooter, from the gun to the first wall, gone after two seconds. Only your shots and those of
  people whom the map shows (`Show shots`), and only while the map is open.
- **Dangerous ground**: red pencil, hatched both ways where mines lie and one way where snipers shoot. Ways to other maps are blue arrows.
- **Only when the map is close**: locked doors that a key you carry opens, switches of exits, mounted guns and mines on wires. Point at a sign to
  read what it is. Each kind can be switched off in the settings (F12).
- **Drawing**: on the full map you draw lines and set markers with the mouse (cross, danger, loot, meeting place, watch), for this raid only
  or kept forever. Kept ones lie in `BepInEx/PaperMaps/marks/<map>.json`.
- **Squads (Fika)**: everybody in the raid who has the mod sees the marks of the others. They go through the SPT server, so its part of the
  mod must be installed there; without it you still have your own marks.

## How the maps are made

Everything comes from measurements inside the game, not from other maps, mods or websites:

1. **Scan.** Outrider, in a build with its developer options, scans a map (Ctrl+F11). It takes photos from straight above, outside and level by
   level, and measures heights, walls, doors and water with the game's own collision.
2. **Understand.** The drawing tool finds buildings from heights, and roads, trees, cars, fences and containers from the photos. Roads, exits and
   notes are set by hand in `maps/<map>.json`.
3. **Draw.** It draws these as ink lines and watercolor on paper, one sheet per level. The line wobbles like a hand would.
4. **Age.** Each map gets its own folds, coffee rings, burns, dirt, torn edges and scribbled notes. The old photos of landmarks are cut from the scan of that map.
5. **Name.** Places were looked up on community maps and set by hand. Nothing was copied from those maps. Names and texts were
   then translated; native speakers have not checked them yet.
6. **Share.** `draw-maps.ps1` puts finished sheets into this mod, `share-maps.ps1` puts models and pictures into Outrider 3D Replay.

So the maps look hand-drawn, but a program draws them. Icons are drawn in code too. The places on the maps belong to Escape from Tarkov and its
makers; the licence covers this mod's own code and drawings.

## Layout

- `src/PaperMaps.Plugin`: the mod, with its sheets in `maps`. `src/PaperMaps.Server`: passes marks between players. `src/PaperMaps.Tests`: tests. `deploy.ps1 -Install` copies both parts.
- `tool`: draws the sheets from scans of the game. Run it from this folder. The rest of this page is about it.
- `PaperMaps <map> straighten` corrects photos from Outrider before 0.33.0, whose ground is up to 7 m out of place. Do it first, once per scan.
- Water comes from the scan (`water.heights.gz`); ponds under unmeasured ground fill the basin that the photo shows. `"dry": true` in `maps/<map>.json` says that a map has none.
- `PaperMaps <map> scan` makes the realistic pictures of Outrider 3D Replay in `output/scan`, and the paper sheets of this mod in `output/paper`.

# The drawing tool

Turns photos of a map taken from above into a worn, hand-drawn paper map. A tool of its own; the mods only get its results.

    dotnet run --project tool -c Release -- interchange

- `photos/<map>`: copy of `BepInEx\Outrider\maps\<map>`, made in the game with Outrider (Ctrl+F11).
- `maps/<map>.json`: title, exits, notes in blue ink, and the photo of the street level.
- `output/<map>.png`: the sheet with its torn edge (transparent outside). `.jpg` is smaller and has a dark background.
- `output/<map>.json`: which part of the world the whole sheet covers, border included. Up is the top of the photos that were used.

An optional second argument is the longest side of the map in pixels (3000).

## For the replay

    dotnet run --project tool -c Release -- interchange 2400 plain

makes `output/outrider/<map>` in the axes of the game, without title, exits, compass and scale, which the mod draws itself or does not need.
`share-maps.ps1` copies finished maps to Outrider 3D Replay. This tool itself stays separate.

## North

The axes of the game do not follow its compass. On most maps north is -Z, on Factory and the Labyrinth it is +X, and in the Lab -X. `"north"` in
`maps/<map>.json` holds the direction in degrees clockwise from +Z, as the game has it in `LevelSettings._northDirection` of each map.

    .\draw-maps.ps1 interchange

turns the measurements (`PaperMaps <map> north`, into `output/north`), draws all sheets of the map from them with north at the top, and puts them
into the mod. `map.json` of the mod then counts metres to the right and up on the sheet; `MapSheets.OnSheet` converts places of the game.
Photos, heights, `labels` and `maps` stay in places of the game.

## Own markers

Add them to `markers` in `maps/<map>.json`, in metres of the game world, and run the tool again:

    "markers": [ { "name": "stash", "x": 120, "z": -40, "icon": "crate" }, { "name": "", "x": 60, "z": 10, "icon": "cross" } ]

Icons: circle, cross, eye, shield, stairs, door, car, flare, two, crate, barrier, question, star, skull.
Notes in blue ink go to `notes`; `"arrow": [x, z]` draws an arrow to a place.
Roads, railways and tracks are listed in `paths`, with their width in metres. They also remove false buildings on their way.

## How it sees things

Trees, roads, cars and other objects come from colors, buildings from heights. Maps photographed before Outrider 0.31.1 have no
heights; there buildings are guessed from two older photos in `photos/<map>/before`, and some are wrong.

## Floors

`dotnet run --project tool -c Release -- sandbox 3000 floor23` draws one floor with its rooms, walls (black), doors (orange), furniture and stairs
(red lines). With `plain` as well, the sheet goes to `output/outrider/<map>`, from where it is copied on. `"ground"` in `maps/<map>.json` names the photo of the ground floor.

With `plain`, `output/model/<map>` also gets what the project `Outrider3dReplay` needs: rooms, walls, furniture, stairs and trees. Its
script `get-map.ps1` does all of this.

## The measured data: keep it

`photos/<map>/` (not in the repository, because of its size) holds what Outrider measured in the game (Ctrl+F11). It is the source for these maps and for later work, such as the
separate map mod or a raid review in 3D. Do not delete it, and do not replace it with photos from before 0.31.1.

| File | Content |
|---|---|
| `map.json` | Area in metres (`minX`, `minZ`, `width`, `height`), floors, sizes of the files below |
| `outside.jpg`, `floorNN.jpg` | Photos from above; NN is the height of the floor. Up is +Z, right is +X |
| `outside.heights.gz`, `floorNN.heights.gz` | gzip of 16-bit numbers, little end first, from the top left, `heightsWide` x `heightsHigh`, a cell is `heightCell` metres. 0 = nothing measured, else height = `heightsFrom` + (number - 1) x `heightStep`. Floors are cut 2.1 m above the floor |
| `floorNN.walls.gz` | gzip of one byte per cell, from the top left, `wallsWide` x `wallsHigh`, a cell is `wallCell` metres. 0 not looked at, 1 free, 2 low (0.5 m), 3 wall (1.4 m), 4 door |

## Release

`build-release.bat` builds both parts and makes `dist/PaperMaps-<version>.zip`.

## Licence

[MIT](LICENSE)
