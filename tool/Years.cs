using System.Drawing;

/// <summary>
/// What years in a backpack did to the sheet: folds, dirt, coffee, water, fire. Every map has a history of its own, given as "wear" in
/// its file, and all floors of a map share it, because they are the same piece of paper.
/// </summary>
sealed class Years
{
    readonly int w, h; readonly float s, size; readonly Random random; readonly Grid p;
    readonly byte[] stain, dirt, blood, char0, peel, tape;
    readonly float[] rough, rag, blot, cloud, fine;
    readonly List<(float X, float Y, float R)> holes = [], lost = []; readonly List<(PointF From, PointF To, float Wide)> tears = [];
    /// <summary>A fold runs through X, Y along Cos, Sin; it reaches from Start to End and may be weak.</summary>
    readonly List<(float X, float Y, float Cos, float Sin, float Start, float End, float Strong)> folds = []; float crumpled = .55f;

    Years(int wide, int high, string name)
    {
        (w, h, size) = (wide, high, Math.Max(wide, high)); s = size / 3000f; p = new Grid(w, h);
        uint seed = 2166136261; foreach (char c in name) seed = (seed ^ c) * 16777619; random = new Random((int)(seed & 0x7fffffff));
        int R(float r) => Math.Max(1, (int)(r * s));
        fine = p.Noise(random, 1); rough = p.Noise(random, R(5)); rag = p.Noise(random, R(22)); blot = p.Noise(random, R(45)); cloud = p.Noise(random, R(130));
        stain = new byte[w * h]; dirt = new byte[w * h]; blood = new byte[w * h]; char0 = new byte[w * h]; peel = new byte[w * h]; tape = new byte[w * h];
    }

    /// <param name="a">The drawn sheet as blue, green, red, alpha; it is changed.</param>
    /// <param name="wear">coffee, spill, tide, burn, hole, tape, boot, mud, blood, clip, peel; one word may stand there twice.</param>
    public static void Pass(byte[] a, int w, int h, string name, string folds, IEnumerable<string> wear)
    {
        var y = new Years(w, h, name); y.FoldUp(folds);
        for (int k = 0; k < 3; k++) y.Tear(.02f + .02f * y.One());
        for (int k = 0; k < 4; k++) y.Thumb();
        for (int k = 0; k < 14; k++) y.Drop(y.stain, y.One() * w, y.One() * h, (3 + y.One() * 9) * y.s, .22f, 0, 1);
        y.Pins(); y.Rubbed();
        foreach (string what in wear)
            switch (what)
            {
                case "coffee": y.Cup(); break;
                case "spill": y.Spill(); break;
                case "tide": y.Tide(); break;
                case "burn": y.Burn(); break;
                case "hole": y.Hole(); break;
                case "tape": y.Tear(.07f, true); break;
                case "boot": y.Boot(); break;
                case "mud": y.Mud(); break;
                case "blood": y.Blood(); break;
                case "clip": y.Clip(); break;
                case "peel": y.Peel(y.Side(.05f, .2f), .02f); break;
                default: throw new ArgumentException($"There is no wear called {what}.");
            }
        y.Finish(a);
    }

    float One() => random.NextSingle();
    float Off(float most) => (One() * 2 - 1) * most;
    static float Dist(float x, float y) => MathF.Sqrt(x * x + y * y);
    static float Soft(float v) { v = Math.Clamp(v, 0, 1); return v * v * (3 - 2 * v); }

    /// <summary>A place near one of the sides, where marks hide little of the map; the distances are shares of the sheet.</summary>
    PointF Side(float least, float most)
    {
        float d = (least + One() * (most - least)) * size, along = .12f + One() * .76f;
        return random.Next(4) switch { 0 => new(d, along * h), 1 => new(w - d, along * h), 2 => new(along * w, d), _ => new(along * w, h - d) };
    }

