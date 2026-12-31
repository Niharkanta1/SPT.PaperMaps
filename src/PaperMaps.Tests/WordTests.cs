using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace PaperMaps.Tests;

public sealed class WordTests : IDisposable
{
    /// <summary>Brands and marks that are the same in every language.</summary>
    private static readonly string[] Brands =
    [
        "Adik", "Big Red", "Bilbo coffee", "Boots 4 Life", "Brutal", "Burger Spot", "Capital Insight", "Concordia", "Dino Clothes", "Elemental Global", "Emercom", "Empire", "Family Mart", "Fusion", "German",
        "Goshan", "Hive", "IDEA", "K1", "K2", "K3", "K4", "K5", "K6", "Kiba", "Koener", "LERM Expo", "LexOs", "Mantis", "Nakatani", "Nikita", "Nortex", "OLI", "Papillon", "Prestigio cafe", "Rasmussen", "Skyside",
        "Sparja Express", "Sparja store", "Spiel", "Sushi", "Tarbank", "Tarkovstar", "Techlight", "Telespot", "Teppakot", "TerraGroup", "Texho", "Top Brand", "Trend", "Zubr",
    ];

    private static readonly string Root = FindRoot();
    private static readonly string Folder = Path.Combine(Root, "languages");

    public void Dispose() => Words.Load(Folder, null);

    [Theory]
    [InlineData("ge", "Weißer Springer", "Lagerhaus 4")]
    [InlineData("ru", "Белый конь", "Склад 4")]
    [InlineData("ch", "白马", "4号仓库")]
    [InlineData("es-mx", "Caballo blanco", "Almacén 4")]
    [InlineData("en", "White Knight", "Warehouse 4")]
    [InlineData("xx", "White Knight", "Warehouse 4")]
    [InlineData("../ru", "White Knight", "Warehouse 4")]
    [InlineData(null, "White Knight", "Warehouse 4")]
    public void Names_follow_the_language_of_the_game(string? language, string knight, string warehouse)
    {
        Words.Load(Folder, language);
        Assert.Equal(knight, Words.Place("White Knight"));
        Assert.Equal(warehouse, Words.Place("Warehouse 4"));
        Assert.Equal("Big Red", Words.Place("Big Red"));
        Assert.Equal("TerraGroup", Words.Place("TerraGroup"));
    }

    [Fact]
    public void Every_language_has_every_text_with_its_gaps()
    {
        Dictionary<string, Dictionary<string, string>> all = Directory.GetFiles(Folder, "*.json").ToDictionary(file => Path.GetFileNameWithoutExtension(file), file => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))!);
        Assert.Equal(18, all.Count);
        string[] needed = [.. UsedInCode().Concat(all["ge"].Keys).Distinct()];
        foreach ((string language, Dictionary<string, string> words) in all)
        {
            Assert.All(needed, text => Assert.True(words.ContainsKey(text), $"{language} lacks \"{text}\""));
            Assert.All(words, pair => Assert.True(pair.Value.Trim().Length > 0 && pair.Value.Contains("{0}") == pair.Key.Contains("{0}"), $"{language}: {pair.Key}"));
        }
    }

    [Fact]
    public void Every_place_has_a_translation_or_is_a_brand()
    {
        Words.Load(Folder, "ru");
        foreach (string file in Directory.GetFiles(Path.Combine(Root, "labels"), "*.json"))
        {
            Assert.All(PlaceNames.Load(file), place => Assert.True(Brands.Contains(place.Name) || Words.Place(place.Name) != place.Name, $"{place.Name} in {file}"));
        }
    }

    /// <summary>Every text that the code hands to the translation, and those of the buttons.</summary>
    private static IEnumerable<string> UsedInCode()
    {
        string[] files = Directory.GetFiles(Path.Combine(Root, "src", "PaperMaps.Plugin"), "*.cs");
        return files.SelectMany(file => Regex.Matches(File.ReadAllText(file), "Words\\.(?:Get|With)\\((?:desk\\.Keep \\? )?\"([^\"]+)\"(?: : \"([^\"]+)\")?")).SelectMany(match => match.Groups.Cast<Group>().Skip(1).Where(group => group.Success).Select(group => group.Value))
            .Concat(["Move", "Draw", "Erase", "Undo", "Find me"]);
    }

    private static string FindRoot()
    {
        string root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "languages")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        return root;
    }
}
