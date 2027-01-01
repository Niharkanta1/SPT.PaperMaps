/// <summary>What one photo folder says about itself; written by Outrider.</summary>
/// <param name="North">Set by <see cref="global::North"/>: everything here is turned, so that this direction is at the top.</param>
record Photos(string Map, float MinX, float MinZ, float Width, float Height, List<Photo> Images, float HeightsFrom, float HeightStep, int HeightsWide, int HeightsHigh, float HeightCell, int WallsWide, int WallsHigh, float WallCell, List<float[]>? Stacks = null, float StackCell = 0, int North = 0);
record Photo(string File, float? Floor, string? Heights, string? Walls);

/// <summary>What to write on the map; one file per map in the folder "maps".</summary>
/// <param name="Street">The photo of the level that people walk on. What it lacks compared with the outside is a building.</param>
/// <param name="Ground">The photo of the ground floor, if its heights are right. What is higher outside is a building.</param>
/// <param name="Higher">The photo of a floor that is the ground in parts of the map where the ground lies higher.</param>
/// <param name="Hills">The ground is anything but flat, so it is worked out from the heights alone.</param>
/// <param name="Lakes">A place in every lake, river or sea whose water the scan did not find, as x and z.</param>
/// (Rivers, read by Water: lists of places along a river, each x, z, height of the surface and the most metres to each side.)
/// <param name="KeepColours">Orange is paint here, not autumn.</param>
/// <param name="Wear">What happened to the paper, see Years.</param>
/// <param name="Folds">How it was folded: cross, letter, half, pocket, dogear or crumpled.</param>
/// <param name="Scribbles">Lines written into the margins; crossed out between ~.</param>
/// <param name="Pictures">Landmarks for old photos, the best first. How many are used depends on the room there is.</param>
/// <param name="North">Where the compass of the game has its north, clockwise from +Z: 0, 90, 180 or 270.</param>
/// <param name="Markers">More places in red ink, like the exits; the name may be empty.</param>
record Sheet(string Title, string Street, float Grid, List<Place>? Exits, List<Note>? Notes, List<Place>? Markers, List<Path1>? Paths, string? Ground = null, string? Higher = null, bool Hills = false, float[][]? Lakes = null, bool KeepColours = false, List<string>? Wear = null, string Folds = "cross", List<string>? Scribbles = null, List<Shot>? Pictures = null, int North = 0);

/// <param name="Icon">circle, cross, eye, shield, stairs, door, car, flare, two, crate, barrier, question, star or skull.</param>
record Place(string Name, float X, float Z, string? Icon);
/// <param name="Name">The name of a place, which also stands on the plain sheet for Outrider.</param>
record Note(string Text, float X, float Z, float Turn, float[]? Arrow, bool Name = false);

/// <param name="Kind">road, rail or track.</param>
/// <param name="Width">Metres.</param>
record Path1(string Kind, float Width, float[][] Points);

/// <summary>A car, container or hut. Middle in pixels, size in metres, turned in radians.</summary>
record Thing(float X, float Y, float Turn, float Long, float Wide, System.Drawing.Color Colour);

/// <summary>An old photo of a landmark, taken from the air.</summary>
/// <param name="X">Share of the width of the map, from the left.</param>
/// <param name="Y">Share of the height, from the top.</param>
/// <param name="Reach">Metres to each side that it shows.</param>
/// <param name="From">Direction the camera looks, in degrees; 0 is the top of the sheet.</param>
record Shot(string Text, float X, float Y, float Reach = 60, float From = 30);
