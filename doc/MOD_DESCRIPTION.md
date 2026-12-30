# Forge page

## Form

| Field | Value |
|---|---|
| Name | Paper Maps |
| Mod GUID | `com.deadwolf.papermaps` |
| Teaser | A worn, hand-drawn paper map for your raids. Press M and it slides in. Shows your exits and tasks, lets you draw on it, and at night you read it by torchlight. |
| Category | Maps, or the closest one on the Forge |
| Source code | https://github.com/Niharkanta1/SPT.PaperMaps |
| License | MIT |
| Version | 0.3.4 |
| SPT version | `~5.0.0` |
| Fika | Made for it: squad members see each other's marks. Not tested with two players in a raid yet |
| Dependencies | None |

## Description

Paste everything below this line.

---

# Paper Maps

Press **M** and an old paper map slides in from the right. Tap **M** twice and it fills the screen. You keep walking while you read it.

Every map was drawn for this mod from measurements of the game: buildings, fences, roads, trees, containers and the floors inside.

**This is an early version (0.x).** Please report what looks wrong.

## Features

**A map that has been through a lot**
- Each map has its own folds, coffee rings, dirt, burns, torn edges and scribbled notes
- Old photos of landmarks are taped to the empty corners
- The sheet changes to the floor you are on

**Reads well at night**
- In the dark you hold a torch to the paper: a warm spot of light on your place, or at the mouse on the large map
- Choose a red torch or plain moonlight instead, or turn night colours off

**What it shows**
- Your place and direction
- Your exits in this raid: green is open, orange needs something, grey is closed
- The places of your accepted tasks
- Minefields and sniper zones in red pencil, and ways to other maps
- Close up: doors that your keys open, switches of exits, mounted guns and tripwires

Each of these can be switched off, down to a bare map without your own place on it.

**Draw on it**
- Lines in several colours, and markers for danger, loot, a meeting place or a place to watch
- Keep them for this raid only, or for ever
- With Fika, your squad sees what you draw

## Maps

Customs, Factory, Ground Zero, Icebreaker, Interchange, The Lab, Lighthouse, Reserve, Shoreline, Streets of Tarkov, Terminal and Woods. Labyrinth is missing.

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

- The upper floors of the resort on Shoreline are incomplete
- A few rocks are drawn as small houses
- The night light and sharing marks between players have had little testing

## Reporting a problem

Send me `BepInEx\LogOutput.log`, a screenshot, and the name of the map.

## Privacy

Nothing is sent over the internet. Shared marks go only through your own SPT server.
