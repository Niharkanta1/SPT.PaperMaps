using System.Text.Json;

namespace PaperMaps;

/// <summary>
/// The words of this mod in the language of the game. The files in "languages" are named like the languages of the game and lead from the
/// English words to the others, so a word without a translation stays English.
/// </summary>
public static class Words
{
    private static readonly JsonSerializerOptions Options = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static Dictionary<string, string> _known = [];

    /// <param name="language">As the game names it, such as "ge" or "es-mx". Without a file of its own, "es-mx" gets "es".</param>
    public static void Load(string folder, string? language)
    {
        _known = [];
        if (language is not { Length: > 0 } || language.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return;
        }

        string file = Path.Combine(folder, language + ".json");
        if (!File.Exists(file))
        {
            file = Path.Combine(folder, language.Split('-')[0] + ".json");
        }

        if (File.Exists(file))
        {
            _known = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file), Options) ?? [];
        }
    }

    public static string Get(string english) => _known.TryGetValue(english, out string? word) && word is { Length: > 0 } ? word : english;

    /// <param name="english">With {0} where the part stands.</param>
    public static string With(string english, string part) => Get(english).Replace("{0}", part);

    /// <summary>The name of a place. "Warehouse 4" is found as "Warehouse {0}".</summary>
    public static string Place(string english)
    {
        if (_known.ContainsKey(english) || english.LastIndexOf(' ') is not (> 0 and var space))
        {
            return Get(english);
        }

        string kind = english[..space] + " {0}";
        return _known.ContainsKey(kind) ? With(kind, english[(space + 1)..]) : english;
    }
}
