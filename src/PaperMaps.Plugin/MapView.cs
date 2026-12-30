using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PaperMaps;

/// <summary>What the map shows in this frame.</summary>
/// <param name="Metres">How much of the world the height of the frame shows.</param>
internal readonly record struct MapAim(int Sheet, float X, float Z, float Metres, Vector3 You, float Yaw, bool ShowYou);

/// <summary>The sheet of paper on the screen. Sizes are in units of a screen that is 1080 high, places are counted from its middle.</summary>
internal sealed class MapView
{
    private const float ScreenHeight = 1080;
    private const float Border = 14;
    private const float Margin = 26;
    private const float FullHeight = 0.96f;
    private const float Tilt = 5;
    private const float ArrowSize = 30;
    private const float IconSize = 30;
    private const float SmallIcon = 22;

    /// <summary>Metres per unit of the screen. Below it, small signs have room.</summary>
    private const float CloseBelow = 0.45f;
    private const float LineWidth = 4;

    /// <summary>Moonlight on paper. The signs stay brighter than the map, so they can still be read.</summary>
    private static readonly Color NightPaper = new(.42f, .48f, .62f, 1);
    private static readonly Color NightSigns = new(.66f, .7f, .8f, 1);
    private static readonly Color TorchPaper = new(1, .9f, .72f, 1);
    private static readonly Color TorchSigns = new(.86f, .8f, .7f, 1);
    private static readonly Color RedPaper = new(.95f, .36f, .28f, 1);
    private static readonly Color RedSigns = new(.95f, .62f, .56f, 1);
    private const float DeskRoom = Desk.Height + 16;

    /// <summary>A picture that is stretched more than this looks blurred.</summary>
    private const float MostStretch = 2.93f;

    private static readonly Color Ink = new(0.13f, 0.1f, 0.08f, 1);
    private static readonly Color Pale = new(0.95f, 0.88f, 0.72f, 1);
    private static readonly Color[] ExitInks = [new(.08f, .42f, .16f, 1), new(.68f, .36f, .02f, 1), new(.42f, .4f, .38f, 1)];
    private static readonly Color DangerInk = new(.62f, .1f, .07f, 1);
    private static readonly Color PassageInk = new(.1f, .24f, .45f, 1);
    private static readonly Color TaskInk = new(.45f, .12f, .5f, 1);

    private readonly Texture2D?[] _pictures;
    private readonly Icons _icons = new();
    private readonly GameObject _root;
    private readonly RectTransform _edge;
    private readonly RectTransform _map;
    private readonly RectTransform _layer;
    private readonly RectTransform _dangerLayer;
    private readonly RectTransform _markLayer;
    private readonly RectTransform _placeLayer;
    private readonly RectTransform _desk;
    private readonly RectTransform _pointer;
    private readonly RectTransform _hintStrip;
    private readonly RawImage _hintBack;
    private readonly List<RawImage> _signsOnDesk = [];
    private readonly TextMeshProUGUI _hint;
    private readonly RawImage _picture;
    private readonly RectTransform _shadePlace;
    private readonly RawImage _shade;
    private readonly RectTransform _arrow;
    private readonly Texture2D _arrowPicture;
    private readonly Texture2D _beamPicture = DrawBeam();
    private readonly List<Item> _marks = [];
    private readonly List<Item> _places = [];
    private readonly List<(DeskButton Button, RawImage Back, TextMeshProUGUI? Text)> _buttons = [];
    private readonly TMP_FontAsset? _font;
    private Texture2D? _danger;
    private int _loaded;
    private float _in;
    private float _night;
    private NightLamp _lamp;
    private Vector2 _beam;
    private Vector2? _pointed;
    private Color _signs = Color.white;
    private float _scale = 1;
    private float _drawnScale;
    private float _fine = 4;
    private MapWindow _window;

    public MapView(int pictures, Desk desk)
    {
        _pictures = new Texture2D?[pictures];
        _font = Resources.Load<TMP_FontAsset>("ui/fonts/jovanny lemonad - bender normal sdf");
        _root = new GameObject("PaperMaps") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(_root);
        Canvas canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, ScreenHeight);
        scaler.matchWidthOrHeight = 1;

