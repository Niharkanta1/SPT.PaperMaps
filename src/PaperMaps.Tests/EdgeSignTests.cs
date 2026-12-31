using Xunit;

namespace PaperMaps.Tests;

public class EdgeSignTests
{
    [Theory]
    [InlineData(0, 0, 1000, 0, 100, 0)]
    [InlineData(0, 0, 0, -500, 0, -200)]
    [InlineData(0, 0, 400, 400, 100, 100)]
    [InlineData(50, 0, 150, 100, 100, 50)]
    [InlineData(900, 0, -400, 0, -100, 0)]
    public void The_sign_stands_where_the_way_leaves_the_map(float fromX, float fromY, float toX, float toY, float x, float y)
    {
        (float X, float Y) at = EdgeSigns.Cross((fromX, fromY), (toX, toY), 100, 200);
        Assert.Equal(x, at.X, 2);
        Assert.Equal(y, at.Y, 2);
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(-100, 200)]
    [InlineData(0, 200)]
    [InlineData(-100, -30)]
    [InlineData(20, -200)]
    public void Signs_in_one_direction_stand_beside_each_other_on_the_edge(float x, float y)
    {
        (float X, float Y)?[] placed = EdgeSigns.Arrange([(x, y), (x, y), (x, y), (x, y)], 100, 200, 40);
        Assert.Equal((x, y), placed[0]);
        for (int i = 0; i < placed.Length; i++)
        {
            (float X, float Y) one = placed[i]!.Value;
            Assert.True(Math.Abs(Math.Abs(one.X) - 100) < .01f && Math.Abs(one.Y) <= 200.01f || Math.Abs(Math.Abs(one.Y) - 200) < .01f && Math.Abs(one.X) <= 100.01f, $"{one} is not on the edge");
            for (int j = 0; j < i; j++)
            {
                (float X, float Y) other = placed[j]!.Value;
                Assert.True(MathF.Sqrt(MathF.Pow(one.X - other.X, 2) + MathF.Pow(one.Y - other.Y, 2)) >= 37.9f);
            }
        }
    }

    [Fact]
    public void A_small_map_leaves_out_what_has_no_room() =>
        Assert.Contains(EdgeSigns.Arrange([.. Enumerable.Repeat((20f, 0f), 12)], 20, 20, 40), spot => spot is null);

    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(-10, 0, 90)]
    [InlineData(10, 0, -90)]
    public void The_arrow_points_at_the_place(float x, float y, float turn) => Assert.Equal(turn, EdgeSigns.Turn((0, 0), (x, y)), 2);

    [Theory]
    [InlineData(43, 45)]
    [InlineData(347, 350)]
    public void Distances_are_round(float metres, int shown) => Assert.Equal(shown, EdgeSigns.Rounded(metres));
}
