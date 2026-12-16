using System.Security.Cryptography;
using Metaphor.Core;
using Metaphor.FieldWalk;

namespace Metaphor.Replay;

/// <summary>What a replay needs besides the recording (#1991): the data files the mod ships and the game's archive. The
/// live run read both, outside the recording: without them a replay has no skill costs, objectives, tutorial titles or
/// wall tones, and its lines differ for that alone. The mod writes logs into its folder, so a replay gets a folder of its
/// own holding a copy of the data, deleted when done: never a deployed mod's.</summary>
public sealed class ReplayInputs : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("metaphor-replay-");

    /// <param name="modFolder">The folder whose <c>data</c> to use; the tool's own, this build's, when null.</param>
    /// <param name="archive">The game's <c>base.cpk</c>; the one beside <c>METAPHOR_GAME_EXE</c> when null.</param>
    /// <param name="environment">Reads an environment variable.</param>
    /// <param name="recordedGame">The SHA-256 of the game the recording was made on, or null when it has none.</param>
    public ReplayInputs(string? modFolder, string? archive, Func<string, string?> environment, string? recordedGame = null)
    {
        var data = new DirectoryInfo(Path.Combine(modFolder ?? AppContext.BaseDirectory, "data"));
        if (data.Exists)
        {
            foreach (var file in data.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                var copy = Path.Combine(folder.FullName, "data", Path.GetRelativePath(data.FullName, file.FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                file.CopyTo(copy);
            }
        }
        var game = archive is null ? GameArchive.Find(environment)
            : File.Exists(archive) ? new GameArchive(archive) : null;
        Options = new ReplayOptions { ModFolder = folder.FullName, OpenArchive = game is null ? null : game.Open };
        Missing =
        [
            .. data.Exists ? Array.Empty<string>() : ["the mod's data folder"],
            .. game is null ? ["the game's archive (set METAPHOR_GAME_EXE or pass --archive <base.cpk>)"] : Array.Empty<string>(),
            .. game is not null && !Readable(game) ? ["a readable archive: the one found isn't a game archive"] : Array.Empty<string>(),
            .. game is not null && recordedGame is not null && BuildBeside(game.Path) != recordedGame
                ? ["an archive known to be of the recording's game build: the METAPHOR.exe beside it is another's or missing"]
                : Array.Empty<string>(),
        ];
    }

    private static bool Readable(GameArchive game)
    {
        using var stream = game.Open();
        return CpkArchive.Lookup(stream, "-", 1).Status != CpkFileStatus.Unreadable;
    }

    // The SHA-256 of the game's exe in the archive's folder, or null when there is none to tell by.
    private static string? BuildBeside(string archive)
    {
        var exe = Path.Combine(Path.GetDirectoryName(archive) ?? "", "METAPHOR.exe");
        if (!File.Exists(exe))
        {
            return null;
        }
        using var stream = File.OpenRead(exe);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>The replay's options.</summary>
    public ReplayOptions Options { get; }

    /// <summary>What wasn't found: a replay without it proves nothing, whatever it said.</summary>
    public IReadOnlyList<string> Missing { get; }

    /// <summary>Deletes the replay's own folder.</summary>
    public void Dispose()
    {
        try
        {
            folder.Delete(recursive: true);
        }
        catch (IOException)
        {
            // A log the replayed mod still holds open; the system's temporary folder is cleaned anyway.
        }
    }
}
