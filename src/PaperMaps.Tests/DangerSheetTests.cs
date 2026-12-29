using PaperMaps;
using Xunit;

namespace PaperMaps.Tests;

public class DangerSheetTests
{
    private static DangerArea Square(DangerKind kind, float x, float z, float size) =>
        new(kind, DangerArea.Around([(x, z), (x + size, z + size), (x + size, z), (x, z + size), (x + size / 2, z + size / 2)]));

    private static int Alpha(DangerSheet sheet, float x, float z) => sheet.Pixels[((int)(z * sheet.High / 100) * sheet.Wide + (int)(x * sheet.Wide / 100)) * 4 + 3];

    [Fact]
    public void An_outline_has_only_the_outer_corners() => Assert.Equal(8, Square(DangerKind.Mines, 1, 1, 5).Outline.Length);

    [Fact]
    public void A_flat_box_has_no_outline() => Assert.Empty(DangerArea.Around([(1, 1), (1, 1), (4, 4), (2, 2)]));

    [Fact]
    public void Ground_is_marked_where_it_is_dangerous_and_nowhere_else()
    {
        DangerSheet sheet = DangerSheet.Draw([Square(DangerKind.Mines, 10, 60, 20)], 0, 0, 100, 100, 400);
        Assert.Equal((400, 400), (sheet.Wide, sheet.High));
        Assert.True(Alpha(sheet, 20, 70) > 0);
        Assert.Equal(0, Alpha(sheet, 20, 40));
        Assert.Equal(0, Alpha(sheet, 35, 70));
        DangerSign sign = Assert.Single(sheet.Signs);
        Assert.InRange(sign.X, 17, 23);
        Assert.InRange(sign.Z, 67, 73);
    }

    [Fact]
    public void Areas_that_touch_share_a_sign_and_mines_win()
    {
        DangerSheet sheet = DangerSheet.Draw([Square(DangerKind.Snipers, 0, 0, 30), Square(DangerKind.Snipers, 20, 0, 30), Square(DangerKind.Mines, 60, 60, 30), Square(DangerKind.Snipers, 60, 60, 30)], 0, 0, 100, 100, 400);
        Assert.Equal([DangerKind.Mines, DangerKind.Snipers], sheet.Signs.Select(sign => sign.Kind).Order());
    }

    [Fact]
    public void Areas_beyond_the_sheet_do_no_harm()
    {
        Assert.Empty(DangerSheet.Draw([Square(DangerKind.Mines, 500, 500, 20), new(DangerKind.Mines, [])], 0, 0, 100, 50, 400).Signs);
        Assert.Single(DangerSheet.Draw([Square(DangerKind.Mines, -50, -50, 90)], 0, 0, 100, 100, 400).Signs);
    }

    [Fact]
    public void Mines_in_a_row_become_one_sign()
    {
        List<(float X, float Z, int Count)> groups = DangerSheet.Groups([(0, 0), (20, 0), (40, 0), (200, 0)], 30);
        Assert.Equal([1, 3], groups.Select(group => group.Count).Order());
        Assert.Equal(20, groups.Single(group => group.Count == 3).X, 3);
    }
}
