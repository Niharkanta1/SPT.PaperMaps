# Paper Maps

A paper map for SPT 5.0 raids by DeadW0Lf (`DeadW0Lf-PaperMaps`). It slides in from the right when you press **M**; tap **M** twice and it
fills the screen. The mouse wheel or Page Up and Page Down zoom. Keys, width, height and the rest can be changed in the settings (F12).
Maps: Customs, Factory, Ground Zero, Icebreaker, Interchange, the Lab, Labyrinth, Lighthouse, Reserve, Shoreline, Streets, Terminal and Woods, with their floors. On the paper map of Labyrinth some thin walls are missing.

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
- **Shots**: a thin line in the colour of the shooter, from the gun to the first wall, gone after two seconds. Only your shots and those of
  people whom the map shows (`Show shots`), and only while the map is open.
- **Dangerous ground**: red pencil, hatched both ways where mines lie and one way where snipers shoot. Ways to other maps are blue arrows.
- **Only when the map is close**: locked doors that a key you carry opens, switches of exits, mounted guns and mines on wires. Point at a sign to
  read what it is. Each kind can be switched off in the settings (F12).
- **Drawing**: on the full map you draw lines and set markers with the mouse (cross, danger, loot, meeting place, watch), for this raid only
  or kept for ever. Kept ones lie in `BepInEx/PaperMaps/marks/<map>.json`.
- **Squads (Fika)**: everybody in the raid who has the mod sees the marks of the others. They go through the SPT server, so its part of the
  mod must be installed there; without it you still have your own marks.

- `src/PaperMaps.Plugin`: the mod, with its sheets in `maps`. `src/PaperMaps.Server`: passes marks between players. `src/PaperMaps.Tests`: tests. `deploy.ps1 -Install` copies both parts.
- `tool`: draws the sheets from scans of the game. Run it from this folder. The rest of this page is about it.
- `PaperMaps <map> straighten` corrects photos from Outrider before 0.33.0, whose ground is up to 7 m out of place. Do it first, once per scan.
- Water comes from the scan (`water.heights.gz`); ponds under unmeasured ground fill the basin that the photo shows. `"dry": true` in `maps/<map>.json` says that a map has none.
- `PaperMaps <map> scan` makes the realistic pictures of Outrider 3D Replay in `output/scan`, and small paper sheets in `output/paper`.

# The drawing tool


Turns photos of a map taken from above into a worn, hand-drawn paper map. A tool of its own, not part of any mod.

    dotnet run --project tool -c Release -- interchange

- `photos/<map>`: copy of `BepInEx\Outrider\maps\<map>`, made in the game with Outrider (Ctrl+F11).
- `maps/<map>.json`: title, exits, notes in blue ink, and the photo of the street level.
- `output/<map>.png`: the sheet with its torn edge (transparent outside). `.jpg` is smaller and has a dark background.
- `output/<map>.json`: which part of the world the whole sheet covers, border included. Up is +Z, right is +X.

An optional second argument is the longest side of the map in pixels (3000).

## For the replay

    dotnet run --project tool -c Release -- interchange 2400 plain

makes `output/outrider/<map>`, without title, exits, compass and scale, which the replay page draws itself or does not need.
`share-maps.ps1` copies finished maps to Outrider 3D Replay. This tool itself stays separate.

## Own markers

Add them to `markers` in `maps/<map>.json`, in metres of the game world, and run the tool again:

    "markers": [ { "name": "stash", "x": 120, "z": -40, "icon": "crate" }, { "name": "", "x": 60, "z": 10, "icon": "cross" } ]

Icons: circle, cross, eye, shield, stairs, door, car, flare, two, crate, barrier, question, star, skull.
Notes in blue ink go to `notes`; `"arrow": [x, z]` draws an arrow to a place.
Roads, railways and tracks are listed in `paths`, with their width in metres. They also remove false buildings on their way.

## How it sees things

Trees, roads, cars and other objects come from colours, buildings from heights. Maps photographed before Outrider 0.31.1 have no
heights; there buildings are guessed from two older photos in `photos/<map>/before`, and some are wrong.

## Floors

`dotnet run --project tool -c Release -- sandbox 3000 floor23` draws one floor with its rooms, walls (black), doors (orange), furniture and stairs
(red lines). With `plain` as well, the sheet goes to `output/outrider/<map>`, from where it is copied on. `"ground"` in `maps/<map>.json` names the photo of the ground floor.

With `plain`, `output/model/<map>` also gets what the project `3DRaidReplay` needs: rooms, walls, furniture, stairs and trees. Its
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

## Decided (2026-12-29)

The maps are good enough for Outrider as they are. Markers belong to a separate map mod, planned later: landmarks, dead bodies,
boss spawns, rare key spawns and other important places. Not every crate. No marker key in Outrider.

## Release

`build-release.bat` builds both parts and makes `dist/PaperMaps-<version>.zip`.

## Licence

[MIT](LICENSE)
