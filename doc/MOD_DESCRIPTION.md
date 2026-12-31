# Forge page

## Form

| Field | Value |
|---|---|
| Name | Paper Maps |
| Mod GUID | `com.deadwolf.papermaps` |
| Teaser | A worn paper map in a hand-drawn style for your raids. Press M and it slides in. Shows your exits and tasks, lets you draw on it, and at night you read it by torchlight. |
| Category | Maps, or the closest one on the Forge |
| Source code | https://github.com/Niharkanta1/SPT.PaperMaps |
| License | MIT |
| Version | 1.0.0 |
| SPT version | `~5.0.0` |
| Fika | Made for it: squad members see each other's marks. Not tested with two players in a raid yet |
| Dependencies | None |

## Description

Paste everything below this line.

---

# Paper Maps

Press **M** and an old paper map slides in from the right. Tap **M** twice and it fills the screen. You keep walking while you read it.

Every map was drawn for this mod from measurements of the game: buildings, fences, roads, trees, containers and the floors inside.

**This is the first full release.** Please report what looks wrong.

## Features

**A map that has been through a lot**
- Each map has its own folds, coffee rings, dirt, burns, torn edges and scribbled notes
- Old photos of landmarks are taped to the empty corners
- The sheet changes to the floor you are on

**Reads well at night**
- In the dark you hold a torch to the paper: a warm spot of light on your place, or at the mouse on the large map
- Choose a red torch or plain moonlight instead, or turn night colours off

**What it shows**
- Names of buildings, streets, shops and landmarks. Smaller ones appear when you zoom in
- Your place and direction
- Your exits in this raid: green is open, orange needs something, grey is closed
- The places of your accepted tasks
- Which way to go: open exits and tasks outside the shown part stand at the edge of the map, with an arrow and the distance
- The BTR, live, with its stops, and the armored train: when it arrives, where it stands and when it leaves
- Your kills and airdrops, and with Fika your teammates with name and direction
- Off by default, for those who want it: PMCs, bosses with guards and other elites, scavs and other bodies
- Who shoots where: thin lines for your shots and those of everybody whom the map shows
- The same colours as in Outrider 3D Replay: players green, USEC blue, BEAR red, scavs yellow, bosses and guards violet, cultists turquoise, raiders and rogues pink
- Minefields and sniper zones in red pencil, and ways to other maps
- Close up: doors that your keys open, switches of exits, mounted guns and tripwires

Each of these can be switched off, down to a bare map without your own place on it.

**Speaks your language**
- Place names and texts follow the language of your game, in all 20 languages
- Prefer English? Set `Language` to English in the settings

**Draw on it**
- Lines in several colours, and markers for danger, loot, a meeting place or a place to watch
- Keep them for this raid only, or for ever
- With Fika, your squad sees what you draw

## Maps

All 13 maps, with a sheet for the outside and one for each level:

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

## How the maps were made

Every map was measured inside the game: photos from above, heights, walls, doors and water. A drawing program written for this mod turns that into ink lines, colours, trees and fences, then ages the paper with folds, stains and torn edges. The old photos on the sheets are made from the same scans. No map comes from another mod or website.

## Requirements

- SPT 5.0
- No other mods. Fika is optional

## Installation

1. Close the game and the server.
2. Extract the archive into your SPT folder. Two folders are added:
   - `BepInEx\plugins\PaperMaps`
   - `SPT_Runtime\user\mods\PaperMaps`
3. Start the server, then the game.

The server part only passes marks between squad members. Without it the map still works, and you keep your own marks. With Fika, everybody who wants the map installs the client part.

**To remove it,** delete those two folders. Marks you kept are in `BepInEx\PaperMaps\marks`.

## Keys and settings

| Key | Action |
|---|---|
| M | Open or close the map |
| M, twice | Fill the screen |
| Page Up, Page Down | Zoom |
| Mouse wheel | Zoom on the full map |
| Right mouse button | Move the full map |
| Left mouse button | Draw, place or erase on the full map |

Press **F12** and open **DeadW0Lf-PaperMaps** for keys, size, night light and what the map shows.

## Known limits

- A few rocks are drawn as small houses
- Translations were not checked by native speakers yet. You can correct them in `BepInEx\plugins\PaperMaps\languages`; please send me your corrections
- Handwritten notes on the maps, brand names and the settings menu (F12) stay English
- The night light and sharing marks between players have had little testing

## How to report a bug

Do this **before you start the game again**, because the next start replaces the log. Send:

- a screenshot of the map
- `BepInEx\LogOutput.log`

**Please also write:**

- the name of the map, and the floor if it matters
- what is wrong, and what you expected
- for a wrong place, name or building: where it is on the sheet, such as "C4", or what stands next to it
- for a wrong translation: your language, the wrong text and the right one
- for shared marks: who is the Fika host, and who has the mod
- your other mods, above all other map mods

**Before you post a log:** with Fika it can contain your public IP address, and it may show your Windows user name. Search for both and remove them.

Post it on [GitHub](https://github.com/Niharkanta1/SPT.PaperMaps/issues), one report per problem, or in the comments on this page.

## Privacy

Nothing is sent over the internet. Shared marks go only through your own SPT server.
