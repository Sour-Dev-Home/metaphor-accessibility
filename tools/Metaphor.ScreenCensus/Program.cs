using System.Globalization;
using System.Security.Cryptography;
using Metaphor.Core;
using Metaphor.Features.Menus;
using Metaphor.ScreenCensus;

// The screen census (#1917): every UI screen class in the exe's type information, marked against the mod, written to
// docs/contributors/reference/screen-census.md. Run from the repository root. Without --sessions, the page's session
// counts are kept. Reads the exe on disk only (AGENTS.md rule 5), and only a known build (rule 2).
var exe = Environment.GetEnvironmentVariable("METAPHOR_GAME_EXE");
string? sessionsRoot = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--exe" when i + 1 < args.Length:
            exe = args[++i];
            break;
        case "--sessions" when i + 1 < args.Length:
            sessionsRoot = args[++i];
            break;
        default:
            Console.Error.WriteLine($"usage: {CensusPage.Regenerate}");
            return 2;
    }
}
if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
{
    Console.Error.WriteLine("no game exe: pass --exe or set METAPHOR_GAME_EXE");
    return 2;
}
var root = Environment.CurrentDirectory;
var source = Path.Combine(root, "src");
if (!Directory.Exists(source))
{
    Console.Error.WriteLine("run from the repository root: no src/ here");
    return 2;
}

var image = File.ReadAllBytes(exe);
var sha = Convert.ToHexStringLower(SHA256.HashData(image));
if (!KnownGameBuilds.All.Any(b => b.Sha256 == sha))
{
    Console.Error.WriteLine($"the exe is build {sha[..8]}, which is not in known-game-builds.json: nothing written");
    return 1;
}

var mod = ModScreens.Load(source);
var classes = TypeInfo.Classes(image, "@ui@app");
var screens = ScreenClasses.Of(classes, mod.VoicedClasses);
var page = Path.Combine(root, CensusPage.RelativePath);

int? sessions;
IReadOnlyDictionary<string, int> seen;
if (sessionsRoot is not null)
{
    (var counted, seen) = SessionSightings.Count(sessionsRoot);
    sessions = counted;
}
else if (File.Exists(page))
{
    var (rows, kept) = CensusPage.Parse(File.ReadAllText(page));
    sessions = kept;
    seen = rows.Where(r => r.Row?.Seen is not null).ToDictionary(r => r.Row!.Class, r => r.Row!.Seen!.Value, StringComparer.Ordinal);
}
else
{
    sessions = null;
    seen = new Dictionary<string, int>();
}

var census = screens.Select(screen =>
{
    var (status, evidence) = mod.Of(screen.Type.Name);
    var typeInformation = string.Create(CultureInfo.InvariantCulture,
        $"{(screen.Choice ? "choice" : "other")}, vtable 0x{screen.Type.VtableRva:x}");
    int? count = sessions is null ? null : seen.GetValueOrDefault(screen.Type.Name);
    return new CensusRow(screen.Type.Name, status, evidence, typeInformation, count);
}).ToList();
var madeUp = KnownScreens.All.Select(s => s.ScreenClass).Where(c => !c.Contains('@', StringComparison.Ordinal)).Distinct();
var missing = mod.VoicedClasses.Where(c => census.All(r => r.Class != c)).ToList();
foreach (var name in missing)
{
    Console.Error.WriteLine($"warning: {name} is spoken by the mod but has no type information in this exe");
}

File.WriteAllText(page, CensusPage.Render(census, sha[..8], sessions, madeUp));
Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
    $"wrote {CensusPage.RelativePath}: {census.Count} screen classes, {census.Count(r => r.Status == ScreenStatus.Voiced)} voiced, {census.Count(r => r.Status == ScreenStatus.Partly)} partly, {census.Count(r => r.Status == ScreenStatus.Unhandled)} unhandled"));
return missing.Count == 0 ? 0 : 1;