        // Only the map itself is drawn, with nothing behind or around it (wish of the user).
        _edge = Node("Frame", _root.transform);
        _map = Image("Map", _edge, Color.white, null, out _picture);
        _map.gameObject.AddComponent<RectMask2D>();
        _shadePlace = Image("Shade", _map, Color.clear, _beamPicture, out _shade);
        Turn(_shadePlace.gameObject, false);
        _layer = Node("Layer", _map);
        _dangerLayer = Node("Danger", _layer);
        _markLayer = Node("Marks", _layer);
        _placeLayer = Node("Places", _layer);
        _arrowPicture = DrawArrow();
        _arrow = Image("You", _map, Color.white, _arrowPicture, out _);
        _arrow.sizeDelta = new Vector2(ArrowSize, ArrowSize);

        _desk = Node("Desk", _edge);
        foreach (DeskButton button in desk.Buttons)
        {
            RectTransform place = Image(button.Press.ToString(), _desk, Pale, null, out RawImage back);
            Place(place, new Vector2(button.X, 0), new Vector2(button.Width, Desk.Height), Quaternion.identity);
            TextMeshProUGUI? text = null;
            if (button.Press == Press.Colour)
            {
                RectTransform dot = Image("Ink", place, Desk.Inks[button.Value], null, out _);
                dot.sizeDelta = new Vector2(20, 20);
            }
            else if (Desk.IconOf(button) is { } icon)
            {
                RectTransform sign = Image("Icon", place, Color.white, _icons.Get(icon, Ink), out RawImage picture);
                _signsOnDesk.Add(picture);
                sign.sizeDelta = new Vector2(36, 36);
            }
            else
            {
                text = Label(place, button.Text, 18, Ink, TextAlignmentOptions.Center, new Vector2(button.Width, Desk.Height));
            }

            _buttons.Add((button, back, text));
        }

