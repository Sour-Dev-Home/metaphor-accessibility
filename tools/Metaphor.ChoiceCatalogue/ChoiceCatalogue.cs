using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Metaphor.ChoiceCatalogue;

/// <summary>One choice of the catalogue (#1946): its message id and file, its option count, the scripts that name it at
/// a call, the event scenes whose timeline puts it up, how many scripts hold its label at no call read, the routes and
/// number of sessions that saw it, and its status. Ids and counts only, never game text.</summary>
public sealed record Choice(
    string Id, string File, int Options, IReadOnlyList<ScriptSite> Scripts, IReadOnlyList<string> Events,
    int ScriptConstants, IReadOnlyList<ChoiceRoute> Seen, int Sessions, ChoiceStatus Status)
{
    /// <summary>Every route it is known to take: its script calls', its event timelines' and its sessions'.</summary>
    [JsonIgnore]
    public IReadOnlyList<ChoiceRoute> Routes =>
    [
        .. Scripts.Select(s => s.Call == ScriptChoiceSites.Confirm ? ChoiceRoute.YesNo : ChoiceRoute.ScriptSelect)
            .Concat(Events.Count > 0 ? [ChoiceRoute.ReplyWindow] : [])
            .Concat(Seen).Distinct().Order(),
    ];
}

/// <summary>The catalogue as committed: the build and language, how many sessions were counted (null when none were),
/// the calls that ask for a choice by number, the event choice commands whose line has no message, the choices, and
/// the scripts that hold the calls by number and those calls' status (#1952).
/// </summary>
public sealed record Catalogue(
    int Issue, string GameBuild, string Language, int? Sessions, int SelectByIdCalls, int EventChoicesWithoutMessage,
    IReadOnlyList<Choice> Choices, IReadOnlyList<string>? SelectByIdScripts = null,
    ChoiceStatus SelectByIdStatus = ChoiceStatus.Unknown)
{
    /// <summary>Where it lives, from the repository root.</summary>
    public const string RelativePath = "data/choices/choices.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The same catalogue with each choice's status as <paramref name="routes"/> gives it.</summary>
    public Catalogue WithStatuses(ChoiceRoutes routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        return this with
        {
            Choices = [.. Choices.Select(c => c with { Status = routes.Status(c.Routes) })],
            SelectByIdStatus = routes.ByNumberStatus(SelectByIdCalls),
        };
    }

    /// <summary>The JSON as written: the fields, then one choice a line, so a diff shows the choices that changed.
    /// </summary>
    public string Write()
    {
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        var text = new StringBuilder("{\n");
        text.Append(invariant, $"  \"issue\": {Issue},\n");
        text.Append(invariant, $"  \"gameBuild\": {JsonSerializer.Serialize(GameBuild)},\n");
        text.Append(invariant, $"  \"language\": {JsonSerializer.Serialize(Language)},\n");
        text.Append(invariant, $"  \"sessions\": {(Sessions is { } s ? s.ToString(invariant) : "null")},\n");
        text.Append(invariant, $"  \"selectByIdCalls\": {SelectByIdCalls},\n");
        text.Append(invariant, $"  \"selectByIdScripts\": {JsonSerializer.Serialize(SelectByIdScripts ?? [])},\n");
        text.Append(invariant, $"  \"selectByIdStatus\": {JsonSerializer.Serialize(SelectByIdStatus, Json)},\n");
        text.Append(invariant, $"  \"eventChoicesWithoutMessage\": {EventChoicesWithoutMessage},\n");
        text.Append("  \"choices\": [\n");
        for (var i = 0; i < Choices.Count; i++)
        {
            text.Append("    ").Append(JsonSerializer.Serialize(Choices[i], Json)).Append(i + 1 < Choices.Count ? ",\n" : "\n");
        }
        return text.Append("  ]\n}\n").ToString();
    }

    /// <summary>The catalogue <paramref name="json"/> holds, or null when it isn't one.</summary>
    public static Catalogue? Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            return JsonSerializer.Deserialize<Catalogue>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
