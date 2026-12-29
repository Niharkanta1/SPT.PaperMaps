using System.Reflection;
using System.Text.Json;
using SPTushonka.Common.Http;

namespace PaperMaps;

/// <summary>
/// Shares marks with your squad in raids with Fika. It goes through the SPT server and not through Fika's own messages, because
/// a game without this mod would fail on a message that it does not know.
/// </summary>
internal sealed class Sharing(Action<string> warn)
{
    private const string Route = "/papermaps/share";
    private const float Often = 1.5f;
    private const float Seldom = 4;

    private static readonly PropertyInfo? RaidCode = Fika("RaidCode");
    private static readonly PropertyInfo? IsSinglePlayer = Fika("IsSinglePlayer");
    private Task<string>? _asked;
    private float _next;
    private long _version;
    private int _sent = -1;
    private int _sending;
    private bool _off;

    /// <summary>The raid that you share with others, or nothing.</summary>
    public static string? Raid
    {
        get
        {
            try
            {
                return RaidCode?.GetValue(null) is string { Length: > 0 } code && IsSinglePlayer?.GetValue(null) is not true ? code : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    public void EveryFrame(MarkBook book, string map, string name, bool open, float now)
    {
        if (_off)
        {
            return;
        }

        if (_asked is { IsCompleted: true } done)
        {
            _asked = null;
            _next = now + (open ? Often : Seldom);
            Read(done, book);
        }

        if (_asked is null && now >= _next && !_off)
        {
            if (Raid is not { } raid)
            {
                _next = now + Seldom;
                return;
            }

            _sending = book.OwnVersion;
            string question = JsonSerializer.Serialize(new ShareQuestion { Raid = $"{raid}-{map}", Name = name, Version = _version, Marks = _sending == _sent ? null : [.. book.Own] });
            _asked = Task.Run(() => RequestHandler.PostJson(Route, question));
        }
    }

    private void Read(Task<string> done, MarkBook book)
    {
        try
        {
            ShareAnswer answer = JsonSerializer.Deserialize<ShareAnswer>(done.GetAwaiter().GetResult())!;
            if (answer.Version <= 0)
            {
                throw new InvalidOperationException("the server gave no answer; is the server part of Paper Maps installed?");
            }

            _sent = answer.SendAgain ? -1 : _sending;
            _version = answer.Version;
            if (answer.Marks is { } marks)
            {
                book.ShowOthers(marks);
            }
        }
        catch (Exception error)
        {
            // Everything else on the map goes on. Asking again would only fill the log.
            _off = true;
            warn($"Marks are not shared in this raid: {error.Message}");
        }
    }

    private static PropertyInfo? Fika(string name) =>
        Array.Find(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name == "Fika.Core")?.GetType("Fika.Core.Main.Utils.FikaBackendUtils")?.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
}
