using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace PaperMaps;

internal enum IconKind
{
    Cross,
    Danger,
    Loot,
    Meet,
    Watch,
    Exit,
    Task,
    Mines,
    Sniper,
    Passage,
    Key,
    Switch,
    Gun,
    Pointer,
}

/// <summary>Our own small pictures, drawn as pen strokes with a light rim, so that they can be read on every ground.</summary>
internal sealed class Icons
{
    private const int Size = 64;

    /// <summary>Each stroke is a row of points between -1 and 1.</summary>
    private static readonly Dictionary<IconKind, float[][]> Strokes = new()
    {
        [IconKind.Cross] = [[-.55f, -.55f, .55f, .55f], [-.55f, .55f, .55f, -.55f]],
        [IconKind.Danger] = [[0, .7f, .72f, -.55f, -.72f, -.55f, 0, .7f], [0, .28f, 0, -.12f], [0, -.34f, 0, -.35f]],
        [IconKind.Loot] = [[-.62f, .2f, -.62f, -.5f, .62f, -.5f, .62f, .2f, -.62f, .2f], [-.62f, .2f, -.4f, .52f, .4f, .52f, .62f, .2f], [0, .2f, 0, -.08f]],
        [IconKind.Meet] = [[-.42f, -.72f, -.42f, .7f], [-.42f, .66f, .55f, .36f, -.42f, .04f]],
        [IconKind.Watch] = [[-.72f, 0, -.36f, .34f, 0, .44f, .36f, .34f, .72f, 0, .36f, -.34f, 0, -.44f, -.36f, -.34f, -.72f, 0], [0, .1f, .1f, 0, 0, -.1f, -.1f, 0, 0, .1f]],
        [IconKind.Exit] = [[.05f, .35f, .05f, .66f, -.6f, .66f, -.6f, -.66f, .05f, -.66f, .05f, -.35f], [-.25f, 0, .68f, 0], [.38f, .3f, .68f, 0, .38f, -.3f]],
        [IconKind.Task] = [[0, .74f, .74f, 0, 0, -.74f, -.74f, 0, 0, .74f], [0, .34f, 0, -.04f], [0, -.3f, 0, -.31f]],
        [IconKind.Mines] = [[-.62f, -.3f, .62f, -.3f], [-.46f, -.3f, -.34f, .08f, 0, .24f, .34f, .08f, .46f, -.3f], [0, .24f, 0, .62f], [-.3f, .12f, -.52f, .46f], [.3f, .12f, .52f, .46f]],
        [IconKind.Sniper] = [[.5f, 0, .354f, .354f, 0, .5f, -.354f, .354f, -.5f, 0, -.354f, -.354f, 0, -.5f, .354f, -.354f, .5f, 0], [0, .75f, 0, .22f], [0, -.75f, 0, -.22f], [.75f, 0, .22f, 0], [-.75f, 0, -.22f, 0]],
        [IconKind.Passage] = [[-.68f, .3f, .6f, .3f], [.32f, .6f, .64f, .3f, .32f, 0], [.68f, -.3f, -.6f, -.3f], [-.32f, 0, -.64f, -.3f, -.32f, -.6f]],
        [IconKind.Key] = [[-.1f, 0, -.22f, .26f, -.44f, .3f, -.64f, .14f, -.64f, -.14f, -.44f, -.3f, -.22f, -.26f, -.1f, 0], [-.1f, 0, .7f, 0, .7f, -.3f], [.4f, 0, .4f, -.24f]],
        [IconKind.Switch] = [[-.5f, -.62f, .5f, -.62f, .5f, -.2f, -.5f, -.2f, -.5f, -.62f], [0, -.2f, .34f, .5f], [.34f, .5f, .4f, .62f]],
        [IconKind.Gun] = [[-.7f, .2f, .74f, .38f], [-.7f, .2f, -.66f, -.04f, -.2f, .02f], [-.1f, .2f, -.46f, -.64f], [-.1f, .2f, .3f, -.64f], [-.1f, .2f, -.08f, -.5f]],
        [IconKind.Pointer] = [[0, -.2f, 0, -.7f], [0, .2f, 0, .7f], [-.2f, 0, -.7f, 0], [.2f, 0, .7f, 0]],
    };

    private readonly Dictionary<(IconKind, Color), Texture2D> _made = [];

    public Texture2D Get(IconKind kind, Color ink)
    {
        if (!_made.TryGetValue((kind, ink), out Texture2D? picture))
        {
            _made.Add((kind, ink), picture = Draw(Strokes[kind], ink));
        }

        return picture;
    }

    public void Destroy()
    {
        foreach (Texture2D picture in _made.Values)
        {
            UnityEngine.Object.Destroy(picture);
        }

        _made.Clear();
    }

    private static Texture2D Draw(float[][] strokes, Color ink)
    {
        var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Il2CppStructArray<Color32>(Size * Size);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float px = (x + .5f) / Size * 2 - 1, py = (y + .5f) / Size * 2 - 1, least = 9;
                foreach (float[] stroke in strokes)
                {
                    for (int i = 2; i < stroke.Length; i += 2)
                    {
                        least = Math.Min(least, Pen.Distance(px, py, stroke[i - 2], stroke[i - 1], stroke[i], stroke[i + 1]));
                    }
                }

                // Pixels from the edge of the stroke, and from the edge of its rim.
                float inside = Math.Clamp((.095f - least) * Size / 2 + .5f, 0, 1), rim = Math.Clamp((.21f - least) * Size / 2 + .5f, 0, 1);
                Color color = Color.Lerp(new Color(.96f, .9f, .76f, 1), ink, inside);
                color.a = Math.Max(inside, rim * .85f);
                pixels[y * Size + x] = color;
            }
        }

        picture.SetPixels32(pixels);
        picture.Apply(false, true);
        return picture;
    }
}
