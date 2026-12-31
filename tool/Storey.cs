using System.Drawing;

/// <summary>One floor inside the buildings, found from what Outrider felt for in the game. Masks are in cells, from the top left.</summary>
sealed class Storey
{
    const byte Free = 1, Low = 2, Tall = 3, Door = 4, Sure = 6; // Sure: a wall in any case, see photos of the Labyrinth.
    /// <summary>Outrider looks this far around every place where bots can stand.</summary>
    const float Around = 14;
    public readonly Grid G; public readonly float Cell;
    /// <summary>Rooms that somebody can get into, with the walls between them.</summary>
    public readonly bool[] Rooms;
    public readonly bool[] Walls, Doors; public readonly List<(bool[] Mask, bool High)> Furniture = [];
    /// <summary>Parts of stairs and ramps, with the way up.</summary>
    public readonly List<(int Cell, float X, float Y)> Steps = [];

    /// <param name="heights">Metres above the floor of what lies in each cell, cut just above the heads; below -15 if nothing.</param>
    /// <param name="building">Cells of buildings; a bench under a tree is no room.</param>
    /// <param name="under">Below the ground floor, where rooms may lie under the street.</param>
    /// <param name="roofed">Cells with a building over them.</param>
    public Storey(byte[] felt, float[] heights, bool[] roofed, bool[] building, bool under, Grid grid, float cell)
    {
        (G, Cell) = (grid, cell);
        float[] known = G.Inside(G.Mask(i => felt[i] != 0));
        bool[] level = G.Mask(i => heights[i] is > -1.4f and < 2.3f);
        // A room counts if somebody can stand in it, not if it only lies behind the wall of such a place.
        bool[] open = G.Mask(i => felt[i] is Free or Low or Door && level[i]);
        var inside = new bool[G.N];
        foreach (List<int> part in G.Parts(open)) if (part.Count * cell * cell > 2 && part.Any(i => known[i] >= (Around - 1.2f) / cell)) foreach (int i in part) inside[i] = roofed[i];
        float[] near = G.Inside(G.Mask(i => !inside[i]));
        bool[] joined = G.Mask(i => inside[i] || near[i] <= 1.5f || felt[i] is Tall or Sure && near[i] <= 3.5f);
        Rooms = G.Smooth(G.Mask(i => joined[i] && roofed[i]), 1, (int)(9 / cell / cell), (int)(5 / cell / cell));
        foreach (List<int> part in G.Parts(G.Mask(i => Rooms[i]))) if (part.Count(i => building[i]) < part.Count * .4f && (!under || part.Count * cell * cell < 150)) foreach (int i in part) Rooms[i] = false;

        float[] around = G.Inside(G.Mask(i => !Rooms[i]));
        bool[] tall = G.Mask(i => felt[i] is Tall or Sure && around[i] <= 2.5f);
        Walls = new bool[G.N];
        var high = new bool[G.N]; float[] edge = G.Inside(Rooms);
        foreach (List<int> part in G.Parts(G.Mask(i => tall[i]))) { bool wall = Extent(part) * cell > 3.6f; if (part.Count < 3) continue; bool sure = part.Any(i => felt[i] == Sure);
            // Shelves, counters and cars stand free in a room; a wall reaches its edge or a door.
            if (wall && Extent(part) * cell < 30 && part.Count(i => edge[i] <= 3.5f || Near(i)) < Math.Max(3, part.Count * .04f)) wall = false;
            wall |= sure;
            if (!wall && part.Count * cell * cell < .7f) continue;
            foreach (int i in part) (wall ? Walls : high)[i] = true;
        }
        bool Near(int i) { for (int dy = -3; dy <= 3; dy++) for (int dx = -3; dx <= 3; dx++) { int q = i + dy * G.W + dx; if (q >= 0 && q < G.N && felt[q] == Door) return true; } return false; }
        // Where the ground lies a little higher than the floor, everything seems to be low.
        float[] much = G.Blur(G.Numbers(i => felt[i] == Low ? 1 : 0), (int)(4 / cell));
        bool[] low = G.Mask(i => felt[i] == Low && Rooms[i] && much[i] < .55f);
        foreach (List<int> part in G.Parts(low)) if (part.Count * cell * cell < 1.1f) foreach (int i in part) low[i] = false;
        Furniture.Add((low, false)); Furniture.Add((high, true));
        Doors = G.Mask(i => felt[i] == Door && around[i] <= 2.5f);

        int s = (int)MathF.Round(.6f / cell);
        var way = new (float X, float Y)[G.N];
        bool[] sloped = G.Mask(i =>
        {
            int x = i % G.W, y = i / G.W; if (x < 2 * s || y < 2 * s || x >= G.W - 2 * s || y >= G.H - 2 * s || !roofed[i] || felt[i] == 0 || heights[i] < -4) return false;
            float dx = Rise(i, s), dy = Rise(i, s * G.W); float steep = MathF.Sqrt(dx * dx + dy * dy); way[i] = (dx, dy);
            return steep is > .3f and < 1.1f && (Math.Abs(dx) < .15f || Math.Abs(dy) < .15f || steep > .4f);
        });
        // Even rise over 2.4 m in one direction, not the edge of a table.
        float Rise(int i, int d)
        {
            Span<float> h = [heights[i - 2 * d], heights[i - d], heights[i], heights[i + d], heights[i + 2 * d]]; float all = h[4] - h[0], one = all / 4;
            if (Math.Abs(one) < .05f) return 0;
            for (int k = 1; k < 5; k++) if (Math.Abs(h[k] - h[k - 1] - one) > Math.Abs(one) * .7f + .08f) return 0;
            return all / 2.4f;
        }
        foreach (List<int> part in G.Parts(sloped)) if (part.Count * cell * cell > 2.5f) foreach (int i in part) Steps.Add((i, way[i].X, way[i].Y));
    }

    int Extent(List<int> part) => Math.Max(part.Max(i => i % G.W) - part.Min(i => i % G.W), part.Max(i => i / G.W) - part.Min(i => i / G.W)) + 1;
}