    /// <summary>Adds to a layer around a place. The function gets the distance to it in x and y, and the pixel.</summary>
    void Around(byte[] layer, float x, float y, float reach, Func<float, float, int, float> strength)
    {
        int x0 = Math.Max(0, (int)(x - reach)), x1 = Math.Min(w - 1, (int)(x + reach)), y0 = Math.Max(0, (int)(y - reach)), y1 = Math.Min(h - 1, (int)(y + reach)); if (y1 < y0 || x1 < x0) return;
        Parallel.For(y0, y1 + 1, py => { for (int px = x0; px <= x1; px++) { int i = py * w + px; float v = strength(px - x, py - y, i); if (v > 0) layer[i] = (byte)Math.Min(255, layer[i] + v * 255); } });
    }

    /// <summary>A drop dries darkest at its rim. Thrown drops are long.</summary>
    void Drop(byte[] layer, float x, float y, float r, float strong, float turn, float stretch)
    {
        float c = MathF.Cos(turn), n = MathF.Sin(turn);
        Around(layer, x, y, r * stretch + 6 * s, (dx, dy, i) => { float q = Dist((dx * c + dy * n) / stretch, dy * c - dx * n) + rough[i] * .9f * s; return q > r ? 0 : strong * (q > r - 2.4f * s ? 1 : .5f) * Soft((r - q) / (1.2f * s)); });
    }

    void Cup()
    {
        PointF c = Side(.1f, .26f); float r = (.052f + .014f * One()) * size, dark = One() * 6.28f; int times = 1 + random.Next(2);
        // Put down once or twice, never quite on the same spot.
        for (int k = 0; k <= times; k++)
        {
            float x = c.X + (k == 0 ? 0 : Off(.035f * size)), y = c.Y + (k == 0 ? 0 : Off(.035f * size)), strong = k == 0 ? .95f : .5f, turn = dark + k * 2;
            Around(stain, x, y, r * 1.2f, (dx, dy, i) =>
            {
                float q = Dist(dx, dy) + (rag[i] * 1.6f + rough[i] * .5f) * s - r, side = .5f + .5f * MathF.Cos(MathF.Atan2(dy, dx) - turn), wide = (5 + 9 * side) * s;
                float broken = Math.Clamp(.75f + blot[i] * .45f + side * .4f, 0, 1.2f), line = MathF.Exp(-MathF.Pow(q / (2.2f * s), 2)), wash = q < 0 && q > -wide ? .45f * (1 + q / wide) : 0;
                return strong * broken * Math.Max(line * (.45f + .55f * side), wash) + (q < 0 ? .035f : 0);
            });
        }

        for (int k = 0; k < 11; k++) { float a = dark + Off(.7f), d = r * (1.15f + One() * One() * 1.5f); Drop(stain, c.X + MathF.Cos(a) * d, c.Y + MathF.Sin(a) * d, (2 + One() * 7) * s, .4f, a, 1 + One() * .9f); }
    }

    /// <summary>A stain without a clear form: a rim where it dried, little inside. 1 in the middle, 0 at the rim.</summary>
    float Pool(float dx, float dy, int i, float r) => 1 - Dist(dx, dy) / r + cloud[i] * .17f + blot[i] * .05f + rag[i] * .018f;

    void Spill()
    {
        PointF c = Side(.02f, .14f); float r = (.09f + .04f * One()) * size;
        Around(stain, c.X, c.Y, r * 1.7f, (dx, dy, i) => { float f = Pool(dx, dy, i, r) * r / s; return f < -1.5f ? 0 : .16f + .42f * MathF.Exp(-MathF.Abs(f) / 3.2f) + .13f * MathF.Exp(-Math.Max(0, f) / 38) + Math.Max(0, blot[i]) * .035f; });
        for (int k = 0; k < 16; k++) { float a = One() * 6.28f, d = r * (1.05f + One() * .7f); Drop(stain, c.X + MathF.Cos(a) * d, c.Y + MathF.Sin(a) * d, (2 + One() * One() * 13) * s, .36f, a, 1 + One() * .5f); }
    }

