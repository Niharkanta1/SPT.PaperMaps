using BepInEx.Logging;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace PaperMaps;

/// <summary>Loads the sheets before a raid starts, follows the keys and the mouse, and tells the view what to show.</summary>
internal sealed class MapInRaid(Settings settings, string maps, string labels, string languages, string notes, ManualLogSource log)
{
    private const float RoofReach = 80;
    private const float LookEvery = 0.4f;
    private const float ReadPlacesEvery = 3;
    private const float ReadPeopleEvery = 0.1f;
    private const float NearMetres = 260;
    private const float ZoomStep = 1.4f;
    private const float WheelStep = 1.2f;

    /// <summary>A map can be made a little smaller than the frame, so its edge can be seen.</summary>
    private const float Smallest = 1.15f;

    /// <summary>Lengths on the screen, in units of the view.</summary>
    private const float PieceLength = 5;
    private const float Reach = 20;

    private readonly MapState _state = new();
    private readonly Desk _desk = new();
    private IntPtr _world;
    private MapSheets? _sheets;
    private MapView? _view;
    private MarkBook _book = new();
    private Places? _places;
    private Landmarks? _landmarks;
    private People? _people;
    private Shots? _shots;
    private Vehicles? _vehicles;
    private List<Person> _persons = [];
    private float _nextPeople;
    private Sharing? _sharing;
    private List<Place> _shown = [];
    private List<PlaceName> _names = [];
    private (int Sheet, bool Shown)? _drawnNames;
    private string _folder = "";
    private string _map = "";
    private bool _broken;
    private float _nextLook;
    private float _nextPlaces;
    private int _drawnMarks = -1;
    private int _savedMarks;
    private string _drawnPlaces = "";
    private int _sheet;
    private int _wanted;
    private float _side = NearMetres;
    private float _full = float.MaxValue;

    /// <summary>In metres on the sheet.</summary>
    private Vector2? _centre;
    private Vector2 _pointer;
    private List<float>? _line;
    private bool _dragging;

    public void EveryFrame()
    {
        if (_broken)
        {
            return;
        }

        try
        {
            Run();
        }
        catch (Exception error)
        {
            _broken = true;
            log.LogError($"The map is off until the game starts again: {error}");
            Leave();
        }
    }

    private void Run()
    {
        GameWorld? world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
        if (world == null || world.Pointer != _world)
        {
            if (_world != IntPtr.Zero)
            {
                Leave();
            }

            if (world == null || world.LocationId is not { Length: > 0 } place)
            {
                return;
            }

            _world = world.Pointer;
            Enter(place);
        }

        if (_sheets is null || _view is null)
        {
            return;
        }

        // Reading a picture takes a moment, so it happens while the raid still loads: one per frame.
        if (_view.LoadNext(_folder, _sheets))
        {
            return;
        }

        bool ready = Singleton<AbstractGame>.Instantiated && Singleton<AbstractGame>.Instance is { } game && game != null && game.Status == GameStatus.Started;
        Player? you = ready ? world!.MainPlayer : null;
        if (you == null || you.HealthController is not { IsAlive: true })
        {
            _state.Close();
            _view.Hide();
            _shots?.Watch(false, Time.unscaledTime);
            Controls.Held = false;
            return;
        }

        _landmarks?.Step();
        if (_landmarks?.Ready is { } danger)
        {
            _view.LayDanger(danger, _sheets);
            _landmarks.Taken();
        }

        Follow(world!, you);
        FollowKeys();
        _sharing?.EveryFrame(_book, _map, you.Profile?.CorrectedNickname ?? Words.Get("Teammate"), _state.Size != MapSize.Closed, Time.unscaledTime);
        if (_view.Slide(_state.Size, settings.Seconds.Value, Time.unscaledDeltaTime))
        {
            Show(world!, you, _sheets, _view);
        }

        if (_savedMarks != _book.KeptVersion && _line is null)
        {
            SaveMarks();
        }
    }

    private void FollowKeys()
    {
        MapSize before = _state.Size;

        // A free cursor means the inventory, the menu or the console is open.
        if (Cursor.visible || Controls.Escaped)
        {
            _state.Close();
        }
        else if (Input.GetKeyDown(settings.Key.Value))
        {
            _state.Tap(Time.unscaledTime);
        }

        Controls.Escaped = false;
        if (before != _state.Size)
        {
            EndLine();
            _dragging = false;
            _nextPlaces = 0;
            if (_state.Size == MapSize.Full)
            {
                _centre = null;
                _pointer = Vector2.zero;
            }
        }

        Controls.Held = _state.Size == MapSize.Full && settings.Mouse.Value && Controls.Ready;
    }

