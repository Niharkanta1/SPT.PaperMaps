using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;

// dotnet run -c Release -- <map> [longest side in pixels] [plain] [floorNN]
// floorNN: that floor with its rooms instead of the roofs.
// plain: without title, exits and so on, for the raid page of Outrider, which draws those itself.
if (args.Contains("north")) { North.Make(args[0]); return; }
if (args.Contains("straighten")) { Straight.Make(args[0]); return; }
if (args.Contains("scan")) { Scan.Make(args[0], args.Skip(1).Where(a => char.IsDigit(a[0])).Select(int.Parse).FirstOrDefault(2048)); return; }
string name = args[0]; bool plain = args.Contains("plain"); int longest = args.Skip(1).Where(a => char.IsDigit(a[0])).Select(int.Parse).FirstOrDefault(3000);
string? wanted = args.FirstOrDefault(a => a.StartsWith("floor"));
string folder = Path.Combine("photos", name);
var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
Photos photos = JsonSerializer.Deserialize<Photos>(File.ReadAllText(Path.Combine(folder, "map.json")), web)!;
Sheet sheet = JsonSerializer.Deserialize<Sheet>(File.ReadAllText(Path.Combine("maps", name + ".json")), web)!;
float perMetre = longest / Math.Max(photos.Width, photos.Height);
Photo? shown = wanted is null ? null : photos.Images.Single(p => p.File == wanted + ".jpg" && p.Walls is not null);
string outName = wanted is null ? name : name + "-" + wanted;
var g = new Grid((int)(photos.Width * perMetre), (int)(photos.Height * perMetre));
int W = g.W, H = g.H, N = g.N;
var random = new Random(name.Length * 31 + 7);

// ---- What the photos show
// Buildings without heights are told from two older photos that were taken in the same light.
string pair = Directory.Exists(Path.Combine(folder, "before")) ? "before/" : "";
byte[] O = Load("outside.jpg"), S = Load(pair + sheet.Street), B = Load(pair + "outside.jpg");
float Lum(byte[] a, int i) => (a[i * 3] * .11f + a[i * 3 + 1] * .59f + a[i * 3 + 2] * .3f) / 255;
bool Plant(byte[] a, int i) { if (Lum(a, i) > (sheet.Hills ? .68f : .6f)) return false; if (sheet.Hills || sheet.KeepColours) return Scan.IsPlant(a[i * 3 + 2], a[i * 3 + 1], a[i * 3], !sheet.KeepColours); int b = a[i * 3], v = a[i * 3 + 1], r = a[i * 3 + 2]; return (r > 1.45f * b && r > v * 1.12f && r > 24) || (v > 1.12f * r && v > 1.12f * b && v > 24); }
bool Empty(byte[] a, int i) => Math.Abs(a[i * 3] - 18) < 5 && Math.Abs(a[i * 3 + 1] - 18) < 5 && Math.Abs(a[i * 3 + 2] - 18) < 5;
float[] light = g.Numbers(i => Lum(O, i)), near = g.Blur(light, 3), wide = g.Blur(light, 14);
float[] plants = g.Blur(g.Numbers(i => Plant(O, i) ? 1 : 0), sheet.Hills ? Math.Max(1, (int)(1.1f * perMetre)) : 6);
bool[] none = g.Smooth(g.Mask(i => Empty(O, i)), 5, 4000, 4000);

float[]? high = Heights("outside.jpg"), low = Heights(sheet.Ground ?? sheet.Street);
if (low is not null && sheet.Higher is { } upper && Heights(upper) is { } second)
{
    float usual = photos.Images.First(p => p.File == (sheet.Ground ?? sheet.Street)).Floor!.Value - photos.HeightsFrom, lowest = usual - 2;
    // Only in wide areas without the usual ground, or every house without rooms would become ground.
    float[] gone = g.Blur(g.Numbers(i => low[i] < lowest ? 1 : 0), (int)(12 * perMetre)); float[] first = low;
    low = g.Numbers(i => first[i] < lowest && second[i] > lowest && gone[i] > .5f ? second[i] : first[i]);
}
bool[]? built = null; bool[] rock = new bool[N]; float[]? stony = null;
if (sheet.Hills)
{
    ushort[] packed = Packed(photos.Images.Find(p => p.File == "outside.jpg")!.Heights!);
    (float[] ground, bool[] stands, bool[] rough) = Hills.Find([.. packed.Select(v => v > 0 ? (v - 1) * photos.HeightStep : -20)], c => Plant(O, Math.Clamp((int)((c / photos.HeightsWide + .5f) * H / photos.HeightsHigh), 0, H - 1) * W + Math.Min((int)((c % photos.HeightsWide + .5f) * W / photos.HeightsWide), W - 1)), photos.HeightsWide, photos.HeightsHigh, photos.HeightCell);
    int Cell(int i) => Math.Clamp(photos.HeightsHigh - 1 - (int)((H - 1 - i / W) / perMetre / photos.HeightCell), 0, photos.HeightsHigh - 1) * photos.HeightsWide + Math.Min((int)(i % W / perMetre / photos.HeightCell), photos.HeightsWide - 1);
    low = g.Numbers(i => ground[Cell(i)] < -15 ? -20 : ground[Cell(i)]); built = g.Mask(i => stands[Cell(i)]);
    stony = g.Blur(g.Numbers(i => rough[Cell(i)] && !Plant(O, i) ? 1 : 0), Math.Max(1, (int)(1.2f * perMetre))); rock = g.Smooth(g.Mask(i => stony[i] > .4f), 1, (int)(35 * perMetre * perMetre), (int)(60 * perMetre * perMetre));
}
// A roof is over every floor that lies well below what is seen from outside. Wide halls look like ground to the search for hills.
bool[] covered = new bool[N];
if (high is not null) foreach (Photo level in photos.Images.Where(p => p.Walls is not null && p.Heights is not null))
{
    float at = level.Floor!.Value - photos.HeightsFrom; float[] here = Heights(level.File)!;
    Parallel.For(0, N, i => { if (here[i] > at - 1 && here[i] < at + 1.6f && high[i] - here[i] is > 2.3f and < 60) covered[i] = true; });
}
covered = stony is null ? covered : g.Smooth(covered, Math.Max(1, (int)(.8f * perMetre)), (int)(12 * perMetre * perMetre), (int)(12 * perMetre * perMetre));
// Roofs are made of planes: a step to the left and one to the right cancel out.
float Even(List<int> part)
{
    int d = Math.Max(1, (int)(1.2f * perMetre)), all = 0, even = 0;
    foreach (int i in part) { int x = i % W, y = i / W; if (x < d || y < d || x >= W - d || y >= H - d) continue; all++; if (Math.Abs(high![i - d] + high[i + d] - 2 * high[i]) < .2f && Math.Abs(high[i - d * W] + high[i + d * W] - 2 * high[i]) < .2f) even++; }
    return even / (float)Math.Max(1, all);
}
// Rocks lie over caves and ledges as well, but they are rough or overgrown.
if (stony is not null) foreach (List<int> part in g.Parts(g.Mask(i => covered[i] && !built![i])))
    if (Even(part) < .355f || part.Average(i => plants[i]) > .2f) foreach (int i in part) covered[i] = false;