    /// <summary>Water crept in from a side, more than once, and left a line each time.</summary>
    void Tide()
    {
        int side = random.Next(4); float along = .2f + One() * .6f, r = (.24f + .1f * One()) * size; PointF c = side switch { 0 => new(-.06f * size, along * h), 1 => new(w + .06f * size, along * h), 2 => new(along * w, -.06f * size), _ => new(along * w, h + .06f * size) };
        foreach ((float part, float strong) in new[] { (1f, .42f), (.8f, .25f), (.5f, .2f) })
            Around(stain, c.X, c.Y, r * 1.8f, (dx, dy, i) => { float f = Pool(dx, dy, i, r * part) * r * part / s; return f < -1.5f ? 0 : strong * MathF.Exp(-MathF.Abs(f) / 2.4f) + strong * .3f * MathF.Exp(-Math.Max(0, f) / 34) + .025f; });
    }

    void Mud()
    {
        PointF c = Side(.03f, .15f); float r = .07f * size, turn = One() * 3.14f, cos = MathF.Cos(turn), sin = MathF.Sin(turn);
        // Wiped off with a hand: streaks along one direction.
        Around(dirt, c.X, c.Y, r * 2, (dx, dy, i) => { float a = dx * cos + dy * sin, b = dy * cos - dx * sin, f = 1 - Dist(a / 1.7f, b) / r + blot[i] * .2f, streak = .5f + .5f * MathF.Sin(b / (4.5f * s) + rag[i] * .7f); return f <= 0 ? 0 : Soft(f * 2) * (.12f + .2f * streak) * Math.Clamp(.8f + rough[i] * .35f, 0, 1.4f); });
        for (int k = 0; k < 40; k++) { float a = One() * 6.28f, d = r * (.6f + One() * 1.5f); Drop(dirt, c.X + MathF.Cos(a) * d, c.Y + MathF.Sin(a) * d, (1 + One() * One() * 9) * s, .55f, a, 1 + One() * .6f); }
    }

    /// <summary>Somebody stood on it: a sole with lugs and a heel, where it pressed.</summary>
    void Boot()
    {
        PointF c = Side(.12f, .26f); float length = .15f * size, turn = One() * 6.28f, cos = MathF.Cos(turn), sin = MathF.Sin(turn);
        Around(dirt, c.X, c.Y, length * 1.1f, (dx, dy, i) =>
        {
            float a = (dx * cos + dy * sin) / length, b = (dy * cos - dx * sin) / length + a * a * .06f, half = a > -.32f ? .33f - .22f * MathF.Pow(a - .42f, 2) - .12f * Math.Max(0, .1f - a) : .25f;
            bool heel = a < -.42f; if (a > -.42f && a < -.3f || Math.Abs(a) > 1) return 0;
            float edge = Math.Min(half - Math.Abs(b), heel ? Math.Min(a + .95f, -.42f - a) : 1 - a); if (heel || a > .7f) edge = Math.Min(edge, (1 - Dist(heel ? (a + .6f) / .37f : (a - .6f) / .4f, b / half)) * .25f + .02f);
            if (edge <= 0) return 0;
            // Lugs run slantwise to both sides, with a bar around the sole.
            float lug = (a * 6.2f + Math.Abs(b) * 3.4f + 20) % 1; bool pressed = edge < .045f || lug < .56f && Math.Abs(b) > .035f;
            return pressed ? Math.Clamp(.2f + cloud[i] * .13f + blot[i] * .09f + rough[i] * .06f, 0, .5f) * Soft(edge / .012f) : 0;
        });
    }

    void Thumb()
    {
        PointF c = Side(.012f, .07f); float r = .0125f * size, turn = One() * 3.14f, cos = MathF.Cos(turn), sin = MathF.Sin(turn), strong = .25f + One() * .25f;
        Around(dirt, c.X, c.Y, r * 1.6f, (dx, dy, i) =>
        {
            float a = (dx * cos + dy * sin) / 1.35f, b = dy * cos - dx * sin, q = Dist(a, b); if (q > r) return 0;
            // Ridges are loops around a point below the middle.
            float ridge = .5f + .5f * MathF.Sin(Dist(a * 1.25f, b + r * .25f) / (.62f * s) + MathF.Atan2(b + r * .25f, a) + rag[i] * .8f);
            return strong * Soft((r - q) / (r * .35f)) * (.25f + .75f * ridge) * Math.Clamp(.9f + rough[i] * .3f, 0, 1.4f);
        });
    }

