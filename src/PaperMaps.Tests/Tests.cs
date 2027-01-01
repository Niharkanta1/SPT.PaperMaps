using PaperMaps;
using Xunit;

namespace PaperMaps.Tests;

public class MapStateTests
{
    [Fact]
    public void One_tap_opens_and_closes()
    {
        var state = new MapState();
        state.Tap(1);
        Assert.Equal(MapSize.Side, state.Size);
        state.Tap(5);
        Assert.Equal(MapSize.Closed, state.Size);
    }

    [Theory]
    [InlineData(0, MapSize.Full)]
    [InlineData(1, MapSize.Full)]
    [InlineData(2, MapSize.Side)]
    public void Two_taps_change_the_size_from_every_state(int before, MapSize after)
    {
        var state = new MapState();
        if (before > 0)
        {
            state.Tap(1);
        }

        if (before > 1)
        {
            state.Tap(1.2f);
        }

        state.Tap(10);
        state.Tap(10.2f);
        Assert.Equal(after, state.Size);
        state.Tap(10.4f);
        Assert.Equal(MapSize.Closed, state.Size);
    }
}

public class MapSheetsTests
{
    private static readonly MapSheets Map = new("a", -100, -200, 400, 600, [new("outside.jpg"), new("floor14.jpg", 14), new("floor17.jpg", 17.4f)]);

    [Theory]
    [InlineData("Sandbox_high", "sandbox")]
    [InlineData("factory4_day", "factory4")]
    [InlineData("Interchange", "interchange")]
    public void Variants_share_sheets(string map, string folder) => Assert.Equal(folder, MapSheets.FolderOf(map));

    [Theory]
    [InlineData(15, true, 1)]
    [InlineData(16.5, true, 1)]
    [InlineData(16.7, true, 2)]
    [InlineData(16.5, false, 0)]
    [InlineData(40, true, 0)]
    public void The_sheet_fits_the_floor(float height, bool roof, int sheet) => Assert.Equal(sheet, Map.Best(0, 0, height, roof));

    [Theory]
    [InlineData(-3.9f, 1)]
    [InlineData(0.1f, 2)]
    [InlineData(2.25f, 2)] // On rubble and boxes, measured in a raid.
    [InlineData(2.78f, 2)]
    [InlineData(4.6f, 3)]
    [InlineData(6.02f, 3)]
    [InlineData(7.5f, 4)]
    public void Boxes_on_Factory_do_not_change_the_floor(float height, int sheet) =>
        Assert.Equal(sheet, new MapSheets("factory4", 0, 0, 9, 9, [new("outside.jpg"), new("a", -2.65f), new("b", 0.15f), new("c", 3.75f), new("d", 7.45f)]).Best(0, 0, height, true));

    [Theory]
    [InlineData(1, 0.1f, 1)]
    [InlineData(1, 1.6f, 1)]
    [InlineData(1, 3.1f, 3)]
    [InlineData(1, 6, 5)]
    [InlineData(301, 1.2f, 2)]
    [InlineData(301, 3, 2)] // The same height is a crate in this building and the next floor in the other one.
    [InlineData(301, 4.5f, 4)]
    [InlineData(900, 1.3f, 2)]
    [InlineData(900, 30, 0)]
    public void Each_building_has_its_own_floors(float x, float height, int sheet) =>
        Assert.Equal(sheet, new MapSheets("bigmap", 0, 0, 9, 9, [new("outside.jpg"), new("a", 0), new("b", 1.2f), new("c", 3), new("d", 4.5f), new("e", 6)], [[0, 0, 0, 3, 6], [50, 0, 1.2f, 4.5f]], 6).Best(x, 1, height, true));

    [Fact]
    public void The_window_stays_on_the_sheet()
    {
        Assert.Equal(new MapWindow(50, 50, 100, 200), Map.Around(50, 50, 0.5f, 200));
        Assert.Equal(new MapWindow(-50, 300, 100, 200), Map.Around(-900, 900, 0.5f, 200));
        Assert.Equal(new MapWindow(100, 100, 400, 600), Map.Around(0, 0, 2, Map.Whole(2)));
        Assert.Equal(800, Map.Whole(0.5f));
    }