// Some roofs have no collision, so nothing was measured there; the colours decide.
bool Guess(int i) => !Empty(B, i) && !Plant(B, i) && (Empty(S, i) || Math.Abs(B[i * 3] - S[i * 3]) + Math.Abs(B[i * 3 + 1] - S[i * 3 + 1]) + Math.Abs(B[i * 3 + 2] - S[i * 3 + 2]) > 70);
bool[] house = g.Smooth(g.Mask(i => built is not null ? built[i] || covered[i] : high is not null && low is not null && high[i] > -15 ? high[i] - low[i] > 1.5f && high[i] - low[i] < 500 && (low[i] > -15 || high[i] > 0) && !(Plant(O, i) && high[i] - low[i] < 6) : Guess(i)), high is null ? 5 : sheet.Hills ? 1 : 2, sheet.Hills ? (int)(18 * perMetre * perMetre) : 1500, sheet.Hills ? (int)(40 * perMetre * perMetre) : 2500);
// Kerbs, walls and the like are not buildings: something has to be 7 m wide somewhere. Opening the mask also cuts off their ends.
float core = (sheet.Hills ? 1.9f : 2.5f) * perMetre; int smallest = (int)((sheet.Hills ? 18 : 40) * perMetre * perMetre);
float[] insideHouse = g.Inside(house); bool[] cores = g.Mask(i => insideHouse[i] > core); float[] fromCore = g.Inside(g.Mask(i => !cores[i]));
house = g.Smooth(g.Mask(i => house[i] && fromCore[i] < core + 2), sheet.Hills ? 1 : 2, smallest, 1500);
// Hills beside a flat town are not buildings: roofs have no leaves and grass.
if (!sheet.Hills && high is not null) foreach (List<int> part in g.Parts(house)) if (part.Count > 300 * perMetre * perMetre && part.Average(i => Plant(O, i) ? 1f : 0) > .3f) foreach (int i in part) house[i] = false;
// Straight pen strokes instead of the ragged edges of the photo.
List<PointF[]> walls = [.. Outline.Of(house, W, H).Select(o => Outline.Simplify(o, .8f * perMetre)).Where(o => o.Length > 2)];
bool[] roads = Painted(d => { foreach (Path1 way in sheet.Paths ?? []) { using var pen = new Pen(Color.White, way.Width * perMetre) { LineJoin = LineJoin.Round }; d.DrawCurve(pen, Points(way)); } });
bool[] solid = Painted(d => { using var path = Shape(walls); d.FillPath(Brushes.White, path); });
house = g.Smooth(g.Mask(i => solid[i] && !roads[i]), 1, smallest, 200);
// A gap in a roof that looks like the roof around it was only not measured. Yards look different.
foreach (List<int> part in g.Parts(g.Mask(i => !house[i])))
{
    if (part.Count > 900 * perMetre * perMetre || part.Exists(i => roads[i])) continue;
    int rim = (int)(3 * perMetre), x0 = Math.Max(0, part.Min(i => i % W) - rim), x1 = Math.Min(W - 1, part.Max(i => i % W) + rim), y0 = Math.Max(0, part.Min(i => i / W) - rim), y1 = Math.Min(H - 1, part.Max(i => i / W) + rim);
    double sum = 0; int count = 0; for (int y = y0; y <= y1; y += 2) for (int x = x0; x <= x1; x += 2) if (house[y * W + x]) { sum += light[y * W + x]; count++; }
    if (count > 0 && Math.Abs(part.Average(i => light[i]) - sum / count) < .05) foreach (int i in part) house[i] = true;
}
rock = g.Mask(i => rock[i] && !house[i] && !roads[i]);
walls = [.. Outline.Of(house, W, H).Select(o => Outline.Simplify(o, .7f * perMetre)).Where(o => o.Length > 2)];
bool[] paved = g.Smooth(g.Mask(i => roads[i] || !house[i] && !none[i] && plants[i] < .35f && Grey(i) && !rock[i] && wide[i] is > .13f and < .72f), sheet.Hills ? Math.Max(1, (int)perMetre) : 4, sheet.Hills ? (int)(120 * perMetre * perMetre) : 1800, sheet.Hills ? (int)(60 * perMetre * perMetre) : 900);
// Ice is grey too, but a ship stands above it.
if (sheet.KeepColours && high is not null)
{
    float[] sample = [.. Enumerable.Range(0, N / 50).Select(i => high[i * 50])]; Array.Sort(sample); float ice = sample[sample.Length / 2];
    paved = g.Smooth(g.Mask(i => paved[i] && high[i] > ice + 1.5f), 2, (int)(30 * perMetre * perMetre), (int)(60 * perMetre * perMetre));
}
// A tent or a heap on a yard is no hole in it.
foreach (List<int> part in g.Parts(g.Mask(i => !paved[i] && !house[i] && !none[i] && !rock[i]))) if (part.Count < 260 * perMetre * perMetre && part.Average(i => plants[i]) < .45f) foreach (int i in part) paved[i] = true;
// Tracks and bare earth.
bool[] dirt = sheet.Hills ? g.Smooth(g.Mask(i => !house[i] && !none[i] && !rock[i] && !paved[i] && plants[i] < .4f), Math.Max(1, (int)perMetre), (int)(90 * perMetre * perMetre), (int)(60 * perMetre * perMetre)) : new bool[N];
bool Grey(int i) { int b = O[i * 3], v = O[i * 3 + 1], r = O[i * 3 + 2]; return Math.Max(r, Math.Max(v, b)) - Math.Min(r, Math.Min(v, b)) < 22 + light[i] * 40; }

