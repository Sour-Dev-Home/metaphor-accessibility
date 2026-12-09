using Metaphor.Core;

namespace Metaphor.FieldGeometry;

/// <summary>Reads an archive's files with how each came out (<see cref="CpkFile"/>), keeping what it read: one field's
/// files are fetched with a single table-of-contents read (<see cref="Prefetch"/>), and <see cref="Forget"/> drops
/// all but the small files other fields read again (their arrival points). For the one-pass world model (#1869).
/// </summary>
/// <param name="lookupMany">Reads a set of paths at once; every path is a key of its result.</param>
public sealed class ArchiveCache(Func<IReadOnlyList<string>, IReadOnlyDictionary<string, CpkFile>> lookupMany)
{
    /// <summary>Files up to this size stay across <see cref="Forget"/>.</summary>
    public const int KeptSize = 256 * 1024;

    private readonly Dictionary<string, CpkFile> files = new(StringComparer.Ordinal);

    /// <summary>A cache over the archive in <paramref name="archive"/>, reading files up to <paramref name="maxSize"/>.
    /// </summary>
    public static ArchiveCache Of(Stream archive, int maxSize) =>
        new(paths => CpkArchive.LookupMany(archive, paths, maxSize));

    /// <summary>Reads <paramref name="paths"/> not yet read, in one pass over the table of contents.</summary>
    public void Prefetch(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var wanted = paths.Where(p => !files.ContainsKey(p)).Distinct(StringComparer.Ordinal).ToList();
        if (wanted.Count == 0)
        {
            return;
        }
        foreach (var (path, file) in lookupMany(wanted))
        {
            files[path] = file;
        }
    }

    /// <summary>The file at <paramref name="path"/> and how it came out, reading it if it isn't kept.</summary>
    public CpkFile Lookup(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Prefetch([path]);
        return files[path];
    }

    /// <summary>The bytes at <paramref name="path"/>, or null when it wasn't read.</summary>
    public byte[]? Read(string path) => Lookup(path).Bytes;

    /// <summary>Drops every kept file over <see cref="KeptSize"/>.</summary>
    public void Forget()
    {
        foreach (var path in files.Where(f => f.Value.Bytes is { Length: > KeptSize }).Select(f => f.Key).ToList())
        {
            files.Remove(path);
        }
    }
}