    /// <summary>These are the real sizes of the map that switched itself off in a raid.</summary>
    [Fact]
    public void The_whole_sheet_can_be_shown_on_any_map_and_screen()
    {
        foreach (MapSheets map in new[] { Map with { MinX = -149.06375f, MinZ = -178.88374f, Width = 455.2775f, Height = 591.85754f }, Map with { MinX = -372.9f, MinZ = -609.2f, Width = 1015.123f, Height = 1015.123f } })
        {
            for (float ratio = 0.3f; ratio < 3; ratio += 0.0137f)
            {
                MapWindow window = map.Around(134.7f, 10, ratio, map.Whole(ratio));
                Assert.Equal(map.MinX + map.Width / 2, window.X, 0.01f);
                Assert.Equal(map.MinZ + map.Height / 2, window.Z, 0.01f);
            }
        }
    }

    [Theory]
    [InlineData(0, 10, 20)]
    [InlineData(90, -20, 10)]
    [InlineData(180, -10, -20)]
    [InlineData(270, 20, -10)]
    public void North_is_at_the_top(int north, float right, float up)
    {
        MapSheets map = Map with { North = north };
        Assert.Equal((right, up), map.OnSheet(10, 20));
        Assert.Equal((10, 20), map.InWorld(right, up));

        // Ten steps to the north of the game go straight up, and somebody who looks there has an arrow that points up.
        float yaw = north * MathF.PI / 180;
        (float x, float z) = map.OnSheet(10 + 10 * MathF.Sin(yaw), 20 + 10 * MathF.Cos(yaw));
        Assert.Equal(right, x, 0.001f);
        Assert.Equal(up + 10, z, 0.001f);
        Assert.Equal(0, map.Heading(north));
    }

    [Theory]
    [InlineData(180, 0, 0)]
    [InlineData(180, 90, 90)]
    [InlineData(180, 67, 67)]
    [InlineData(180, -30, -30)]
    [InlineData(90, 0, 90)]
    [InlineData(90, 90, 0)]
    [InlineData(270, 30, -60)]
    public void Names_of_streets_follow_the_street_and_can_be_read(int north, float turn, float expected) =>
        Assert.Equal(expected, (Map with { North = north }).OnSheet(new PlaceName("Street", 0, 0, Turn: turn, Street: true)).Turn);

    [Fact]
    public void Other_names_stay_level() => Assert.Equal(new PlaceName("Silos", -4, 3), (Map with { North = 90 }).OnSheet(new PlaceName("Silos", 3, 4)));

    [Theory]
    [InlineData("bigmap", 180)]
    [InlineData("factory4", 90)]
    [InlineData("labyrinth", 90)]
    [InlineData("laboratory", 270)]
    public void The_maps_follow_the_compass_of_the_game(string map, int north) =>
        Assert.Equal(north, MapSheets.Load(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "PaperMaps.Plugin", "maps", map)))!.North);

    [Fact]
    public void Maps_that_come_with_the_mod_are_complete()
    {
        string maps = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "PaperMaps.Plugin", "maps"));
        string[] folders = Directory.GetDirectories(maps);
        Assert.NotEmpty(folders);
        foreach (string folder in folders)
        {
            MapSheets sheets = MapSheets.Load(folder)!;
            Assert.All(sheets.Images, sheet => Assert.True(File.Exists(Path.Combine(folder, sheet.File))));
            Assert.Contains(sheets.Images, sheet => sheet.Floor is null);
        }
    }
}

public class MarkTests
{
    private static Mark Cross(string id, float x = 1, float z = 2) => new() { Id = id, Kind = (int)MarkKind.Cross, Points = [x, z] };

    [Fact]
    public void A_drawn_line_keeps_its_corners_and_loses_the_rest()
    {
        var points = new List<float>();
        for (int i = 0; i <= 50; i++)
        {
            points.AddRange([i, 0]);
        }

        for (int i = 1; i <= 50; i++)
        {
            points.AddRange([50, i]);
        }

        Assert.Equal([0, 0, 50, 0, 50, 50], Pen.Simplify(points, 0.5f));
    }

    [Fact]
    public void A_very_long_scribble_still_fits()
    {
        var random = new Random(1);
        float[] line = Pen.Simplify([.. Enumerable.Range(0, 8000).Select(_ => random.NextSingle() * 500)], 0.1f);
        Assert.InRange(line.Length, 4, Mark.MostPoints * 2);
        Assert.True(new Mark { Id = "a", Points = line }.IsValid);
    }