// Crowns are brighter than the grass around them.
float[] red = g.Numbers(i => Math.Max(O[i * 3 + 1], O[i * 3 + 2])), redWide = g.Blur(red, (int)(7 * perMetre));
bool[] leaves = g.Mask(i => !house[i] && Plant(O, i) && red[i] > redWide[i] * 1.12f + 10);
float[] softLeaves = g.Blur(g.Numbers(i => leaves[i] ? 1 : 0), Math.Max(1, (int)(.75f * perMetre)));
float[] reach = g.Inside(g.Mask(i => softLeaves[i] > .36f));
var trees = new List<(int X, int Y, float R)>(); var taken = new bool[N];
foreach (int i in Enumerable.Range(0, N).Where(i => reach[i] >= Math.Max(2.2f, .7f * perMetre)).OrderByDescending(i => reach[i]))
{
    if (taken[i]) continue;
    int x = i % W, y = i / W; float r = Math.Min(reach[i] * 1.35f + 1.5f, 6 * perMetre); int q = (int)(r * 1.25f);
    trees.Add((x, y, r));
    for (int dy = -q; dy <= q; dy++) for (int dx = -q; dx <= q; dx++) if (dx * dx + dy * dy <= q * q && x + dx >= 0 && x + dx < W && y + dy >= 0 && y + dy < H) taken[(y + dy) * W + x + dx] = true;
}

trees.RemoveAll(t => roads[t.Y * W + t.X] || house[t.Y * W + t.X] || rock[t.Y * W + t.X]);

// Cars, containers, huts: small parts that differ from what is around them.
bool[] odd = g.Mask(i => !house[i] && !none[i] && (!taken[i] || Bright(i)) && !rock[i] && (light[i] > wide[i] + .10f || Bright(i)));
bool Bright(int i) { int b = O[i * 3], v = O[i * 3 + 1], r = O[i * 3 + 2]; int most = Math.Max(r, Math.Max(v, b)); return most > 85 && most - Math.Min(r, Math.Min(v, b)) > most * .45f && plants[i] < .5f; }
var things = new List<Thing>();
float metre2 = perMetre * perMetre;
foreach (List<int> part in g.Parts(odd))
{
    if (part.Count < 3.0f * metre2 || part.Count > 500 * metre2) continue;
    double mx = part.Average(p => p % W), my = part.Average(p => p / W), xx = 0, yy = 0, xy = 0;
    foreach (int p in part) { double dx = p % W - mx, dy = p / W - my; xx += dx * dx; yy += dy * dy; xy += dx * dy; }
    double turn = .5 * Math.Atan2(2 * xy, xx - yy), c = Math.Cos(turn), s = Math.Sin(turn); double a0 = 0, a1 = 0, b0 = 0, b1 = 0;
    foreach (int p in part) { double dx = p % W - mx, dy = p / W - my, a = dx * c + dy * s, b = dy * c - dx * s; a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); b0 = Math.Min(b0, b); b1 = Math.Max(b1, b); }
    double full = part.Count / ((a1 - a0 + 1) * (b1 - b0 + 1));
    float metres = (float)(a1 - a0 + 1) / perMetre, across = (float)(b1 - b0 + 1) / perMetre;
    if (metres < across) (metres, across, turn) = (across, metres, turn + Math.PI / 2);
    // Only what a reader recognises: cars, containers and huts. Litter, stains and boards stay away.
    if (full < .62 || metres < 3.2f || across < 1.5f || metres > 5.5f * across || !Stands(part) && !(part.Count > 9 * metre2 && full > .7 && part.Count(Bright) > part.Count * .5)) continue;
    things.Add(new((float)mx, (float)my, (float)turn, metres, across, Muted(part)));
}

