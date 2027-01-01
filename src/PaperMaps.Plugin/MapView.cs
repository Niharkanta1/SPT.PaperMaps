using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PaperMaps;

/// <summary>What the map shows in this frame.</summary>
/// <param name="X">The middle, in metres on the sheet, like Z. Everything else is in places of the game.</param>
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
    private const float KillIcon = 19;
    private const float BodyIcon = 15;

    /// <summary>Signs at the edge: how far from it their middle is, and how far from each other they stand.</summary>
    private const float EdgeInset = 38;
    private const float EdgeGap = 50;

    /// <summary>Metres per unit of the screen. Below it, small signs have room.</summary>
    private const float CloseBelow = 0.45f;
    private const float LineWidth = 4;
    private const float ShotWidth = 1.6f;
    private const float ShotRim = 3.4f;

    /// <summary>Metres up or down at which somebody is on another floor and gets a faint sign.</summary>
    private const float OtherFloor = 3;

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
    private static readonly Color NameInk = new(.1f, .16f, .42f, 1);
    private static readonly Color DangerInk = new(.62f, .1f, .07f, 1);
    private static readonly Color PassageInk = new(.1f, .24f, .45f, 1);
    private static readonly Color TaskInk = new(.45f, .12f, .5f, 1);
    private static readonly Color AirdropInk = new(.02f, .36f, .42f, 1);

    private readonly MapSheets _sheets;
    private readonly Texture2D?[] _pictures;
    private readonly Icons _icons = new();
    private readonly GameObject _root;
    private readonly RectTransform _edge;
    private readonly RectTransform _map;
    private readonly RectTransform _layer;
    private readonly RectTransform _dangerLayer;
    private readonly RectTransform _nameLayer;
    private readonly RectTransform _markLayer;
    private readonly RectTransform _placeLayer;
    private readonly RectTransform _peopleLayer;
    private readonly RectTransform _shotLayer;
    private readonly List<(RectTransform Node, RawImage Rim, RectTransform Core, RawImage Colour)> _shots = [];
    private readonly RectTransform _edgeLayer;
    private readonly List<EdgeSign> _edgeSigns = [];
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
    private readonly Dictionary<int, PersonSign> _people = [];
    private readonly Texture2D _beamPicture = DrawBeam();
    private readonly List<Item> _marks = [];
    private readonly List<Item> _places = [];
    private readonly List<(PlaceName Name, RectTransform Node)> _names = [];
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

    public MapView(MapSheets sheets, Desk desk)
    {
        _sheets = sheets;
        _pictures = new Texture2D?[sheets.Images.Count];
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
        _nameLayer = Node("Names", _layer);
        _markLayer = Node("Marks", _layer);
        _placeLayer = Node("Places", _layer);
        _shotLayer = Node("Shots", _layer);
        _peopleLayer = Node("People", _layer);
        _edgeLayer = Node("Edge", _map);
        _arrowPicture = DrawArrow(ColourOf(PersonKinds.ColourOf(PersonKind.Friend, null)));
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
                text = Label(place, Words.Get(button.Text), 18, Ink, TextAlignmentOptions.Center, new Vector2(button.Width - 6, Desk.Height));
                text.enableAutoSizing = true;
                text.fontSizeMin = 9;
                text.fontSizeMax = 18;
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
        foreach (int id in _people.Keys.ToArray())
        {
            RemovePerson(id);
        }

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
            foreach (PersonSign sign in _people.Values)
            {
                Fit(sign.Item);
            }

            FitNames();
        }

        Turn(_arrow.gameObject, aim.ShowYou);
        _arrow.anchoredPosition = (OnSheet(aim.You.x, aim.You.z) - new Vector2(_window.X, _window.Z)) * _scale;
        _arrow.localRotation = Quaternion.Euler(0, 0, -_sheets.Heading(aim.Yaw));
        PointOutside(aim, settings.Directions.Value);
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

    /// <summary>Metres on the sheet.</summary>
    public Vector2 SheetAt(Vector2 pointer) => new Vector2(_window.X, _window.Z) + (pointer - Origin) / _scale;

    /// <summary>X and Z of the game.</summary>
    public (float X, float Z) WorldAt(Vector2 pointer)
    {
        Vector2 at = SheetAt(pointer);
        return _sheets.InWorld(at.x, at.y);
    }

    private Vector2 OnSheet(float x, float z)
    {
        (float right, float up) = _sheets.OnSheet(x, z);
        return new Vector2(right, up);
    }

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
                string word = Words.Get(desk.Keep ? "Kept forever" : "This raid only");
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
        MakeEdgeSigns(places);

        // Exits last, so that they lie on top.
        foreach (Place place in places.OrderBy(place => place.Icon switch { IconKind.Exit => 3, IconKind.Task => 2, IconKind.Passage => 1, _ => 0 }))
        {
            Color ink = place.Icon switch
            {
                IconKind.Exit => ExitInks[(int)place.State],
                IconKind.Task => TaskInk,
                IconKind.Passage => PassageInk,
                IconKind.Mines or IconKind.Sniper => DangerInk,
                IconKind.OwnKill or IconKind.Body => ColourOf(place.Colour),
                IconKind.Airdrop => AirdropInk,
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

    /// <summary>Moves the signs of everybody alive. Friends have an arrow and a name, bosses a crown and a name, their guards and other elites a small crown, all others a ring.</summary>
    /// <param name="height">Yours, in metres.</param>
    public void ShowPeople(IReadOnlyList<Person> people, float height)
    {
        foreach (int id in _people.Keys.Except(people.Select(person => person.Id)).ToArray())
        {
            RemovePerson(id);
        }

        foreach (Person person in people)
        {
            if (_people.TryGetValue(person.Id, out PersonSign? sign) && sign.Label != person.Label)
            {
                RemovePerson(person.Id);
                sign = null;
            }

            if (sign is null)
            {
                _people.Add(person.Id, sign = AddPerson(person));
            }

            sign.Item.Node.anchoredPosition = OnSheet(person.At.x, person.At.z);
            if (person.Sign is IconKind.Car || (person.Sign is null && person.Kind == PersonKind.Friend))
            {
                sign.Picture.rectTransform.localRotation = Quaternion.Euler(0, 0, -_sheets.Heading(person.Yaw));
            }

            float alpha = person.Sign is null ? Math.Abs(person.At.y - height) > OtherFloor ? .5f : 1 : person.Faint ? .6f : 1;
            if (sign.Picture.color.a != alpha)
            {
                sign.Picture.color = new Color(_signs.r, _signs.g, _signs.b, alpha);
            }
        }
    }

    /// <summary>Thin lines that fade, in the colour of whoever shot, with a dark rim. Call in every frame.</summary>
    /// <param name="height">Yours, in metres.</param>
    public void ShowShots(IReadOnlyList<Shot> shots, float height, float now)
    {
        while (_shots.Count < shots.Count)
        {
            RectTransform node = Image("Shot", _shotLayer, Color.clear, null, out RawImage rim);
            _shots.Add((node, rim, Image("Core", node, Color.clear, null, out RawImage colour), colour));
        }

        for (int i = 0; i < _shots.Count; i++)
        {
            (RectTransform node, RawImage rim, RectTransform core, RawImage colour) = _shots[i];
            Turn(node.gameObject, i < shots.Count);
            if (i >= shots.Count)
            {
                continue;
            }

            Shot shot = shots[i];
            float yaw = shot.Yaw * Mathf.Deg2Rad, alpha = Mathf.Clamp01(1 - (now - shot.Time) / Shots.Stay) * (Math.Abs(shot.Gun.y - height) > OtherFloor ? .5f : 1);
            node.anchoredPosition = OnSheet(shot.Gun.x + Mathf.Sin(yaw) * shot.Reach / 2, shot.Gun.z + Mathf.Cos(yaw) * shot.Reach / 2);
            node.localRotation = Quaternion.Euler(0, 0, 90 - _sheets.Heading(shot.Yaw));
            node.sizeDelta = new Vector2(shot.Reach, ShotRim / _scale);
            core.sizeDelta = new Vector2(shot.Reach, ShotWidth / _scale);
            Color ink = ColourOf(shot.Colour) * _signs;
            rim.color = new Color(.15f, .12f, .1f, alpha * .55f);
            colour.color = new Color(ink.r, ink.g, ink.b, alpha);
        }
    }

    private PersonSign AddPerson(Person person)
    {
        bool friend = person.Sign is null && person.Kind == PersonKind.Friend;
        Color ink = ColourOf(person.Colour);
        RectTransform node = Node("Person", _peopleLayer);

        // The name must not turn with the arrow, so the picture has a node of its own.
        RectTransform icon = Image("Icon", node, _signs, person.Sign is { } kind ? _icons.Get(kind, ink) : friend ? _arrowPicture : _icons.Get(person.Kind is PersonKind.Boss or PersonKind.Elite ? IconKind.Boss : IconKind.Person, ink, true), out RawImage picture);
        float size = person.Sign is not null ? IconSize : person.Kind is PersonKind.Friend or PersonKind.Boss ? 26 : SmallIcon;
        icon.sizeDelta = new Vector2(size, size);
        if (person.Label is { } label)
        {
            Name(node, label, Ink);
        }
        else if (person.Kind is PersonKind.Friend or PersonKind.Boss)
        {
            string name = friend ? PersonKinds.LastName(person.Name) : person.Name;
            Name(node, name.Length > 0 ? name : People.NameOf(person.Kind), Ink);
        }

        var item = new Item(node, -1);
        Fit(item);
        return new PersonSign(item, picture, person.Label);
    }

    private static Color ColourOf(int colour) => new((colour >> 16) / 255f, ((colour >> 8) & 255) / 255f, (colour & 255) / 255f, 1);

    private void RemovePerson(int id)
    {
        if (_people.Remove(id, out PersonSign? sign))
        {
            UnityEngine.Object.Destroy(sign.Item.Node.gameObject);
        }
    }

    /// <summary>One sign for each open exit and each task. A task with several places points at the nearest one.</summary>
    private void MakeEdgeSigns(IEnumerable<Place> places)
    {
        _edgeSigns.ForEach(sign => UnityEngine.Object.Destroy(sign.Node.gameObject));
        _edgeSigns.Clear();
        foreach (IGrouping<(IconKind Icon, string Name), Place> group in places.Where(place => place.Icon == IconKind.Task || place is { Icon: IconKind.Exit, State: ExitState.Open }).GroupBy(place => (place.Icon, place.Name)).OrderBy(group => group.Key.Icon))
        {
            Color ink = group.Key.Icon == IconKind.Exit ? ExitInks[(int)ExitState.Open] : TaskInk;
            RectTransform node = Node("Outside", _edgeLayer);
            RectTransform icon = Image("Icon", node, _signs, _icons.Get(group.Key.Icon, ink), out _);
            icon.sizeDelta = new Vector2(IconSize, IconSize);
            RectTransform arrow = Image("Arrow", node, _signs, _icons.Get(IconKind.Toward, ink), out _);
            arrow.sizeDelta = new Vector2(SmallIcon, SmallIcon);
            RectTransform strip = Image("Strip", node, new Color(Pale.r * _signs.r, Pale.g * _signs.g, Pale.b * _signs.b, .82f), null, out _);
            TextMeshProUGUI text = Label(strip, "", 14, ink, TextAlignmentOptions.Center, new Vector2(100, 18));
            Turn(node.gameObject, false);
            _edgeSigns.Add(new EdgeSign([.. group], node, arrow, strip, text));
        }
    }

    /// <summary>Exits and tasks outside the shown part stand at its edge and point at their place.</summary>
    private void PointOutside(MapAim aim, bool wanted)
    {
        float wide = _window.Width * _scale / 2, high = _window.Height * _scale / 2;
        (float X, float Y) you = aim.ShowYou ? OnMap(aim.You) : (0, 0);
        var outside = new List<(EdgeSign Sign, Place Place, (float X, float Y) To)>();
        foreach (EdgeSign sign in _edgeSigns)
        {
            Place? nearest = null;
            float least = float.MaxValue;
            foreach (Place place in sign.Places)
            {
                (float X, float Y) at = OnMap(place.At);
                if (Math.Abs(at.X) < wide - 8 && Math.Abs(at.Y) < high - 8)
                {
                    nearest = null;
                    break;
                }

                float far = new Vector2(at.X - you.X, at.Y - you.Y).sqrMagnitude;
                if (far < least)
                {
                    (nearest, least) = (place, far);
                }
            }

            sign.Shown = null;
            if (wanted && nearest is not null && wide > 2 * EdgeInset && high > 2 * EdgeInset)
            {
                outside.Add((sign, nearest, OnMap(nearest.At)));
            }
        }

        (wide, high) = (wide - EdgeInset, high - EdgeInset);
        (float X, float Y)?[] spots = EdgeSigns.Arrange([.. outside.Select(one => EdgeSigns.Cross(you, one.To, wide, high))], wide, high, EdgeGap);
        for (int i = 0; i < spots.Length; i++)
        {
            if (spots[i] is not { } spot)
            {
                continue;
            }

            (EdgeSign sign, Place place, (float X, float Y) to) = outside[i];
            sign.Shown = place;
            sign.Node.anchoredPosition = new Vector2(spot.X, spot.Y);
            float turn = EdgeSigns.Turn(spot, to);
            sign.Arrow.localRotation = Quaternion.Euler(0, 0, turn);
            sign.Arrow.anchoredPosition = (Vector2)(Quaternion.Euler(0, 0, turn) * new Vector3(0, 25, 0));

            // The distance stands on the side away from the arrow.
            sign.Strip.anchoredPosition = new Vector2(0, to.Y < spot.Y ? 24 : -24);
            int metres = aim.ShowYou ? EdgeSigns.Rounded(new Vector2(place.At.x - aim.You.x, place.At.z - aim.You.z).magnitude) : -1;
            Turn(sign.Strip.gameObject, metres >= 0);
            if (metres >= 0 && metres != sign.Metres)
            {
                sign.Metres = metres;
                sign.Text.text = $"{metres} m";
                sign.Strip.sizeDelta = new Vector2(sign.Text.GetPreferredValues(sign.Text.text).x + 8, 17);
            }
        }

        _edgeSigns.ForEach(sign => Turn(sign.Node.gameObject, sign.Shown is not null));
    }

    private (float X, float Y) OnMap(Vector3 at)
    {
        Vector2 place = (OnSheet(at.x, at.z) - new Vector2(_window.X, _window.Z)) * _scale;
        return (place.x, place.y);
    }

    /// <returns>The place outside the map whose sign at the edge is below the pointer, or null.</returns>
    public Place? OutsideAt(Vector2 pointer) => _edgeSigns.Find(sign => sign.Shown is not null && (sign.Node.anchoredPosition + Origin - pointer).sqrMagnitude < 22 * 22)?.Shown;

    /// <summary>Writes the names of places below all signs.</summary>
    public void DrawNames(IEnumerable<PlaceName> names)
    {
        _names.ForEach(entry => UnityEngine.Object.Destroy(entry.Node.gameObject));
        _names.Clear();
        foreach (PlaceName name in names.Select(_sheets.OnSheet))
        {
            float size = name.Size switch { 1 => 20, 2 => 16, _ => 13 };

            // Streets are written on the road itself, everything else on a slip of paper.
            Color paper = name.Street ? Color.clear : new Color(Pale.r * _signs.r, Pale.g * _signs.g, Pale.b * _signs.b, .78f);
            RectTransform slip = Image("Name", _nameLayer, paper, null, out _);
            string word = Words.Place(name.Name);
            TextMeshProUGUI text = Label(slip, word, size, NameInk, TextAlignmentOptions.Center, new Vector2(400, size + 6));
            Place(slip, new Vector2(name.X, name.Z), new Vector2(text.GetPreferredValues(word).x + 10, size + 5), Quaternion.Euler(0, 0, name.Turn));
            _names.Add((name, slip));
        }

        FitNames();
    }

    /// <summary>Names keep their size on the screen, and those without room are hidden.</summary>
    private void FitNames()
    {
        bool[] shown = PlaceNames.Choose([.. _names.Select(entry => entry.Name)], [.. _names.Select(entry => (entry.Node.sizeDelta.x, entry.Node.sizeDelta.y))], MetresPerUnit);
        for (int i = 0; i < shown.Length; i++)
        {
            _names[i].Node.localScale = new Vector3(1 / _scale, 1 / _scale, 1);
            Turn(_names[i].Node.gameObject, shown[i]);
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

        Vector2 from = OnSheet(points[i - 2], points[i - 1]), to = OnSheet(points[i], points[i + 1]);
        RectTransform node = Image("Line", _markLayer, ink, null, out _);
        node.anchoredPosition = (from + to) / 2;
        node.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        var item = new Item(node, (to - from).magnitude);
        _marks.Add(item);
        Fit(item);
    }

    private Item AddIcon(List<Item> items, RectTransform layer, IconKind kind, Color ink, float x, float z, bool small = false)
    {
        RectTransform node = Image(kind.ToString(), layer, _signs, _icons.Get(kind, ink, kind is IconKind.OwnKill or IconKind.Body), out _);
        node.anchoredPosition = OnSheet(x, z);
        float size = kind switch
        {
            IconKind.OwnKill => KillIcon,
            IconKind.Body => BodyIcon,
            IconKind.Mines or IconKind.Sniper => SmallIcon,
            _ => small ? SmallIcon : IconSize,
        };
        node.sizeDelta = new Vector2(size, size);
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

    /// <summary>An arrow head with a dark outline, pointing up.</summary>
    private static Texture2D DrawArrow(Color ink)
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
                pixels[y * size + x] = new Color(Mathf.Lerp(0.15f, ink.r, red), Mathf.Lerp(0.12f, ink.g, red), Mathf.Lerp(0.1f, ink.b, red), all);
            }
        }

        picture.SetPixels32(pixels);
        picture.Apply(false, true);
        return picture;
    }

    /// <summary>A sign at the edge for an exit or a task.</summary>
    private sealed record EdgeSign(Place[] Places, RectTransform Node, RectTransform Arrow, RectTransform Strip, TextMeshProUGUI Text)
    {
        public Place? Shown { get; set; }

        public int Metres { get; set; } = -1;
    }

    private sealed record PersonSign(Item Item, RawImage Picture, string? Label);

    /// <param name="Length">Of a line in metres; below zero for an icon.</param>
    private sealed record Item(RectTransform Node, float Length, bool Small = false);
}