    private void Show(GameWorld world, Player you, MapSheets sheets, MapView view)
    {
        Vector3 at = you.Position;
        ChooseSheet(at);
        string hint = "";
        if (_state.Size != MapSize.Closed)
        {
            ZoomWithKeys(sheets, view);
        }

        if (Controls.Held && view.Large >= 1)
        {
            hint = UseMouse(sheets, view, at);
        }

        // Both sizes have their own zoom and middle. While one changes into the other, they are mixed.
        float side = Limit(sheets, view, false, _side), full = Limit(sheets, view, true, _full), large = Mathf.SmoothStep(0, 1, view.Large);
        Vector2 yours = OnSheet(sheets, at), middle = Vector2.Lerp(yours, _centre ?? yours, large);
        view.Show(sheets, new MapAim(_sheet, middle.x, middle.y, Mathf.Exp(Mathf.Lerp(Mathf.Log(side), Mathf.Log(full), large)), at, you.Rotation.x, settings.ShowYou.Value), settings);
        view.ShowDesk(_desk, Controls.Held && view.Large > 0.6f, _pointer, hint);

        if (view.Darken(HowDark(world), settings.Lamp.Value))
        {
            _drawnMarks = -1;
            _drawnPlaces = "";
            _drawnNames = null;
            _nextPlaces = 0;
        }

        ReadPlaces(world, you, view);
        ShowPeople(world, at.y, view);
        view.ShowShots(_shots?.Read(Time.unscaledTime) ?? [], at.y, Time.unscaledTime);
        if (_drawnNames != (_sheet, settings.Names.Value))
        {
            _drawnNames = (_sheet, settings.Names.Value);
            view.DrawNames(_names.Where(name => settings.Names.Value && name.IsOn(sheets.Images[_sheet].Floor)));
        }

        if (_drawnMarks != _book.Version)
        {
            _drawnMarks = _book.Version;
            view.DrawMarks(_book, _line, _desk.Colour);
        }
    }

    private void Follow(GameWorld world, Player you)
    {
        try
        {
            _people?.Watch(world, you, Time.unscaledTime);
            _shots?.Watch(_state.Size != MapSize.Closed, Time.unscaledTime);
        }
        catch (Exception error)
        {
            LosePeople(error);
        }
    }

    private void ShowPeople(GameWorld world, float height, MapView view)
    {
        if ((_people is null && _vehicles is null) || Time.unscaledTime < _nextPeople)
        {
            return;
        }

        _nextPeople = Time.unscaledTime + ReadPeopleEvery;
        try
        {
            _persons = _people?.Read() ?? [];
        }
        catch (Exception error)
        {
            LosePeople(error);
        }

        try
        {
            _vehicles?.AddTo(_persons, world, Time.unscaledTime);
        }
        catch (Exception error)
        {
            LoseVehicles(error);
        }

        view.ShowPeople(_persons, height);
    }

    private void LoseVehicles(Exception error)
    {
        _vehicles = null;
        log.LogWarning($"The BTR and the train are off in this raid: {error}");
    }

    private void LosePeople(Exception error)
    {
        CloseShots();
        _people = null;
        _persons = [];
        _view?.ShowPeople(_persons, 0);
        log.LogWarning($"People, bodies and airdrops are off in this raid: {error}");
    }

    private void CloseShots()
    {
        try
        {
            _shots?.Close();
        }
        catch (Exception error)
        {
            log.LogWarning($"Listening to shots did not end cleanly: {error.Message}");
        }

        _shots = null;
    }