// Something is in the way at the height of a chest, on ground at the height of that floor, or rises above the ground.
var felt = new bool[N];
foreach (Photo level in photos.Images.Where(p => p.Walls is not null && low is not null))
{
    byte[] walls0 = Unpack(level.Walls!); float at = level.Floor!.Value - photos.HeightsFrom;
    Parallel.For(0, N, i =>
    {
        if (felt[i] || low![i] < -15 || low[i] < at - 1 || low[i] > at + .3f) return;
        int cy = Math.Clamp(photos.WallsHigh - 1 - (int)((H - 1 - i / W + .5f) / perMetre / photos.WallCell), 0, photos.WallsHigh - 1), cx = Math.Min((int)((i % W + .5f) / perMetre / photos.WallCell), photos.WallsWide - 1);
        felt[i] = walls0[cy * photos.WallsWide + cx] is 3 or 4;
    });
}
bool[] solidHere = g.Mask(i => felt[i] || high is not null && low is not null && high[i] > -15 && low[i] > -15 && high[i] - low[i] is > .8f and < 12);
bool[] leafy = g.Mask(i => taken[i] || plants[i] > .5f);
// Small buildings look like what they are: tanks, huts and trailers in their own shape and colour.
bool[] few = new bool[N]; foreach (List<int> part in g.Parts(house)) if (part.Count < 130 * metre2) foreach (int i in part) few[i] = true;
things.RemoveAll(t => { int far = (int)(1.2f * perMetre); for (int dy = -far; dy <= far; dy += 2) for (int dx = -far; dx <= far; dx += 2) { int x = (int)t.X + dx, y = (int)t.Y + dy; if (x >= 0 && y >= 0 && x < W && y < H && few[y * W + x]) return true; } return false; });
var carAt = Painted(d => { foreach (Thing t in things) { float a = MathF.Max(t.Long, t.Wide) * perMetre * .62f; d.FillEllipse(Brushes.White, t.X - a, t.Y - a, 2 * a, 2 * a); } });
bool[] crowns = g.Mask(i => taken[i] || softLeaves[i] > .3f);
float[] fromRock = g.Inside(g.Mask(i => !rock[i])), fromHouse = g.Inside(g.Mask(i => !house[i] || few[i]));
var details = new Details(g, perMetre, g.Mask(i => solidHere[i] || few[i]), g.Mask(i => (!house[i] || few[i]) && !none[i] && !rock[i] && !roads[i] && !crowns[i] && !carAt[i]), g.Mask(i => fromHouse[i] > 1.4f * perMetre && fromRock[i] > 2.5f * perMetre && (stony is null || stony[i] < .2f)), leafy, g.Mask(i => crowns[i] || Plant(O, i)), paved, light, Muted, sheet.Hills);

// The colour of the photo, as if somebody had used the crayons at hand.
Color Muted(List<int> part)
{
    double r = part.Average(i => (double)O[i * 3 + 2]), v = part.Average(i => (double)O[i * 3 + 1]), b = part.Average(i => (double)O[i * 3]), l = Math.Max(1, .3 * r + .59 * v + .11 * b), to = 118 + Math.Min(l, 200) * .32;
    float C(double c, float paper) => (float)Math.Clamp((to + (c - l) * to / l * .95) * .84 + paper * .16, 0, 255);
    return Color.FromArgb((int)C(r, 214), (int)C(v, 192), (int)C(b, 146));
}
Console.WriteLine($"{name}: {W} x {H}, heights {(high is null ? "no" : "yes")}, {trees.Count} trees, {things.Count} objects, {details.Bodies.Count} bodies, {details.Fence.Count} fences");

// It has to rise above the ground around it.
bool Stands(List<int> part)
{
    if (high is null) return true;
    float[] own = [.. part.Select(i => high[i]).Order()]; int far = (int)(2.5f * perMetre), x0 = Math.Max(0, part.Min(i => i % W) - far), x1 = Math.Min(W - 1, part.Max(i => i % W) + far), y0 = Math.Max(0, part.Min(i => i / W) - far), y1 = Math.Min(H - 1, part.Max(i => i / W) + far), step = Math.Max(1, (int)(.5f * perMetre));
    var around = new List<float>(); for (int y = y0; y <= y1; y += step) for (int x = x0; x <= x1; x += step) if (high[y * W + x] > -15) around.Add(high[y * W + x]);
    if (around.Count == 0) return false;
    around.Sort(); return own[own.Length * 3 / 4] - around[around.Count / 5] is > .7f and < 7;
}

// ---- One floor
bool[] outsidePaved = paved, outsideHouse = house; Storey? storey = null; bool[] rooms = new bool[N]; float[] focus = g.Numbers(_ => 1);
if (shown is not null)
{
    var cells = new Grid(photos.WallsWide, photos.WallsHigh); float cell = photos.WallCell, floor = shown.Floor!.Value - photos.HeightsFrom;
    ushort[] packed = Packed(shown.Heights!);
    float[] above = cells.Numbers(i => packed[Math.Clamp(photos.HeightsHigh - 1 - (int)((cells.H - 1 - i / cells.W + .5f) * cell / photos.HeightCell), 0, photos.HeightsHigh - 1) * photos.HeightsWide + Math.Min((int)((i % cells.W + .5f) * cell / photos.HeightCell), photos.HeightsWide - 1)] is var h and > 0 ? (h - 1) * photos.HeightStep - floor : -20);
    float[] outside = Heights("outside.jpg")!, own = Heights(shown.File)!;
    bool[] building = cells.Mask(i => house[PixelOf(i)]), roofed = cells.Mask(i => { int p = PixelOf(i); return building[i] || outside[p] - floor - above[i] > 2; });
    storey = new Storey(Unpack(shown.Walls!), above, roofed, building, floor + photos.HeightsFrom < photos.Images.First(p => p.File == (sheet.Ground ?? sheet.Street)).Floor!.Value - 2, cells, cell);
    rooms = g.Mask(i => storey.Rooms[CellOf(i)]);
    house = g.Smooth(g.Mask(i => house[i] && !rooms[i]), 1, (int)(12 * perMetre * perMetre), 60);
    walls = [.. Outline.Of(house, W, H).Select(o => Outline.Simplify(o, .5f * perMetre)).Where(o => o.Length > 2)];
    bool[] there = g.Mask(i => rooms[i] || !house[i] && Math.Abs(own[i] - floor) < 1.8f && outside[i] - own[i] < 2.5f);
    focus = g.Blur(g.Numbers(i => g.W > 0 && there[i] ? 1 : 0), (int)(1.2f * perMetre));
    focus = g.Numbers(i => rooms[i] ? 1 : focus[i]);

    int PixelOf(int i) => Math.Clamp(H - 1 - (int)((cells.H - 1 - i / cells.W + .5f) * cell * perMetre), 0, H - 1) * W + Math.Min((int)((i % cells.W + .5f) * cell * perMetre), W - 1);
    int CellOf(int i) => Math.Clamp(cells.H - 1 - (int)((H - 1 - i / W + .5f) / perMetre / cell), 0, cells.H - 1) * cells.W + Math.Min((int)((i % W + .5f) / perMetre / cell), cells.W - 1);
}