    [Fact]
    public void The_nearest_mark_is_erased_and_the_last_one_undone()
    {
        var book = new MarkBook();
        Assert.True(book.Add(MarkKind.Line, 0, [0, 0, 100, 0], false));
        Assert.True(book.Add(MarkKind.Loot, 1, [50, 30], true));
        Assert.True(book.Add(MarkKind.Danger, 1, [90, 90], false));
        Assert.Equal(1, book.KeptVersion);
        Assert.False(book.Erase(50, 15, 5));
        Assert.True(book.Erase(50, 3, 5));
        Assert.Equal([(int)MarkKind.Loot, (int)MarkKind.Danger], book.Own.Select(mark => mark.Kind));
        book.Undo();
        Assert.Equal((int)MarkKind.Loot, Assert.Single(book.Own).Kind);
        book.Undo();
        book.Undo();
        Assert.Empty(book.Own);
        Assert.Equal(2, book.KeptVersion);
    }

    [Fact]
    public void Only_kept_marks_come_back()
    {
        var book = new MarkBook();
        book.Add(MarkKind.Meet, 2, [5, 6], true);
        book.Add(MarkKind.Cross, 0, [1, 1], false);
        var next = new MarkBook();
        next.Load(book.Save());
        Mark mark = Assert.Single(next.Own);
        Assert.Equal(((int)MarkKind.Meet, 2, true), (mark.Kind, mark.Colour, mark.Kept));
        next.Undo();
        Assert.Single(next.Own);
    }

    [Theory]
    [InlineData("""[null,{"id":"a","kind":9,"points":[1,2]},{"id":"b","kind":1,"points":[1]},{"id":"c","kind":0,"points":[1,2]},{"id":"d","kind":1,"colour":7,"points":[1,2]},{"id":null,"kind":1,"points":[1,2]},{"id":"e","kind":1,"points":null}]""")]
    public void Broken_marks_are_left_out(string file)
    {
        var book = new MarkBook();
        book.Load(file);
        Assert.Empty(book.Own);
    }

    [Fact]
    public void A_squad_shares_its_marks()
    {
        DateTime now = new(2026, 12, 29);
        var boards = new Boards(() => now);
        ShareAnswer first = boards.Ask("a", new ShareQuestion { Raid = "x", Name = "Ann", Marks = [Cross("1")] });
        Assert.False(first.SendAgain);
        Assert.Empty(first.Marks!);

        ShareAnswer second = boards.Ask("b", new ShareQuestion { Raid = "x", Name = "Bo" });
        Assert.True(second.SendAgain);
        Assert.Equal("Ann", Assert.Single(second.Marks!).By);
        Assert.Empty(boards.Ask("b", new ShareQuestion { Raid = "other", Name = "Bo", Marks = [] }).Marks!);

        boards.Ask("b", new ShareQuestion { Raid = "x", Name = "Bo", Marks = [Cross("2"), Cross("3")] });
        ShareAnswer news = boards.Ask("a", new ShareQuestion { Raid = "x", Version = first.Version });
        Assert.Equal(["2", "3"], news.Marks!.Select(mark => mark.Id));
        Assert.Null(boards.Ask("a", new ShareQuestion { Raid = "x", Version = news.Version }).Marks);

        // Erasing means sending the shorter list.
        boards.Ask("b", new ShareQuestion { Raid = "x", Name = "Bo", Marks = [Cross("3")] });
        Assert.Single(boards.Ask("a", new ShareQuestion { Raid = "x", Version = news.Version }).Marks!);

        now += TimeSpan.FromMinutes(20);
        ShareAnswer later = boards.Ask("a", new ShareQuestion { Raid = "x", Version = news.Version });
        Assert.True(later.SendAgain);
        Assert.Empty(later.Marks!);
    }

    [Fact]
    public void The_server_checks_what_it_gets()
    {
        var boards = new Boards(() => DateTime.UnixEpoch);
        Assert.Equal(0, boards.Ask("a", new ShareQuestion()).Version);
        boards.Ask("a", new ShareQuestion { Raid = "x", Name = new string('n', 500), Marks = [.. Enumerable.Range(0, 999).Select(i => Cross("m" + i)), new Mark { Id = "bad", Kind = 1, Points = [float.NaN, 1] }] });
        List<Mark> marks = boards.Ask("b", new ShareQuestion { Raid = "x" }).Marks!;
        Assert.Equal(MarkBook.Most, marks.Count);
        Assert.All(marks, mark => Assert.Equal(40, mark.By!.Length));
    }
}