        _hintStrip = Image("Hint", _edge, Pale, null, out _hintBack);
        _hint = Label(_hintStrip, "", 18, Ink, TextAlignmentOptions.Center, new Vector2(1500, 30));
        _pointer = Image("Pointer", _root.transform, Color.white, _icons.Get(IconKind.Pointer, Ink), out _);
        _pointer.sizeDelta = new Vector2(38, 38);
        _root.SetActive(false);
    }

    /// <summary>0 at the side, 1 when it fills the screen, and all between while it changes.</summary>
    public float Large { get; private set; }

    /// <summary>Metres that one unit of the screen shows.</summary>
    public float MetresPerUnit => 1 / _scale;

    public bool IsClose => MetresPerUnit < CloseBelow;

    /// <summary>Puts the hatched ground below all signs. It lies in the layer that counts in metres.</summary>
    public void LayDanger(DangerSheet sheet, MapSheets sheets)
    {
        _danger = new Texture2D(sheet.Wide, sheet.High, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        _danger.ignoreMipmapLimit = true;
        _danger.SetPixelData(new Il2CppStructArray<byte>(sheet.Pixels), 0);
        _danger.Apply(true, false);
        _danger.Compress(false);
        _danger.Apply(false, true);
        RectTransform node = Image("Ground", _dangerLayer, Color.white, _danger, out _);
        node.anchoredPosition = new Vector2(sheets.MinX + sheets.Width / 2, sheets.MinZ + sheets.Height / 2);
        node.sizeDelta = new Vector2(sheets.Width, sheets.Height);
    }

    /// <param name="dark">0 by day, 1 at night.</param>
    /// <returns>True when the signs have to be drawn again.</returns>
    public bool Darken(float dark, NightLamp lamp)
    {
        // Small steps, so that a long dusk does not draw everything again in each frame.
        dark = Mathf.Round(dark * 20) / 20;
        if (dark == _night && lamp == _lamp)
        {
            return false;
        }

        _night = dark;
        _lamp = lamp;
        (Color paper, Color signs) = lamp switch { NightLamp.Torch => (TorchPaper, TorchSigns), NightLamp.RedTorch => (RedPaper, RedSigns), _ => (NightPaper, NightSigns) };
        _shade.color = new Color(1, 1, 1, dark);
        Turn(_shadePlace.gameObject, dark > 0 && lamp != NightLamp.Moonlight);
        _signs = Color.Lerp(Color.white, signs, dark);
        _picture.color = Color.Lerp(Color.white, paper, dark);
        _hintBack.color = Pale * _signs;
        _signsOnDesk.ForEach(sign => sign.color = _signs);
        return true;
    }

    public static float Wide => ScreenHeight * Screen.width / Math.Max(Screen.height, 1);

    /// <summary>Loads one picture that is still missing.</summary>
    /// <returns>False when all are there.</returns>
    public bool LoadNext(string folder, MapSheets sheets)
    {
        if (_loaded >= _pictures.Length)
        {
            return false;
        }

        string file = Path.Combine(folder, Path.GetFileName(sheets.Images[_loaded].File));
        var picture = new Texture2D(2, 2, TextureFormat.RGB24, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 1 };

        // Without this, a low texture quality in the settings of the game also halves the map.
        picture.ignoreMipmapLimit = true;
        picture.mipMapBias = -0.5f;
        _pictures[_loaded++] = picture;
        if (File.Exists(file) && ImageConversion.LoadImage(picture, new Il2CppStructArray<byte>(File.ReadAllBytes(file)), false))
        {
            _fine = picture.height / sheets.Height;

            // A sixth of the memory. It only works with sides that can be divided by four.
            if (picture.width % 4 == 0 && picture.height % 4 == 0)
            {
                picture.Compress(false);
            }

            picture.Apply(false, true);
        }

        return true;
    }

    /// <summary>Size of the map in the frame, without its border.</summary>
    public static Vector2 Inner(bool full, Settings settings)
    {
        Rect frame = Frame(full ? 1 : 0, settings);
        return Inside(frame, full ? 1 : 0).size;
    }

    /// <summary>The smallest part of the world that still looks sharp in a frame of this height.</summary>
    public float Nearest(float height) => height * Screen.height / ScreenHeight / (_fine * MostStretch);

    /// <summary>Slides the map in or out and between its two sizes.</summary>
    /// <returns>True while something of it is on the screen.</returns>
    public bool Slide(MapSize size, float seconds, float passed)
    {
        float step = seconds <= 0 ? 1 : passed / seconds;
        if (_in <= 0)
        {
            Large = size == MapSize.Full ? 1 : 0;
        }

        _in = Mathf.MoveTowards(_in, size == MapSize.Closed ? 0 : 1, step);
        Large = size == MapSize.Closed ? Large : Mathf.MoveTowards(Large, size == MapSize.Full ? 1 : 0, step);
        if (_root.activeSelf != _in > 0)
        {
            _root.SetActive(_in > 0);
        }

        return _in > 0;
    }

    public void Show(MapSheets sheets, MapAim aim, Settings settings)
    {
        float large = Mathf.SmoothStep(0, 1, Large);
        Rect frame = Frame(large, settings);
        Rect inside = Inside(frame, large);
        _scale = inside.height / aim.Metres;
        _window = sheets.Around(aim.X, aim.Z, inside.width / inside.height, aim.Metres);

        float eased = 1 - Mathf.Pow(1 - _in, 3), away = (1 - eased) * (Wide / 2 - frame.center.x + frame.width / 2 + 60);
        Vector2 middle = frame.center + new Vector2(away, 0);
        Quaternion tilt = Quaternion.Euler(0, 0, -Tilt * (1 - eased));
        Place(_edge, middle, frame.size, tilt);

        // A map that is smaller than the frame keeps its shape. At the side it stays close to the edge of the screen.
        float spare = Math.Max(0, inside.width - _window.Width * _scale) / 2;
        Vector2 offset = inside.center - frame.center + new Vector2(spare * (1 - large), 0);
        Place(_map, offset, new Vector2(_window.Width, _window.Height) * _scale, Quaternion.identity);
        Origin = middle + offset;

        if (_pictures[aim.Sheet] is { } picture && _picture.texture != picture)
        {
            _picture.texture = picture;
        }

        _picture.uvRect = new Rect((_window.X - _window.Width / 2 - sheets.MinX) / sheets.Width, (_window.Z - _window.Height / 2 - sheets.MinZ) / sheets.Height, _window.Width / sheets.Width, _window.Height / sheets.Height);
        _layer.anchoredPosition = new Vector2(-_window.X, -_window.Z) * _scale;
        _layer.localScale = new Vector3(_scale, _scale, 1);
        if (Math.Abs(_drawnScale - _scale) > _scale * 0.002f)
        {
            _drawnScale = _scale;
            _marks.ForEach(Fit);
            _places.ForEach(Fit);
        }

        Turn(_arrow.gameObject, aim.ShowYou);
        _arrow.anchoredPosition = new Vector2(aim.You.x - _window.X, aim.You.z - _window.Z) * _scale;
        _arrow.localRotation = Quaternion.Euler(0, 0, -aim.Yaw);
        Shine(aim, inside.height * Mathf.Lerp(.36f, .33f, large));
    }

    /// <summary>Points the torch: at the mouse if there is one, else at you, else at the middle.</summary>
    private void Shine(MapAim aim, float radius)
    {
        if (_night <= 0 || _lamp == NightLamp.Moonlight)
        {
            return;
        }

        Vector2 size = new Vector2(_window.Width, _window.Height) * _scale;
        Vector2 to = aim.ShowYou ? _arrow.anchoredPosition : Vector2.zero;
        if (_pointed is { } pointer)
        {
            to = pointer - Origin;
        }

        to = new Vector2(Mathf.Clamp(to.x, -size.x / 2, size.x / 2), Mathf.Clamp(to.y, -size.y / 2, size.y / 2));

        // A hand follows a little late and is never quite still.
        _beam = Vector2.Lerp(_beam, to, 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime));
        float now = Time.unscaledTime * .35f;
        float sway = radius * .06f;
        var at = new Vector2(_beam.x + (Mathf.PerlinNoise(now, 3) - .5f) * sway, _beam.y + (Mathf.PerlinNoise(7, now) - .5f) * sway);
        float across = 2 * Beam.Reach * radius;
        _shadePlace.sizeDelta = size;
        _shade.uvRect = new Rect(.5f - (size.x / 2 + at.x) / across, .5f - (size.y / 2 + at.y) / across, size.x / across, size.y / across);
    }

    private static Texture2D DrawBeam()
    {
        const int size = 256;
        var picture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        picture.SetPixelData(new Il2CppStructArray<byte>(Beam.Picture(size)), 0);
        picture.Apply(false, true);
        return picture;
    }

    /// <summary>The middle of the map on the screen.</summary>
    private Vector2 Origin { get; set; }

    public (float X, float Z) WorldAt(Vector2 pointer) => (_window.X + (pointer.x - Origin.x) / _scale, _window.Z + (pointer.y - Origin.y) / _scale);

    /// <returns>The button below the pointer, or null.</returns>
    public DeskButton? ButtonAt(Vector2 pointer)
    {
        Vector2 at = pointer - (Vector2)_edge.anchoredPosition - (Vector2)_desk.anchoredPosition;
        return Math.Abs(at.y) > Desk.Height / 2 ? null : _buttons.Find(entry => Math.Abs(at.x - entry.Button.X) <= entry.Button.Width / 2).Button;
    }

    /// <summary>The row of buttons, the pointer and the line of text.</summary>
    public void ShowDesk(Desk desk, bool shown, Vector2 pointer, string hint)
    {
        _pointed = default;
        if (shown)
        {
            _pointed = pointer;
        }

        Turn(_desk.gameObject, shown);
        Turn(_pointer.gameObject, shown);
        Turn(_hintStrip.gameObject, shown && hint.Length > 0);
        if (!shown)
        {
            return;
        }

        _desk.anchoredPosition = new Vector2(0, -_edge.sizeDelta.y / 2 + Border + Desk.Height / 2);
        _hintStrip.anchoredPosition = new Vector2(0, _edge.sizeDelta.y / 2 - Border - 13);
        _pointer.anchoredPosition = pointer;
        if (_hint.text != hint)
        {
            _hint.text = hint;
            _hintStrip.sizeDelta = new Vector2(_hint.GetPreferredValues(hint).x + 20, 26);
        }

        foreach ((DeskButton button, RawImage back, TextMeshProUGUI? text) in _buttons)
        {
            Color color = (desk.IsOn(button) ? new Color(.93f, .68f, .32f, 1) : Pale) * _signs;
            if (back.color != color)
            {
                back.color = color;
            }

            if (button.Press == Press.Keep && text is not null)
            {
                string word = desk.Keep ? "Kept for ever" : "This raid only";
                if (text.text != word)
                {
                    text.text = word;
                }
            }
        }
    }

    /// <param name="drawing">The line that is being drawn at this moment.</param>
    public void DrawMarks(MarkBook book, IReadOnlyList<float>? drawing, int colour)
    {
        Clear(_marks);
        foreach (Mark mark in book.Own.Concat(book.Others))
        {
            Color ink = Desk.Inks[mark.Colour];
            if (mark.Kind == (int)MarkKind.Line)
            {
                AddLine(mark.Points, ink);
            }

            if (mark.Kind != (int)MarkKind.Line)
            {
                Item item = AddIcon(_marks, _markLayer, Enum.Parse<IconKind>(((MarkKind)mark.Kind).ToString()), ink, mark.Points[0], mark.Points[1]);
                if (mark.By is { Length: > 0 } by)
                {
                    Name(item.Node, by, ink);
                }
            }
        }

        if (drawing is not null)
        {
            AddLine(drawing, Desk.Inks[colour]);
        }
    }

    /// <summary>Adds the newest piece of the line that is being drawn.</summary>
    public void DrawOn(IReadOnlyList<float> line, int colour) => AddPiece(line, line.Count - 2, Desk.Inks[colour]);

    public void DrawPlaces(IEnumerable<Place> places, bool taskNames)
    {
        Clear(_places);

        // Exits last, so that they lie on top.
        foreach (Place place in places.OrderBy(place => place.Icon switch { IconKind.Exit => 3, IconKind.Task => 2, IconKind.Passage => 1, _ => 0 }))
        {
            Color ink = place.Icon switch
            {
                IconKind.Exit => ExitInks[(int)place.State],
                IconKind.Task => TaskInk,
                IconKind.Passage => PassageInk,
                IconKind.Mines or IconKind.Sniper => DangerInk,
                _ => Ink,
            };
            Item item = AddIcon(_places, _placeLayer, place.Icon, ink, place.At.x, place.At.z, place.Small);

            // The other signs tell their name when the pen points at them.
            if (place.Icon == IconKind.Exit || (taskNames && place.Icon is IconKind.Task or IconKind.Passage))
            {
                Name(item.Node, place.Name.Length > 30 ? place.Name[..29] + "..." : place.Name, ink);
            }
        }
    }

    public void Hide()
    {
        _in = Large = 0;
        Turn(_root, false);
    }

    public void Destroy()
    {
        UnityEngine.Object.Destroy(_root);
        UnityEngine.Object.Destroy(_arrowPicture);
        UnityEngine.Object.Destroy(_beamPicture);
        if (_danger is not null)
        {
            UnityEngine.Object.Destroy(_danger);
        }

        _icons.Destroy();
        foreach (Texture2D? picture in _pictures)
        {
            if (picture is not null)
            {
                UnityEngine.Object.Destroy(picture);
            }
        }
    }

    /// <summary>The frame on the screen, from its middle.</summary>
    private static Rect Frame(float large, Settings settings)
    {
        float width = Wide * settings.Width.Value / 100, height = ScreenHeight * settings.Height.Value / 100;
        var side = new Rect(Wide / 2 - Margin - width, -height / 2, width, height);
        var full = new Rect(-Wide * FullHeight / 2, -ScreenHeight * FullHeight / 2, Wide * FullHeight, ScreenHeight * FullHeight);
        return new Rect(Mathf.Lerp(side.x, full.x, large), Mathf.Lerp(side.y, full.y, large), Mathf.Lerp(side.width, full.width, large), Mathf.Lerp(side.height, full.height, large));
    }

    /// <summary>The part of the frame for the map. A full map leaves room for the text above it and the buttons below it.</summary>
    private static Rect Inside(Rect frame, float large) =>
        new(frame.x + Border, frame.y + Border + DeskRoom * large, frame.width - 2 * Border, frame.height - 2 * Border - (DeskRoom + 26) * large);

    /// <summary>Lines and icons keep their size on the screen while the map below them grows.</summary>
    private void Fit(Item item)
    {
        if (item.Length < 0)
        {
            item.Node.localScale = new Vector3(1 / _scale, 1 / _scale, 1);
            Turn(item.Node.gameObject, !item.Small || IsClose);
        }
        else
        {
            item.Node.sizeDelta = new Vector2(item.Length + LineWidth * .8f / _scale, LineWidth / _scale);
        }
    }

    private void AddLine(IReadOnlyList<float> points, Color ink)
    {
        for (int i = 2; i < points.Count; i += 2)
        {
            AddPiece(points, i, ink);
        }
    }

    private void AddPiece(IReadOnlyList<float> points, int i, Color ink)
    {
        if (i < 2)
        {
            return;
        }

        var from = new Vector2(points[i - 2], points[i - 1]);
        var to = new Vector2(points[i], points[i + 1]);
        RectTransform node = Image("Line", _markLayer, ink, null, out _);
        node.anchoredPosition = (from + to) / 2;
        node.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        var item = new Item(node, (to - from).magnitude);
        _marks.Add(item);
        Fit(item);
    }

    private Item AddIcon(List<Item> items, RectTransform layer, IconKind kind, Color ink, float x, float z, bool small = false)
    {
        RectTransform node = Image(kind.ToString(), layer, _signs, _icons.Get(kind, ink), out _);
        node.anchoredPosition = new Vector2(x, z);
        node.sizeDelta = small || kind is IconKind.Mines or IconKind.Sniper ? new Vector2(SmallIcon, SmallIcon) : new Vector2(IconSize, IconSize);
        var item = new Item(node, -1, small);
        items.Add(item);
        Fit(item);
        return item;
    }

    /// <summary>Writes a name on a light strip to the right of an icon.</summary>
    private void Name(RectTransform icon, string name, Color ink)
    {
        RectTransform strip = Image("Strip", icon, new Color(Pale.r * _signs.r, Pale.g * _signs.g, Pale.b * _signs.b, .82f), null, out _);
        TextMeshProUGUI text = Label(strip, name, 15, ink, TextAlignmentOptions.Center, new Vector2(400, 20));
        float width = Math.Clamp(text.GetPreferredValues(name).x, 10, 360) + 10;
        Place(strip, new Vector2(IconSize / 2 + 2 + width / 2, 0), new Vector2(width, 19), Quaternion.identity);
    }

    private TextMeshProUGUI Label(Transform parent, string text, float size, Color color, TextAlignmentOptions align, Vector2 room)
    {
        RectTransform node = Node("Text", parent);
        node.sizeDelta = room;
        TextMeshProUGUI label = node.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null)
        {
            label.font = _font;
        }

        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.raycastTarget = false;
        label.richText = false;
        label.enableWordWrapping = false;
        label.text = text;
        return label;
    }

    private static void Clear(List<Item> items)
    {
        foreach (Item item in items)
        {
            UnityEngine.Object.Destroy(item.Node.gameObject);
        }

        items.Clear();
    }

    private static void Turn(GameObject thing, bool on)
    {
        if (thing.activeSelf != on)
        {
            thing.SetActive(on);
        }
    }

    private static void Place(RectTransform node, Vector2 at, Vector2 size, Quaternion turn)
    {
        node.anchoredPosition = at;
        node.sizeDelta = size;
        node.localRotation = turn;
    }

    private static RectTransform Node(string name, Transform parent)
    {
        var node = new GameObject(name, new Il2CppReferenceArray<Il2CppSystem.Type>([Il2CppType.Of<RectTransform>()]));
        RectTransform place = node.transform.Cast<RectTransform>();
        place.SetParent(parent, false);
        place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0.5f);
        return place;
    }

    private static RectTransform Image(string name, Transform parent, Color color, Texture2D? texture, out RawImage image)
    {
        RectTransform place = Node(name, parent);
        image = place.gameObject.AddComponent<RawImage>();
        image.color = color;
        image.raycastTarget = false;
        if (texture is not null)
        {
            image.texture = texture;
        }

        return place;
    }

    /// <summary>An arrow head in red ink with a dark outline, pointing up.</summary>
    private static Texture2D DrawArrow()
    {
        const int size = 64;
        var picture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Il2CppStructArray<Color32>(size * size);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // How far a point lies inside the two long sides and the notch at the back, in pixels.
                float dx = Mathf.Abs(x + 0.5f - size / 2f), inside = Mathf.Min((58 - y) * 0.39f - dx * 0.92f, (y - 8) * 0.86f - (size / 2f - 8 - dx) * 0.42f + 2);
                float red = Mathf.Clamp01(inside - 4), all = Mathf.Clamp01(inside);
                pixels[y * size + x] = new Color(Mathf.Lerp(0.15f, 0.72f, red), Mathf.Lerp(0.12f, 0.12f, red), Mathf.Lerp(0.1f, 0.1f, red), all);
            }
        }

        picture.SetPixels32(pixels);
        picture.Apply(false, true);
        return picture;
    }

    /// <param name="Length">Of a line in metres; below zero for an icon.</param>
    private sealed record Item(RectTransform Node, float Length, bool Small = false);
}