// ---- Washes of colour
float[] grain = g.Noise(random, 1), cloud = g.Noise(random, 60), wobX = g.Noise(random, 9), wobY = g.Noise(random, 9);
float[] shadow = g.Blur(g.Numbers(i => i % W > 2.2f * perMetre && i / W > 2.2f * perMetre && house[i - (int)(2.2f * perMetre) - (int)(2.2f * perMetre) * W] ? 1 : 0), Math.Max(1, (int)(.6f * perMetre)), 1);
float u = longest / 2400f;
using var map = new Bitmap(W, H, PixelFormat.Format32bppArgb);
var ink = new byte[N * 4];
Parallel.For(0, H, y =>
{
    for (int x = 0; x < W; x++)
    {
        int i = y * W + x, at = Math.Clamp(y + (int)(wobY[i] * u), 0, H - 1) * W + Math.Clamp(x + (int)(wobX[i] * u), 0, W - 1);
        float r = 214, v = 192, b = 146, line = 0;
        if (house[i] && !few[i]) { (r, v, b) = (164, 132, 96); float hatch = (x + y + wobX[i] * 2 * u) % (9 * u); if (hatch < 1.1f * u) line = .17f + .06f * grain[i]; }
        else if (rooms[i]) { (r, v, b) = (232, 214, 174); }
        else if (paved[at]) { (r, v, b) = (166, 156, 140); }
        else if (rock[at]) { (r, v, b) = (150, 144, 132); line = Math.Clamp((near[i] - light[i] - .015f) * 5, 0, .45f); }
        else if (dirt[at]) { (r, v, b) = (204, 180, 134); }
        else if (!none[at]) { float wash = Math.Clamp((plants[at] - .08f) * 2, 0, 1); r += (156 - r) * wash; v += (156 - v) * wash; b += (84 - b) * wash; }
        // Edges and shades of the photo: seams of roofs, markings, slabs.
        line = Math.Max(line, details.Lines[i] * (house[i] ? .85f : .7f)); if (!rooms[i] && !leafy[i]) { float shade = Math.Clamp((near[i] - wide[i]) * 95, -26, 22); r += shade; v += shade; b += shade; }
        float tone = cloud[i] * 5 + grain[i] * 5 + wobX[i] * 2; r += tone; v += tone; b += tone * .9f;
        if (!house[i] && !rooms[i]) { float k = 1 - shadow[i] * .42f; r *= k; v *= k; b *= k; }
        line = Math.Clamp(line, 0, 1); ink[i * 4] = Byte(b + (34 - b) * line); ink[i * 4 + 1] = Byte(v + (30 - v) * line); ink[i * 4 + 2] = Byte(r + (34 - r) * line); ink[i * 4 + 3] = 255;
    }
});
Put(map, ink);

// ---- Pen and ink
if (storey is not null) { trees.RemoveAll(t => rooms[t.Y * W + t.X]); things.RemoveAll(t => rooms[(int)t.Y * W + (int)t.X]); paved = g.Mask(i => paved[i] && !rooms[i]); }
int border = longest / 24; int PW = W + 2 * border, PH = H + 2 * border;
using var paper = new Bitmap(PW, PH, PixelFormat.Format32bppArgb);
PointF At(float x, float z) => new((x - photos.MinX) * perMetre, (photos.MinZ + photos.Height - z) * perMetre);
using (var d = Graphics.FromImage(paper))
{
    var pen = new Hand(d, random, u);
    d.Clear(Color.FromArgb(214, 192, 146)); d.DrawImage(map, border, border, W, H); d.TranslateTransform(border, border); d.SetClip(new Rectangle(0, 0, W, H));
    for (int k = 0; k < W * H / (int)(330 * u * u); k++)
    {
        int x = random.Next(W), y = random.Next(H), i = y * W + x;
        if (house[i]) { if (k % 60 == 0) pen.Crack(x, y); }
        else if (paved[i]) { if (k % 9 == 0) pen.Pebble(x, y); }
        else if (!none[i] && !rooms[i] && !rock[i] && !dirt[i] && plants[i] > .3f) pen.Tuft(x, y);
    }
    foreach (PointF[] kerb in Outline.Of(paved, W, H).Where(o => o.Length > 60)) pen.Closed(Outline.Simplify(kerb, .45f * perMetre), Color.FromArgb(190, Hand.Dark), .9f);
    foreach (PointF[] edge0 in Outline.Of(dirt, W, H).Where(o => o.Length > 40)) pen.Closed(Outline.Simplify(edge0, .5f * perMetre), Color.FromArgb(120, 92, 64, 40), .8f);
    foreach (PointF[] stone in Outline.Of(rock, W, H).Where(o => o.Length > 20)) pen.Closed(Outline.Simplify(stone, .7f * perMetre), Color.FromArgb(200, Hand.Dark), 1.1f);
    foreach (Path1 way in sheet.Paths ?? []) pen.Way(Points(way), way.Kind, way.Width * perMetre);
    foreach ((PointF[] line, Color colour) in details.Bodies) if (!rooms[Math.Clamp((int)line[0].Y, 0, H - 1) * W + Math.Clamp((int)line[0].X, 0, W - 1)]) pen.Body(line, colour);
    bool Room(float x, float y) => rooms[Math.Clamp((int)y, 0, H - 1) * W + Math.Clamp((int)x, 0, W - 1)];
    foreach ((PointF a, PointF b) in details.Fence) if (!Room((a.X + b.X) / 2, (a.Y + b.Y) / 2)) pen.Line(a, b, Color.FromArgb(235, Hand.Dark), 1.2f);
    foreach ((float x, float y, float turn) in details.Posts) if (!Room(x, y)) pen.Post(x, y, turn);
    foreach (Thing thing in things) pen.Thing(thing, perMetre);
    foreach (PointF[] wall in walls) if (Size(wall) >= 130 * metre2 || storey is not null) pen.Closed(wall, Hand.Dark, 2.1f);
    foreach ((int x, int y, float r) in trees.OrderBy(t => t.R)) pen.Tree(x, y, Math.Max(r * 1.1f, 6 * u));
    if (storey is not null) Plan(d, pen, storey);
    using var grid = new Pen(Color.FromArgb(56, 40, 36, 40), 1.1f * u);
    for (float x = MathF.Ceiling(photos.MinX / sheet.Grid) * sheet.Grid; x < photos.MinX + photos.Width; x += sheet.Grid) d.DrawLine(grid, At(x, 0).X, 0, At(x, 0).X, H);
    for (float z = MathF.Ceiling(photos.MinZ / sheet.Grid) * sheet.Grid; z < photos.MinZ + photos.Height; z += sheet.Grid) d.DrawLine(grid, 0, At(0, z).Y, W, At(0, z).Y);
}