    private void ReadPlaces(GameWorld world, Player you, MapView view)
    {
        if (_places is null || Time.unscaledTime < _nextPlaces)
        {
            return;
        }

        _nextPlaces = Time.unscaledTime + ReadPlacesEvery;
        _shown = _places.Read(world, you, settings.Exits.Value, settings.Tasks.Value);
        try
        {
            _landmarks?.AddTo(_shown, you, Time.unscaledTime);
        }
        catch (Exception error)
        {
            _landmarks = null;
            log.LogWarning($"Doors and signs are off in this raid: {error}");
        }

        try
        {
            _people?.AddTo(_shown, world);
        }
        catch (Exception error)
        {
            LosePeople(error);
        }

        try
        {
            _vehicles?.AddTo(_shown, world);
        }
        catch (Exception error)
        {
            LoseVehicles(error);
        }

        bool names = _state.Size == MapSize.Full;
        string all = names + string.Join('|', _shown.Select(place => FormattableString.Invariant($"{place.Icon};{place.Name};{place.State};{place.At.x:F0};{place.At.z:F0}")));
        if (all != _drawnPlaces)
        {
            _drawnPlaces = all;
            view.DrawPlaces(_shown, names);
        }
    }

    /// <summary>The cursor of the game stays hidden and locked; the map moves a pointer of its own.</summary>
    /// <returns>The line of text above the map.</returns>
    private string UseMouse(MapSheets sheets, MapView view, Vector3 you)
    {
        Vector2 moved = MouseMoved() * settings.Speed.Value;
        float wide = MapView.Wide / 2 - 4;
        _pointer = new Vector2(Mathf.Clamp(_pointer.x + moved.x, -wide, wide), Mathf.Clamp(_pointer.y + moved.y, -536, 536));
        DeskButton? button = view.ButtonAt(_pointer);
        (float x, float z) = view.WorldAt(_pointer);
        float wheel = Input.mouseScrollDelta.y;
        if (wheel != 0)
        {
            // What lies below the pointer stays there.
            float before = view.MetresPerUnit;
            _centre ??= OnSheet(sheets, you);
            float old = Limit(sheets, view, true, _full);
            _full = Limit(sheets, view, true, old * Mathf.Pow(WheelStep, -wheel));
            MapWindow window = sheets.Around(_centre.Value.x, _centre.Value.y, Ratio(true), old);
            float k = _full / old;
            Vector2 below = view.SheetAt(_pointer);
            _centre = below + (new Vector2(window.X, window.Z) - below) * k;
            KeepInside(sheets);
        }

        if (Input.GetMouseButtonDown(0) && button is not null)
        {
            Push(button, sheets, view);
        }
        else if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2) || (Input.GetMouseButtonDown(0) && _desk.Tool == Tool.Move))
        {
            _dragging = true;
        }
        else if (Input.GetMouseButtonDown(0) && _desk.Tool == Tool.Line)
        {
            _line = [x, z];
        }
        else if (Input.GetMouseButtonDown(0) && _desk.Tool != Tool.Erase)
        {
            if (!_book.Add(Desk.KindOf(_desk.Tool), _desk.Colour, [x, z], _desk.Keep))
            {
                return Words.Get("The map is full. Erase something first.");
            }
        }

        if (_desk.Tool == Tool.Erase && Input.GetMouseButton(0) && button is null)
        {
            _book.Erase(x, z, Reach * view.MetresPerUnit);
        }

        if (_line is not null)
        {
            Draw(view, x, z);
        }

        _dragging &= Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2);
        if (_dragging && moved != Vector2.zero)
        {
            _centre = (_centre ?? OnSheet(sheets, you)) - moved * view.MetresPerUnit;
            KeepInside(sheets);
        }

        return Hint(button, x, z, view);
    }

    private void Draw(MapView view, float x, float z)
    {
        float dx = x - _line![^2], dz = z - _line[^1];
        if (MathF.Sqrt(dx * dx + dz * dz) >= PieceLength * view.MetresPerUnit)
        {
            _line.Add(x);
            _line.Add(z);
            view.DrawOn(_line, _desk.Colour);
        }

        if (!Input.GetMouseButton(0))
        {
            EndLine();
        }
    }

    private void EndLine()
    {
        if (_line is { Count: >= 4 } line && _view is not null)
        {
            _book.Add(MarkKind.Line, _desk.Colour, Pen.Simplify(line, 1.5f * _view.MetresPerUnit), _desk.Keep);
            _drawnMarks = -1;
        }

        _line = null;
    }

    private void Push(DeskButton button, MapSheets sheets, MapView view)
    {
        switch (button.Press)
        {
            case Press.Tool:
                _desk.Tool = (Tool)button.Value;
                break;
            case Press.Colour:
                _desk.Colour = button.Value;
                break;
            case Press.Keep:
                _desk.Keep = !_desk.Keep;
                break;
            case Press.Undo:
                _book.Undo();
                break;
            case Press.Centre:
                _centre = null;
                break;
            default:
                _full = Limit(sheets, view, true, Limit(sheets, view, true, _full) * (button.Press == Press.Closer ? 1 / ZoomStep : ZoomStep));
                break;
        }
    }

    private string Hint(DeskButton? button, float x, float z, MapView view)
    {
        if (button is not null)
        {
            return button.Press switch
            {
                Press.Tool => (Tool)button.Value switch
                {
                    Tool.Move => Words.Get("Move the map. The right mouse button always does that, the wheel zooms."),
                    Tool.Line => Words.Get("Draw a line: hold the left mouse button."),
                    Tool.Cross => Words.Get("Put a cross."),
                    Tool.Danger => Words.Get("Mark a danger."),
                    Tool.Loot => Words.Get("Mark loot."),
                    Tool.Meet => Words.Get("Mark a place to meet."),
                    Tool.Watch => Words.Get("Mark a place to watch."),
                    _ => Words.Get("Erase your own marks: hold the left mouse button."),
                },
                Press.Colour => Words.Get("The color of your next marks."),
                Press.Keep => _desk.Keep ? Words.Get("Your next marks are still there in later raids.") : Words.Get("Your next marks are gone after this raid."),
                Press.Undo => Words.Get("Take away your last mark of this raid."),
                Press.Centre => Words.Get("Show the place where you are."),
                _ => Words.Get("Zoom. The wheel does that too."),
            };
        }

        float reach = Reach * view.MetresPerUnit;
        IEnumerable<Place> people = _persons.Select(person => person.Sign is { } sign ? new Place(sign, person.Name, person.Detail ?? "", person.At) : new Place(IconKind.Person, person.Name.Length > 0 ? person.Name : People.NameOf(person.Kind), person.Name.Length > 0 ? People.NameOf(person.Kind) : "", person.At));
        Place? near = view.OutsideAt(_pointer) ?? _shown.Concat(people).Where(place => (!place.Small || view.IsClose) && new Vector2(place.At.x - x, place.At.z - z).magnitude < reach).MinBy(place => new Vector2(place.At.x - x, place.At.z - z).magnitude);
        string text = near is null ? Sharing.Raid is null ? "" : Words.Get("Your squad sees your marks.") : near.Detail.Length > 0 ? $"{near.Name}: {near.Detail}" : near.Name;
        return text.Replace('\n', ' ') is { Length: > 150 } long1 ? long1[..149] + "..." : text.Replace('\n', ' ');
    }

    /// <summary>In units of the view. Some settings of the game give movement only through the axes.</summary>
    private static Vector2 MouseMoved()
    {
        Vector3 pixels = Input.mousePositionDelta;
        if (pixels.x == 0 && pixels.y == 0)
        {
            try
            {
                // An axis counts a pixel as a twentieth.
                pixels = new Vector3(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"), 0) * 20;
            }
            catch (Exception)
            {
                return Vector2.zero;
            }
        }

        return new Vector2(pixels.x, pixels.y) * (1080f / Math.Max(Screen.height, 1));
    }

    private void Enter(string place)
    {
        _map = MapSheets.FolderOf(place);
        _folder = Path.Combine(maps, _map);
        _sheets = MapSheets.Load(_folder);
        _side = NearMetres;
        _full = float.MaxValue;
        _sheet = _wanted = 0;
        _centre = null;
        if (_sheets is null)
        {
            if (!place.Equals("hideout", StringComparison.OrdinalIgnoreCase))
            {
                log.LogInfo($"There is no paper map of {place} yet.");
            }

            return;
        }

        LoadWords();
        _view = new MapView(_sheets, _desk);
        _book = new MarkBook();
        _drawnMarks = -1;
        _drawnPlaces = "";
        _savedMarks = 0;
        _places = new Places(text => log.LogWarning(text));
        _landmarks = new Landmarks(_sheets, settings, text => log.LogWarning(text));
        _people = new People(settings);
        _shots = new Shots(_people, settings, text => log.LogWarning(text));
        _vehicles = new Vehicles(settings, text => log.LogInfo(text));
        _sharing = settings.Share.Value ? new Sharing(text => log.LogWarning(text)) : null;
        LoadNames();
        LoadMarks();
    }

    /// <summary>The game chooses the fonts for its own language, so only that one and English can always be read.</summary>
    private void LoadWords()
    {
        string? language = null;
        try
        {
            language = settings.Language.Value == MapLanguage.English ? null : EFT.LocalizationManager.Instance?.Culture;
            Words.Load(languages, language);
        }
        catch (Exception error)
        {
            log.LogWarning($"The map stays English, because the words of \"{language}\" could not be read: {error.Message}");
        }
    }

    private void LoadNames()
    {
        _drawnNames = null;
        _names = [];
        try
        {
            _names = PlaceNames.Load(Path.Combine(labels, _map + ".json"));
        }
        catch (Exception error)
        {
            log.LogWarning($"The names of places on {_map} could not be read: {error.Message}");
        }
    }

    private string NotesFile => Path.Combine(notes, _map + ".json");

    private void LoadMarks()
    {
        try
        {
            if (File.Exists(NotesFile))
            {
                _book.Load(File.ReadAllText(NotesFile));
            }
        }
        catch (Exception error)
        {
            // The next kept mark would replace the file, so it is put aside.
            log.LogWarning($"Your marks in {NotesFile} could not be read and were put aside: {error.Message}");
            File.Move(NotesFile, NotesFile + ".broken", true);
        }
    }

    private void SaveMarks()
    {
        _savedMarks = _book.KeptVersion;
        try
        {
            Directory.CreateDirectory(notes);
            File.WriteAllText(NotesFile + ".new", _book.Save());
            File.Move(NotesFile + ".new", NotesFile, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            log.LogWarning($"Your marks could not be saved: {error.Message}");
        }
    }

    private void Leave()
    {
        Controls.Held = false;
        _world = IntPtr.Zero;
        _sheets = null;
        _line = null;
        _places = null;
        _landmarks = null;
        CloseShots();
        _people = null;
        _vehicles = null;
        _persons = [];
        _sharing = null;
        _shown = [];
        _state.Close();
        _view?.Destroy();
        _view = null;
    }

    private float Ratio(bool full)
    {
        Vector2 inner = MapView.Inner(full, settings);
        return inner.x / inner.y;
    }

    private float Limit(MapSheets sheets, MapView view, bool full, float metres)
    {
        Vector2 inner = MapView.Inner(full, settings);
        float whole = sheets.Whole(inner.x / inner.y);

        // Until somebody zooms, a full map shows everything.
        return metres == float.MaxValue ? whole : Mathf.Clamp(metres, Math.Min(view.Nearest(inner.y), whole), whole * Smallest);
    }

    private static Vector2 OnSheet(MapSheets sheets, Vector3 at)
    {
        (float x, float z) = sheets.OnSheet(at.x, at.z);
        return new Vector2(x, z);
    }

    private void KeepInside(MapSheets sheets) => _centre = new Vector2(
        Mathf.Clamp(_centre!.Value.x, sheets.MinX, sheets.MinX + sheets.Width), Mathf.Clamp(_centre.Value.y, sheets.MinZ, sheets.MinZ + sheets.Height));

    private void ZoomWithKeys(MapSheets sheets, MapView view)
    {
        float step = Input.GetKeyDown(settings.Closer.Value) ? 1 / ZoomStep : Input.GetKeyDown(settings.Farther.Value) ? ZoomStep : 1;
        bool full = _state.Size == MapSize.Full;
        if (step != 1)
        {
            ref float metres = ref full ? ref _full : ref _side;
            metres = Limit(sheets, view, full, Limit(sheets, view, full, metres) * step);
        }
    }

    private float HowDark(GameWorld world)
    {
        if (settings.Night.Value != NightColours.AtNight)
        {
            return settings.Night.Value == NightColours.Always ? 1 : 0;
        }

        return world.GameDateTime is { } clock ? Night.Of(world.LocationId, (float)clock.Calculate().TimeOfDay.TotalHours) : 0;
    }

    /// <summary>Changes the sheet only when two looks agree, so a doorway or stairs do not make it flicker.</summary>
    private void ChooseSheet(Vector3 at)
    {
        if (Time.unscaledTime < _nextLook)
        {
            return;
        }

        _nextLook = Time.unscaledTime + LookEvery;
        bool roof = settings.Floors.Value && Physics.Raycast(at + Vector3.up * 2.2f, Vector3.up, RoofReach, LayersMaskController.HighPolyWithTerrainMask.value);
        int best = _sheets!.Best(at.x, at.z, at.y, roof);
        if (best == _wanted)
        {
            _sheet = best;
        }

        _wanted = best;
    }
}