    void Blood()
    {
        PointF c = Side(.05f, .2f); float way = One() * 6.28f;
        for (int k = 0; k < 24; k++) { float a = way + Off(.42f), d = One() * .13f * size; Drop(blood, c.X + MathF.Cos(a) * d, c.Y + MathF.Sin(a) * d, (1.5f + One() * One() * 11 * (1.2f - d / (.13f * size))) * s, .75f, a, 1 + One() * 1.6f); }
        // And a finger that touched it before it was dry.
        Around(blood, c.X, c.Y, .035f * size, (dx, dy, i) => { float x = (dx * MathF.Cos(way) + dy * MathF.Sin(way)) / s, y = (dy * MathF.Cos(way) - dx * MathF.Sin(way)) / s; return x < -10 || x > 85 || Math.Abs(y) > 13 ? 0 : .42f * Soft((13 - Math.Abs(y)) / 4) * Soft((x + 10) / 9) * (1 - x / 85) * Math.Clamp(.8f + .5f * MathF.Sin(y * 1.3f) + rough[i] * .3f, 0, 1.3f); });
    }

    /// <summary>A corner that came too close to a fire, and sparks.</summary>
    void Burn()
    {
        bool right = One() < .5f, low = One() < .5f; float x = right ? w : 0, y = low ? h : 0, r = (.045f + .015f * One()) * size;
        lost.Add((x, y, r)); Around(char0, x, y, r * 3.2f, (dx, dy, i) => Scorch(Dist(dx, dy) - r + (rag[i] * 7 + rough[i] * 2) * s, 30));
        for (int k = 0; k < 4; k++) Spark(x + (right ? -1 : 1) * (r * 1.3f + One() * .1f * size), y + (low ? -1 : 1) * (r * .3f + One() * .1f * size), (2 + One() * 5) * s);
    }

    void Hole() { PointF c = Side(.05f, .12f); Spark(c.X, c.Y, (9 + One() * 6) * s); }

    void Spark(float x, float y, float r) { holes.Add((x, y, r)); Around(char0, x, y, r + 60 * s, (dx, dy, i) => Scorch(Dist(dx, dy) - r + rough[i] * 1.2f * s, 7)); }

    float Scorch(float off, float reach) => off < 0 ? 1 : MathF.Exp(-off / (reach * .35f * s)) + .45f * MathF.Exp(-off / (reach * 1.3f * s));

    void Tear(float deep, bool mended = false)
    {
        int side = random.Next(4); float along = .15f + One() * .7f, d = deep * size, slant = Off(.35f) * d;
        (PointF from, PointF to) = side switch { 0 => (new PointF(0, along * h), new PointF(d, along * h + slant)), 1 => (new(w, along * h), new(w - d, along * h + slant)), 2 => (new(along * w, 0), new(along * w + slant, d)), _ => (new(along * w, h), new(along * w + slant, h - d)) };
        tears.Add((from, to, (mended ? 5 : 9) * s)); if (!mended) return;
        // Two strips across it, not quite straight.
        foreach (float at in new[] { .3f, .78f })
        {
            float x = from.X + (to.X - from.X) * at, y = from.Y + (to.Y - from.Y) * at, turn = MathF.Atan2(to.Y - from.Y, to.X - from.X) + 1.57f + Off(.22f), cos = MathF.Cos(turn), sin = MathF.Sin(turn), half = .042f * size, wide = .0115f * size;
            Around(tape, x, y, half * 1.2f, (dx, dy, _) => { float a = dx * cos + dy * sin, b = dy * cos - dx * sin, tooth = Math.Abs((b / (5 * s) + 100) % 1 - .5f) * 5 * s; return Math.Abs(b) > wide || Math.Abs(a) > half - tooth ? 0 : Math.Abs(b) > wide - 1.6f * s ? .95f : .62f; });
        }
    }