if (storey is not null)
{
    // What lies on other levels has faded.
    byte[] a = Get(paper);
    Parallel.For(0, H, y => { for (int x = 0; x < W; x++) { float k = .62f * (1 - focus[y * W + x]); int i = ((y + border) * PW + x + border) * 4; a[i] = Byte(a[i] + (146 - a[i]) * k); a[i + 1] = Byte(a[i + 1] + (190 - a[i + 1]) * k); a[i + 2] = Byte(a[i + 2] + (212 - a[i + 2]) * k); } });
    Put(paper, a);
}

// Water comes before everything that happened to the paper later.
bool[] sea = new bool[N];
{
    int less = Math.Max(1, (Math.Max(W, H) + 2999) / 3000), sw = W / less, sh = H / less; var bright = new double[sw * sh]; for (int y = 0; y < sh; y++) for (int x = 0; x < sw; x++) bright[y * sw + x] = light[y * less * W + x * less];
    var about = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "map.json")))!;
    if (Water.Find(folder, about, bright, sw, sh) is { } water) { sea = g.Mask(i => water.At((i % W + .5) / W, (i / W + .5) / H) > .5); byte[] a = Get(paper); Scan.DrawWater(a, PW, PH, water, shown?.Floor, about, border / perMetre); Put(paper, a); }
}

// ---- Years in a backpack
List<RectangleF> written; using (var d = Graphics.FromImage(paper)) written = Scribbles.Write(d, PW, PH, border, name, sheet.Scribbles ?? []);
byte[] old = Get(paper); Years.Pass(old, PW, PH, name, sheet.Folds, sheet.Wear ?? ["coffee", "tide", "peel"]); Put(paper, old);

// ---- What somebody wrote and stuck on it later
using (var d = Graphics.FromImage(paper))
{
    var pen = new Hand(d, random, u);
    d.TranslateTransform(border, border);
    pen.Closed([new(0, 0), new(W, 0), new(W, H), new(0, H)], Hand.Dark, 4);
    int across = 0, down = 1; float cell = sheet.Grid * perMetre;
    for (float x = MathF.Ceiling(photos.MinX / sheet.Grid) * sheet.Grid; At(x, 0).X + cell < W; x += sheet.Grid) pen.Text(((char)('A' + across++)).ToString(), At(x, 0).X + cell / 2, -24 * u, 30, Hand.Dark);
    for (float z = MathF.Floor((photos.MinZ + photos.Height) / sheet.Grid) * sheet.Grid; At(0, z).Y + cell < H; z -= sheet.Grid) pen.Text($"{down++}", -26 * u, At(0, z).Y + cell / 2, 30, Hand.Dark);
    foreach (Place place in plain ? [] : (sheet.Exits ?? []).Concat(sheet.Markers ?? []))
    {
        PointF p = At(place.X, place.Z); p = new(Math.Clamp(p.X, 20 * u, W - 20 * u), Math.Clamp(p.Y, 20 * u, H - 20 * u));
        pen.Icon(place.Icon ?? "circle", p.X, p.Y, Hand.Red);
        if (string.IsNullOrEmpty(place.Name)) continue;
        SizeF s = pen.Size(place.Name, 25); float side = p.X + 56 * u + s.Width + 24 * u > W ? -1 : 1, mx = p.X + side * (54 * u + s.Width / 2), my = Math.Clamp(p.Y - 14 * u, 24 * u, H - 24 * u);
        pen.Strip(place.Name, mx, my, 25, Hand.Red, side * -2);
        pen.Arrow([new(mx - side * (s.Width / 2 + 9 * u), my + 4 * u), new(p.X + side * 27 * u, p.Y - 5 * u)], Hand.Red, 2.4f);
    }
    foreach (Note note in (sheet.Notes ?? []).Where(n => n.Name || !plain))
    {
        PointF p = At(note.X, note.Z); SizeF s = pen.Size(note.Text, 31);
        if (note.Arrow is [var ax, var az]) { PointF to = At(ax, az); pen.Arrow([new(p.X, p.Y + s.Height * .4f), new((p.X + to.X) / 2 + 12 * u, (p.Y + to.Y) / 2 + 18 * u), to], Hand.Blue, 3); }
        pen.Strip(note.Text, p.X, p.Y, 31, Hand.Blue, note.Turn, underline: true);
    }
    if (!plain) Furniture();

    void Furniture()
    {
    SizeF t = pen.Size(sheet.Title, 66); pen.Strip($"Grid {sheet.Grid:F0} m", 40 * u + t.Width / 2, 140 * u, 25, Hand.Dark, 1); if (shown is not null) pen.Strip(LevelName(), 40 * u + t.Width / 2, 186 * u, 34, Hand.Red, -1); pen.Strip(sheet.Title, 44 * u + t.Width / 2, 62 * u, 66, Hand.Dark, -1.5f);
    pen.Compass(W - 40 * u, 40 * u, 92 * u);
    float bar = 100 * perMetre, bx = W - 60 * u - bar, by = H - 34 * u; pen.Patch(bx + bar / 2, by - 14 * u, bar + 96 * u, 76 * u, 0);
    pen.Line(new(bx, by), new(bx + bar, by), Hand.Dark, 3.4f); foreach ((float at, string text) in new[] { (0f, "0"), (.5f, "50"), (1f, "100 m") }) { pen.Line(new(bx + bar * at, by - 8 * u), new(bx + bar * at, by + 6 * u), Hand.Dark, 3); pen.Text(text, bx + bar * at, by - 25 * u, 21, Hand.Dark); }
    }
}
// The same place on every floor, so everything here comes from the outside.
bool[] kept = g.Mask(i => !sea[i] && (outsideHouse[i] || outsidePaved[i] || rock[i])), empty = g.Mask(i => sea[i] || !kept[i] && plants[i] < .1f);
if (high is not null) Snapshot.Stick(paper, O, high, g, border, perMetre, name, kept, empty, written, sheet.Pictures ?? []);
float edge = border / perMetre;
if (plain)
{
    Model();
    string page = Directory.CreateDirectory(Path.Combine("output", "outrider", name)).FullName;
    using var flat = new Bitmap(PW, PH, PixelFormat.Format24bppRgb); using (var d = Graphics.FromImage(flat)) { d.Clear(Color.FromArgb(24, 23, 22)); d.DrawImage(paper, 0, 0, PW, PH); }
    var q = new EncoderParameters(1); q.Param[0] = new(Encoder.Quality, 78L); flat.Save(Path.Combine(page, (wanted ?? "outside") + ".jpg"), ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), q);
    File.WriteAllText(Path.Combine(page, "map.json"), JsonSerializer.Serialize(new { map = name, minX = photos.MinX - edge, minZ = photos.MinZ - edge, width = photos.Width + 2 * edge, height = photos.Height + 2 * edge, images = photos.Images.Where(p => p.Floor is null || p.Walls is not null).Select(p => new { file = p.File, floor = p.Floor }), shaded = true, north = photos.North, stacks = photos.Stacks, stackCell = photos.StackCell }, new JsonSerializerOptions(web) { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }));
    return;
}

