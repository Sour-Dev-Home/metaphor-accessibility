using Metaphor.Core;

namespace Metaphor.ScriptTable;

/// <summary>The game's files by archive path (<c>DIR/NAME</c>, forward slashes, as <c>base.cpk</c> names them).
/// </summary>
public interface IGameFiles
{
    /// <summary>Every file's path.</summary>
    IReadOnlyCollection<string> Paths { get; }

    /// <summary>The bytes of each of <paramref name="paths"/> that could be read; one that couldn't is left out.</summary>
    IReadOnlyDictionary<string, byte[]> Read(IReadOnlyCollection<string> paths);
}

/// <summary>The files of an extracted folder, laid out as the archive names them (what <c>Metaphor.CpkExtract</c>
/// writes).</summary>
public sealed class FolderGameFiles : IGameFiles
{
    private readonly string root;

    public FolderGameFiles(string root)
    {
        this.root = Path.GetFullPath(root);
        files = Directory.EnumerateFiles(this.root, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(this.root, file).Replace('\\', '/'))
            .ToHashSet(StringComparer.Ordinal);
    }

    private readonly HashSet<string> files;

    public IReadOnlyCollection<string> Paths => files;

    public IReadOnlyDictionary<string, byte[]> Read(IReadOnlyCollection<string> paths) =>
        paths.Where(files.Contains).ToDictionary(path => path, path => File.ReadAllBytes(Path.Combine(root, path)));
}

/// <summary>The files of the game's <c>base.cpk</c>, opened read-only; compressed files aren't read.</summary>
public sealed class CpkGameFiles : IGameFiles, IDisposable
{
    // The largest file read: event files are under a megabyte; this keeps a damaged size from asking for gigabytes.
    private const int MaxFileSize = 64 * 1024 * 1024;

    private readonly FileStream archive;

    private CpkGameFiles(FileStream archive, IReadOnlyCollection<string> paths)
    {
        this.archive = archive;
        Paths = paths;
    }

    /// <summary>The archive at <paramref name="file"/>, or null when it isn't one this reads.</summary>
    public static CpkGameFiles? Open(string file)
    {
        var archive = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (CpkArchive.List(archive) is not { } entries)
        {
            archive.Dispose();
            return null;
        }
        return new(archive, [.. entries.Select(entry => entry.Path)]);
    }

    public IReadOnlyCollection<string> Paths { get; }

    public IReadOnlyDictionary<string, byte[]> Read(IReadOnlyCollection<string> paths) =>
        CpkArchive.LookupMany(archive, paths, MaxFileSize)
            .Where(found => found.Value.Bytes is not null)
            .ToDictionary(found => found.Key, found => found.Value.Bytes!);

    public void Dispose() => archive.Dispose();
}
