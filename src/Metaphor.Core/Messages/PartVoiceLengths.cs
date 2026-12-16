using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Messages;

/// <summary>The field barks' clip lengths (#1091): each cue name in <c>partvoice.acb</c> to its <c>CueTable</c>
/// <c>Length</c> in milliseconds. The lip-sync length word is text-timed for these clips, longer than the clip by 1.04 to
/// 21.9 times (docs/findings/lip-sync-length-word.md, game build 548ddc95…), so the voice hold times a bark by this
/// instead. Read from the <c>@UTF</c> tables only, as <c>tools/Metaphor.BgmCues</c> reads them
/// (docs/raw-sources/cri-acb-cue-tables-2026-12-05.md); no audio is read.</summary>
public static class PartVoiceLengths
{
    /// <summary>The largest archive read; <c>partvoice.acb</c> is 1,768,832 bytes in both languages on build 548ddc95…
    /// (<c>tools/Metaphor.CpkExtract -- list base.cpk partvoice</c>, 2026-12-05).</summary>
    public const int MaxSize = 16 * 1024 * 1024;

    // A cue whose Length is 0xFFFFFFFF loops (docs/findings/bgm-cue-table-static.md, inferred there).
    private const long Endless = 0xFFFFFFFF;

    /// <summary>The archive's path in <c>base.cpk</c> for the voice language, or null when it isn't known. Both paths are
    /// in the listing above; that the Japanese voice plays from <c>JP/</c> is [NEEDS VERIFICATION], and a wrong path only
    /// leaves the length word in place.</summary>
    public static string? PathFor(VoiceLanguage language) => language switch
    {
        VoiceLanguage.English => "EN/sound/partvoice.acb",
        VoiceLanguage.Japanese => "JP/sound/partvoice.acb",
        _ => null,
    };

    /// <summary>Each named cue's length in milliseconds, or null when the bytes aren't an ACB with a cue table. A cue
    /// that loops (length 0xFFFFFFFF) or has no name is left out.</summary>
    public static IReadOnlyDictionary<string, int>? Read(byte[] acb)
    {
        ArgumentNullException.ThrowIfNull(acb);
        if (UtfTable.Parse(acb) is not { } header || Sub(header, "CueTable") is not { } cues ||
            Sub(header, "CueNameTable") is not { } names)
        {
            return null;
        }
        var lengths = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var row = 0; row < names.RowCount; row++)
        {
            if (names.Number(row, "CueIndex") is { } index && index < cues.RowCount &&
                names.Text(row, "CueName") is { Length: > 0 } name &&
                cues.Number((int)index, "Length") is { } length and >= 0 and < Endless and <= int.MaxValue)
            {
                lengths.TryAdd(name, (int)length);
            }
        }
        return lengths.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static UtfTable? Sub(UtfTable header, string name) =>
        header.Data(0, name) is { Length: > 0 } bytes ? UtfTable.Parse(bytes) : null;
}

/// <summary>The bark lengths once they have loaded, read from the player's own archive off the game's thread, as the
/// equipment tables are (<see cref="Menus.EquipmentTableSource"/>), one read per voice language, started by the first
/// line that asks.</summary>
public sealed class PartVoiceLengthSource
{
    private readonly Func<Stream> open;
    private readonly Action<string> log;
    // Where the read runs; the thread pool when null.
    private readonly TaskScheduler? background;
    private readonly Lock gate = new();
    private readonly Dictionary<VoiceLanguage, Task<IReadOnlyDictionary<string, int>?>> reads = [];

    /// <summary>Reads from the archive <paramref name="open"/> opens, read-only, telling <paramref name="log"/> what came
    /// of it: a line naming no folder.</summary>
    public PartVoiceLengthSource(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        this.open = open;
        this.log = log;
        this.background = background;
    }

    /// <summary>What <paramref name="message"/> (as the game stores it, VOICE tags and all) says of its voice: no clip,
    /// or its longest clip's length when every clip is a bark the archive names, or no length while the archive loads
    /// and for any other clip (an event voice, whose length word is its clip's). Every line asks, so the read starts on
    /// the first line shown. The longest clip, not their sum, because each clip restarts the clock
    /// (<c>VoicePlayByName</c> stops the playing voice first, docs/findings/event-start-and-voice-end-signals.md);
    /// whether a line's clips play one after another is [NEEDS VERIFICATION].</summary>
    public LineClip Clip(VoiceLanguage language, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var lengths = Lengths(language);
        var clips = VoiceClips.Clips(message);
        if (clips.Count == 0)
        {
            return new(Voiced: false, Milliseconds: null);
        }
        if (lengths is null)
        {
            return new(Voiced: true, Milliseconds: null);
        }
        var longest = 0;
        foreach (var clip in clips)
        {
            if (!lengths.TryGetValue(clip, out var length))
            {
                return new(Voiced: true, Milliseconds: null);
            }
            longest = Math.Max(longest, length);
        }
        return new(Voiced: true, Milliseconds: longest);
    }

    private IReadOnlyDictionary<string, int>? Lengths(VoiceLanguage language)
    {
        if (PartVoiceLengths.PathFor(language) is not { } path)
        {
            return null;
        }
        Task<IReadOnlyDictionary<string, int>?> read;
        lock (gate)
        {
            if (!reads.TryGetValue(language, out read!))
            {
                read = BackgroundLoad.Run(background, () => Load(path));
                reads[language] = read;
            }
        }
        return read.IsCompletedSuccessfully ? read.Result : null;
    }

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves the lengths unknown; it must not reach the game.")]
    private IReadOnlyDictionary<string, int>? Load(string path)
    {
        var timer = StepTimer.Start();
        try
        {
            using var archive = open();
            var file = CpkArchive.Lookup(archive, path, PartVoiceLengths.MaxSize);
            if (file.Bytes is not { } bytes)
            {
                log($"bark lengths: {Path.GetFileName(path)} {file.Status}");
                return null;
            }
            if (PartVoiceLengths.Read(bytes) is not { } lengths)
            {
                log($"bark lengths: {Path.GetFileName(path)} has no cue table");
                return null;
            }
            log($"bark lengths: {lengths.Count} cues {StepTimer.Took(timer)}");
            return lengths;
        }
        catch (Exception e)
        {
            log($"bark lengths: can't read the archive: {e.GetType().Name}");
            return null;
        }
    }
}