Directory.CreateDirectory("output");
paper.Save(Path.Combine("output", outName + ".png"), ImageFormat.Png);
using (var flat = new Bitmap(PW, PH, PixelFormat.Format24bppRgb))
{
    using (var d = Graphics.FromImage(flat)) { d.Clear(Color.FromArgb(24, 23, 22)); d.DrawImage(paper, 0, 0, PW, PH); }
    ImageCodecInfo jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"); var q = new EncoderParameters(1); q.Param[0] = new(Encoder.Quality, 82L);
    flat.Save(Path.Combine("output", outName + ".jpg"), jpeg, q);
    using var less = new Bitmap(flat, PW * 1200 / PH, 1200); less.Save(Path.Combine("output", outName + "-small.jpg"), jpeg, q);
}
// Which part of the world the whole sheet covers, border included.
File.WriteAllText(Path.Combine("output", name + ".json"), JsonSerializer.Serialize(new { map = name, minX = photos.MinX - edge, minZ = photos.MinZ - edge, width = photos.Width + 2 * edge, height = photos.Height + 2 * edge }, web));

static float Size(PointF[] p) { float a = 0; for (int i = 0; i < p.Length; i++) { PointF q = p[(i + 1) % p.Length]; a += p[i].X * q.Y - q.X * p[i].Y; } return Math.Abs(a) / 2; }

