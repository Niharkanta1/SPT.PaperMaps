using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Utils;

namespace PaperMaps.Server;

public sealed record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.deadwolf.papermaps";

    public string Name { get; init; } = "DeadW0Lf-PaperMaps";

    public string Author { get; init; } = "DeadW0Lf";

    public List<string>? Contributors { get; init; }

    public SemanticVersioning.Version Version { get; init; } = new("0.3.3");

    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");

    public List<string>? Incompatibilities { get; init; }

    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }

    public string? Url { get; init; } = "https://github.com/Niharkanta1/SPT.PaperMaps";

    public string License { get; init; } = "MIT";

    public bool HasPrepatcher { get; init; }
}

public sealed class ServerQuestion : ShareQuestion, IRequestData;

/// <summary>Passes the marks of each player on to their squad.</summary>
[Injectable]
public sealed class ShareRouter(JsonUtil json) : StaticRouter(json,
[
    new RouteAction<ServerQuestion>("/papermaps/share", (_, question, session, _, _) => ValueTask.FromResult(JsonSerializer.Serialize(Open.Ask(session.ToString(), question)))),
])
{
    private static readonly Boards Open = new(() => DateTime.UtcNow);
}