    void Peel(PointF c, float share) { float r = share * size * (.7f + .6f * One()), small = Math.Clamp(1.2f - r / (110 * s), .2f, 1); Around(peel, c.X, c.Y, r * 1.7f, (dx, dy, i) => { float f = (Pool(dx, dy, i, r) + rough[i] * (.035f + .2f * small) + rag[i] * .3f * small) * r / s; return f <= 0 ? 0 : f < 2.2f ? .28f : .6f + rough[i] * .09f; }); }

    /// <summary>The print has come off where folds cross.</summary>
    void Rubbed()
    {
        for (int k = 0; k < folds.Count; k++) for (int m = 0; m < k; m++)
        {
            var a = folds[k]; var b = folds[m]; float cross = a.Cos * b.Sin - a.Sin * b.Cos; if (Math.Abs(cross) < .3f || a.Strong * b.Strong < .5f) continue;
            float t = ((b.X - a.X) * b.Sin - (b.Y - a.Y) * b.Cos) / cross, x = a.X + a.Cos * t, y = a.Y + a.Sin * t;
            if (t > a.Start && t < a.End && x > 0 && y > 0 && x < w && y < h && One() < .8f) Peel(new(x + Off(6 * s), y + Off(6 * s)), .007f + .008f * One());
        }
    }

    void FoldUp(string how)
    {
        // Nobody folds exactly in the middle, or exactly straight.
        void Down(float at, float strong = 1) => Add((at + Off(.018f)) * w, h / 2f, 1.571f + Off(.013f), strong);
        void Across(float at, float strong = 1) => Add(w / 2f, (at + Off(.018f)) * h, Off(.013f), strong);
        void Add(float x, float y, float turn, float strong, float start = -9e9f, float end = 9e9f) => folds.Add((x, y, MathF.Cos(turn), MathF.Sin(turn), start, end, strong));
        switch (how)
        {
            case "cross": Down(.5f); Across(.5f); Down(.25f, .6f); Down(.75f, .6f); break;
            case "letter": Across(.34f); Across(.67f); break;
            case "half": Down(.47f); Across(.62f, .5f); break;
            case "pocket": foreach (float at in new[] { .2f, .4f, .6f, .8f }) Down(at, .85f); Across(.52f); break;
            case "dogear": Down(.56f, .8f); int k = random.Next(4); float x = k % 2 == 0 ? .15f * size : w - .15f * size, y = k < 2 ? .11f * size : h - .11f * size; Add(x, y, k is 0 or 3 ? -.75f : .75f, .9f); break;
            case "crumpled": crumpled = 1.5f; Add(w * (.4f + .2f * One()), h * (.4f + .2f * One()), .5f + One(), .55f); break;
            default: throw new ArgumentException($"There is no fold called {how}.");
        }

        // Creases from being stuffed into a pocket: short, in any direction.
        for (int n = how == "crumpled" ? 16 : 7; n > 0; n--) { float half = (.05f + .13f * One()) * size; Add(One() * w, One() * h, One() * 3.14f, .3f + .3f * One(), -half, half); }
    }

    void Pins()
    {
        float d = .017f * size; foreach ((float x, float y) in new[] { (d, d), (w - d, d), (d, h - d), (w - d, h - d) }) { float px = x + Off(4 * s), py = y + Off(4 * s); holes.Add((px, py, 3.2f * s)); Around(stain, px, py, 26 * s, (dx, dy, i) => .7f * MathF.Exp(-Math.Max(0, Dist(dx, dy) + rough[i] * s - 4 * s) / (6 * s))); }
    }