static float Dist(float x, float y) => MathF.Sqrt(x * x + y * y);
static byte Byte(float v) => (byte)Math.Clamp(v, 0, 255);
static byte[] Get(Bitmap b) { BitmapData d = b.LockBits(new(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var a = new byte[b.Width * b.Height * 4]; Marshal.Copy(d.Scan0, a, 0, a.Length); b.UnlockBits(d); return a; }
static void Put(Bitmap b, byte[] a) { BitmapData d = b.LockBits(new(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); Marshal.Copy(a, 0, d.Scan0, a.Length); b.UnlockBits(d); }

byte[] Load(string file)
{
    using var image = Image.FromFile(Straight.Of(folder, file)); using var b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    using (var d = Graphics.FromImage(b)) { d.InterpolationMode = InterpolationMode.HighQualityBicubic; d.DrawImage(image, 0, 0, W, H); }
    byte[] four = Get(b); var three = new byte[N * 3]; for (int i = 0; i < N; i++) { three[i * 3] = four[i * 4]; three[i * 3 + 1] = four[i * 4 + 1]; three[i * 3 + 2] = four[i * 4 + 2]; } return three;
}

// Metres above the lowest place; null for photos from before Outrider 0.31.1, whose heights were wrong.
float[]? Heights(string file)
{
    if (photos.Images.Find(p => p.File == file)?.Heights is not { } packed || photos.HeightCell == 0) return null;
    ushort[] v = Packed(packed);
    return g.Numbers(i => v[Math.Clamp(photos.HeightsHigh - 1 - (int)((H - 1 - i / W) / perMetre / photos.HeightCell), 0, photos.HeightsHigh - 1) * photos.HeightsWide + Math.Min((int)(i % W / perMetre / photos.HeightCell), photos.HeightsWide - 1)] is var h and > 0 ? (h - 1) * photos.HeightStep : -20);
}

byte[] Unpack(string file) { using var stream = new GZipStream(File.OpenRead(Path.Combine(folder, file)), CompressionMode.Decompress); using var all = new MemoryStream(); stream.CopyTo(all); return all.ToArray(); }
ushort[] Packed(string file) => MemoryMarshal.Cast<byte, ushort>(Unpack(file)).ToArray();

// What stands where, for the project 3DRaidReplay. The same cells as the measured files, one byte each, from the top left.
void Model()
{
    if (photos.HeightCell == 0) return;
    string to = Directory.CreateDirectory(Path.Combine("output", "model", name)).FullName;
    int wide = photos.HeightsWide, tall = photos.HeightsHigh; float cell = photos.HeightCell;
    var kinds = new byte[wide * tall];
    for (int i = 0; i < kinds.Length; i++)
    {
        int p = Math.Clamp(H - 1 - (int)((tall - 1 - i / wide + .5f) * cell * perMetre), 0, H - 1) * W + Math.Min((int)((i % wide + .5f) * cell * perMetre), W - 1);
        kinds[i] = (byte)(rooms[p] ? 1 : house[p] ? 2 : 0);
    }

    Pack((wanted ?? "outside") + ".kinds.gz", kinds);
    if (storey is not null)
    {
        // 1 low furniture, 2 high furniture, 3 wall, 4 door, 5 stairs
        var plan = new byte[storey.G.N];
        foreach ((int c, _, _) in storey.Steps) plan[c] = 5;
        foreach ((bool[] mask, bool high) in storey.Furniture) for (int i = 0; i < plan.Length; i++) if (mask[i]) plan[i] = (byte)(high ? 2 : 1);
        for (int i = 0; i < plan.Length; i++) plan[i] = storey.Walls[i] ? (byte)3 : storey.Doors[i] ? (byte)4 : plan[i];
        Pack(wanted + ".plan.gz", plan);
    }
    else
    {
        foreach (Photo p in photos.Images.Where(p => p.Heights is not null)) File.Copy(Path.Combine(folder, p.Heights!), Path.Combine(to, p.Heights!), true);
        float ground = photos.Images.First(p => p.File == (sheet.Ground ?? sheet.Street)).Floor!.Value;
        File.WriteAllText(Path.Combine(to, "model.json"), JsonSerializer.Serialize(new
        {
            map = name, title = sheet.Title, photos.MinX, photos.MinZ, photos.Width, photos.Height, photos.HeightsFrom, photos.HeightStep, wide, high = tall, cell, planWide = photos.WallsWide, planHigh = photos.WallsHigh, planCell = photos.WallCell, ground, north = sheet.North,
            sheet = new { minX = photos.MinX - edge, minZ = photos.MinZ - edge, width = photos.Width + 2 * edge, height = photos.Height + 2 * edge },
            levels = photos.Images.Where(p => p.Walls is not null).OrderBy(p => p.Floor).Select(p => new { name = Path.GetFileNameWithoutExtension(p.File), floor = p.Floor }),
            stacks = photos.Stacks, stackCell = photos.StackCell,
            trees = trees.SelectMany(t => new[] { photos.MinX + t.X / perMetre, photos.MinZ + photos.Height - t.Y / perMetre, t.R / perMetre }).Select(v => Math.Round(v, 1)),
        }, web));
    }

    void Pack(string file, byte[] bytes) { using var stream = new GZipStream(File.Create(Path.Combine(to, file)), CompressionLevel.SmallestSize); stream.Write(bytes); }
}

// Counted from the ground floor.
string LevelName()
{
    List<Photo> all = [.. photos.Images.Where(p => p.Floor is not null).OrderBy(p => p.Floor)]; int k = all.IndexOf(shown!) - all.FindIndex(p => p.File == (sheet.Ground ?? sheet.Street));
    return k == 0 ? "Ground level" : k > 0 ? $"{k} up" : $"{-k} down";
}

// Rooms with their walls, doors, stairs and furniture.
void Plan(Graphics d, Hand pen, Storey s)
{
    float k = s.Cell * perMetre, bottom = H - s.G.H * k; float line = Math.Max(1, .28f * perMetre / u);
    List<PointF[]> Drawn(bool[] m, float near) => [.. Outline.Of(m, s.G.W, s.G.H).Select(o => Outline.Simplify([.. o.Select(p => new PointF(p.X * k, bottom + p.Y * k))], near * perMetre)).Where(o => o.Length > 2)];
    foreach ((bool[] mask, bool tall) in s.Furniture)
    {
        List<PointF[]> parts = Drawn(mask, .34f); using var path = Shape(parts); using var fill = new SolidBrush(tall ? Color.FromArgb(172, 134, 92) : Color.FromArgb(216, 192, 148)); d.FillPath(fill, path);
        foreach (PointF[] part in parts) pen.Closed(part, tall ? Color.FromArgb(200, 92, 64, 40) : Color.FromArgb(130, 110, 84, 56), 1);
    }
    // Every other tread across the way up, on a coarse raster.
    foreach ((int cell, float x, float y) in s.Steps)
    {
        int cx = cell % s.G.W, cy = cell / s.G.W; bool flat = Math.Abs(x) > Math.Abs(y); if ((flat ? cx : cy) % 3 != 0) continue;
        PointF a = new((cx + (flat ? .5f : 0)) * k, bottom + (cy + (flat ? 0 : .5f)) * k), b = new((cx + (flat ? .5f : 1)) * k, bottom + (cy + (flat ? 1 : .5f)) * k); pen.Line(a, b, Hand.Red, 1.5f);
    }
    List<PointF[]> built = Drawn(s.Walls, .3f); using (var path = Shape(built)) using (var fill = new SolidBrush(Hand.Dark)) d.FillPath(fill, path);
    foreach (PointF[] wall in built) pen.Closed(wall, Hand.Dark, Math.Min(line, 1.9f));
    foreach (PointF[] door in Drawn(s.Doors, .2f)) { using var fill = new SolidBrush(Color.FromArgb(188, 92, 40)); d.FillPolygon(fill, door); pen.Closed(door, Color.FromArgb(188, 92, 40), 2.2f); }
}

PointF[] Points(Path1 way) => [.. way.Points.Select(p => new PointF((p[0] - photos.MinX) * perMetre, (photos.MinZ + photos.Height - p[1]) * perMetre))];

static GraphicsPath Shape(List<PointF[]> outlines) { var path = new GraphicsPath(FillMode.Alternate); foreach (PointF[] o in outlines) path.AddPolygon(o); return path; }

bool[] Painted(Action<Graphics> paint)
{
    using var b = new Bitmap(W, H, PixelFormat.Format32bppArgb); using (var d = Graphics.FromImage(b)) paint(d);
    byte[] a = Get(b); return g.Mask(i => a[i * 4 + 3] > 127);
}