public class NightTests
{
    [Fact]
    public void A_torch_lights_the_middle_and_leaves_the_rest_dark()
    {
        Assert.Equal(0, Beam.Shade(0), 0.001f);
        Assert.InRange(Beam.Shade(.5f), 0, .2f);
        Assert.InRange(Beam.Shade(1), .5f, .85f);
        Assert.InRange(Beam.Shade(2), .94f, .98f);
    }

    [Fact]
    public void The_rim_of_the_beam_is_dark_all_around()
    {
        const int size = 64;
        byte[] picture = Beam.Picture(size);
        var rim = Enumerable.Range(0, size).SelectMany(k => new[] { k, (size - 1) * size + k, k * size, k * size + size - 1 }).Select(i => picture[i * 4 + 3]).ToHashSet();
        Assert.Single(rim);
        Assert.InRange(rim.First(), 240, 250);
        Assert.True(picture[(size / 2 * size + size / 2) * 4 + 3] < 4);
    }

    [Theory]
    [InlineData("bigmap", 13, 0)]
    [InlineData("bigmap", 21, 0)]
    [InlineData("bigmap", 21.5f, 0.5f)]
    [InlineData("Woods", 23, 1)]
    [InlineData("Woods", 0, 1)]
    [InlineData("Woods", 3, 1)]
    [InlineData("Woods", 5.5f, 0.5f)]
    [InlineData("Woods", 7, 0)]
    [InlineData("factory4_day", 2, 0)]
    [InlineData("factory4_night", 14, 1)]
    [InlineData("laboratory", 2, 0)]
    public void The_map_is_dark_at_night(string map, float hour, float dark) => Assert.Equal(dark, Night.Of(map, hour), 0.001f);
}

public class PlaceNameTests
{
    [Fact]
    public void A_name_of_a_floor_shows_on_that_floor_and_outside_only_when_wanted()
    {
        var shop = new PlaceName("Kiba", 0, 0, Floor: 27.1f);
        Assert.True(shop.IsOn(27.09f));
        Assert.False(shop.IsOn(36.6f));
        Assert.False(shop.IsOn(null));
        Assert.True((shop with { Roof = true }).IsOn(null));
        Assert.True(new PlaceName("Sawmill", 0, 0).IsOn(null));
        Assert.True(new PlaceName("Sawmill", 0, 0).IsOn(3));
    }

    [Fact]
    public void Smaller_names_come_when_the_map_is_closer()
    {
        PlaceName[] names = [new("A", 0, 0, 1), new("B", 500, 0, 2), new("C", 1000, 0, 3)];
        (float, float)[] rooms = [(60, 20), (60, 20), (60, 20)];
        Assert.Equal([true, false, false], PlaceNames.Choose(names, rooms, 1.5f));
        Assert.Equal([true, true, false], PlaceNames.Choose(names, rooms, 0.8f));
        Assert.Equal([true, true, true], PlaceNames.Choose(names, rooms, 0.3f));
    }

    [Fact]
    public void A_name_that_would_cover_a_larger_one_waits_until_there_is_room()
    {
        PlaceName[] names = [new("Resort", 0, 0, 1), new("Wing", 0, 20, 2), new("Street", 60, 0, 2, Turn: 90)];
        (float, float)[] rooms = [(80, 20), (80, 20), (80, 20)];
        Assert.Equal([true, false, true], PlaceNames.Choose(names, rooms, 0.9f));
        Assert.Equal([true, true, true], PlaceNames.Choose(names, rooms, 0.4f));
    }

    [Fact]
    public void Every_file_of_names_can_be_read_and_lies_on_its_map()
    {
        string root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "labels")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        foreach (string file in Directory.GetFiles(Path.Combine(root, "labels"), "*.json"))
        {
            MapSheets sheets = MapSheets.Load(Path.Combine(root, "src", "PaperMaps.Plugin", "maps", Path.GetFileNameWithoutExtension(file)))!;
            List<PlaceName> names = [.. PlaceNames.Load(file).Select(sheets.OnSheet)];
            Assert.NotEmpty(names);
            Assert.All(names, name =>
            {
                Assert.InRange(name.X, sheets.MinX, sheets.MinX + sheets.Width);
                Assert.InRange(name.Z, sheets.MinZ, sheets.MinZ + sheets.Height);
                Assert.InRange(name.Size, 1, 3);
                Assert.True(sheets.Images.Exists(sheet => name.IsOn(sheet.Floor)), $"{name.Name} in {file} is on no sheet");
            });
        }
    }
}