    /// <summary>The rust of a paper clip that is long gone.</summary>
    void Clip()
    {
        float u = .0052f * size, x = (.2f + One() * .6f) * w, y = u * 6.2f, turn = Off(.12f); var line = new List<PointF>();
        void Bow(float cx, float cy, float r, bool down) { for (int k = 0; k <= 12; k++) { float a = MathF.PI * k / 12; line.Add(new(cx - r * MathF.Cos(a), cy + (down ? 1 : -1) * r * MathF.Sin(a))); } }
        line.Add(new(-1.6f, -3)); line.Add(new(-1.6f, 4)); Bow(0, 4, 1.6f, true); line.Add(new(1.6f, -4)); int from = line.Count; Bow(.4f, -4, 1.2f, false); line.Reverse(from, line.Count - from); line.Add(new(-.8f, 2.6f)); Bow(0, 2.6f, .8f, true); line.Add(new(.8f, -2.4f));
        Around(stain, x, y, u * 9, (dx, dy, i) =>
        {
            float a = (dx * MathF.Cos(turn) + dy * MathF.Sin(turn)) / u, b = (dy * MathF.Cos(turn) - dx * MathF.Sin(turn)) / u, least = 9;
            for (int k = 1; k < line.Count; k++) { PointF p0 = line[k - 1], p1 = line[k]; float ex = p1.X - p0.X, ey = p1.Y - p0.Y, t = Math.Clamp(((a - p0.X) * ex + (b - p0.Y) * ey) / Math.Max(.0001f, ex * ex + ey * ey), 0, 1); least = Math.Min(least, Dist(a - p0.X - ex * t, b - p0.Y - ey * t)); }
            return Math.Clamp(.85f + blot[i] * .3f, .2f, 1.1f) * (.8f * MathF.Exp(-MathF.Pow(least / .16f, 2)) + .22f * MathF.Exp(-least / .35f));
        });
    }

    void Finish(byte[] a)
    {
        // It was crumpled once: flat facets with creases between them, each lit a little differently.
        var wide = Facets(.15f); var small = Facets(.062f); (float X, float Y, float Cos, float Sin, float Start, float End, float Strong)[] lines = [.. folds];
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x; float r = a[i * 4 + 2], v = a[i * 4 + 1], b = a[i * 4], pale = 0, lit = 0;
                void To(float tr, float tv, float tb, float k) { r += (tr - r) * k; v += (tv - v) * k; b += (tb - b) * k; }
                float age = blot[i] * 6 + fine[i] * 3.2f; r += age; v += age * 1.05f; b += age * 1.25f;
                float wx = x + (rag[i] * 7 + cloud[i] * 16) * s, wy = y + (blot[i] * 10 - rag[i] * 5) * s; Crumple(wide, 1); if (crumpled > 1) Crumple(small, .75f);
                void Crumple((float Cell, int Wide, (float X, float Y, float Tx, float Ty)[] All) f, float share)
                {
                    float d1 = float.MaxValue, d2 = float.MaxValue; int own = 0, cx = (int)(wx / f.Cell + 1), cy = (int)(wy / f.Cell + 1);
                    for (int gy = Math.Max(0, cy - 1); gy <= cy + 1; gy++) for (int gx = Math.Max(0, cx - 1); gx <= Math.Min(f.Wide - 1, cx + 1); gx++) { int k = gy * f.Wide + gx; if (k >= f.All.Length) continue; float ex = wx - f.All[k].X, ey = wy - f.All[k].Y, q = ex * ex + ey * ey; if (q < d1) (d2, d1, own) = (d1, q, k); else if (q < d2) d2 = q; }
                    float crease = (MathF.Sqrt(d2) - MathF.Sqrt(d1)) / s, k1 = crumpled * share; lit += k1 * Math.Clamp(((wx - f.All[own].X) * f.All[own].Tx + (wy - f.All[own].Y) * f.All[own].Ty) / f.Cell, -1, 1) * 15;
                    // Some ridges are sharp and rubbed, others hardly there.
                    float sharp = Math.Clamp(.55f + cloud[i] * .5f + blot[i] * .25f, 0, 1.4f) * k1; if (crease < 12) lit += sharp * (crease < 2.4f ? 17 : -9 * (1 - crease / 12)); if (crease < 1.8f && sharp > .9f && rough[i] > -.2f) pale = Math.Max(pale, .3f);
                }

                foreach (var f in lines)
                {
                    float dx = x - f.X, dy = y - f.Y, off = (dy * f.Cos - dx * f.Sin) / s; if (off is > 40 or < -40) continue;
                    float along = dx * f.Cos + dy * f.Sin; if (along < f.Start || along > f.End) continue;
                    float k = f.Strong * (f.Start < -1e9f ? 1 : Math.Min(1, 4 * Math.Min(along - f.Start, f.End - along) / (f.End - f.Start))), q = off + rag[i] * (f.Start < -1e9f ? 1.2f : 5), n = Math.Abs(q);
                    if (n < 26) lit += k * (1 - n / 26) * (q < 0 ? -15 : 9); if (n < (2.4f + rough[i] * 1.5f) * k) pale = Math.Max(pale, k * (.5f + .14f * rough[i])); else if (n < 9 && rough[i] > 1.35f + (1 - k)) pale = Math.Max(pale, .42f * k);
                }

                r += lit; v += lit; b += lit; To(231, 221, 196, Math.Clamp(pale, 0, .55f));

                float side = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y)), corner = Math.Min(x, w - 1 - x) + Math.Min(y, h - 1 - y);
                float worn = peel[i] / 255f; if (worn > .4f) To(233 + fine[i] * 4, 223 + fine[i] * 4, 199 + fine[i] * 4, worn); else if (worn > 0) To(96, 78, 52, worn);
                float wet = Math.Clamp(stain[i] / 255f + .55f * MathF.Exp(-side / (w * .022f)) + .35f * MathF.Exp(-corner / (w * .09f)) + Math.Max(0, blot[i] - 1.3f) * .14f, 0, .85f); r *= 1 - wet * .42f; v *= 1 - wet * .58f; b *= 1 - wet * .78f;
                To(66, 50, 34, Math.Min(.7f, dirt[i] / 255f)); To(98, 20, 15, Math.Min(.8f, blood[i] / 255f)); To(24, 17, 13, Math.Min(1, char0[i] / 255f));

                // The torn edge, with the white of the paper showing where it broke.
                float left = side - (9 + rag[i] * 5 + rough[i] * 1.6f + Math.Max(0, 34 - corner / s) * .8f) * s; bool burnt = char0[i] > 110;
                foreach ((PointF from, PointF to, float wide) in tears)
                {
                    float ex = to.X - from.X, ey = to.Y - from.Y, all = Dist(ex, ey), t = ((x - from.X) * ex + (y - from.Y) * ey) / (all * all); if (t > 1 || t < -.1f) continue;
                    float off = ((x - from.X) * ey - (y - from.Y) * ex) / all; if (Math.Abs(off) < 40 * s) left = Math.Min(left, Math.Abs(off + (rag[i] * 5 + rough[i]) * s) - (1 - t) * wide);
                }
                foreach (var c in lost) left = Math.Min(left, Dist(x - c.X, y - c.Y) - c.R + (rag[i] * 7 + rough[i] * 2) * s);
                foreach (var c in holes) left = Math.Min(left, Dist(x - c.X, y - c.Y) - c.R + rough[i] * .8f * s);
                if (left < 3 * s && !burnt) To(226, 215, 190, .6f);
                float seen = Math.Clamp(left + .5f, 0, 1), strip = tape[i] / 255f;
                if (strip > 0) { bool rim = strip > .8f; if (seen < 1) { float k = 1 - seen; To(176, 156, 104, k); } To(226, 204, 140, rim ? .5f : .34f); float shine = blot[i] > .9f ? 8 : 0; r += shine; v += shine; b += shine; seen = Math.Max(seen, .93f); }
                a[i * 4] = Byte(b); a[i * 4 + 1] = Byte(v); a[i * 4 + 2] = Byte(r); a[i * 4 + 3] = Byte(seen * 255);
            }
        });
    }

    (float Cell, int Wide, (float X, float Y, float Tx, float Ty)[] All) Facets(float share)
    {
        float cell = share * size; int nx = (int)(w / cell) + 3, ny = (int)(h / cell) + 3; var all = new (float, float, float, float)[nx * ny];
        for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) all[y * nx + x] = ((x - 1 + One()) * cell, (y - 1 + One()) * cell, Off(1), Off(1));
        return (cell, nx, all);
    }

    static byte Byte(float v) => (byte)Math.Clamp(v, 0, 255);
}
