using System.Buffers.Binary;
using Metaphor.Core;

namespace Metaphor.BgmCues;

/// <summary>One waveform a cue plays: its ids in the wave banks (null when the column holds 65535), whether it is
/// streamed from the <c>.awb</c>, its format, and its loop points in samples when the ACB has them.</summary>
public sealed record BgmWave(
    int Index, int? StreamAwbId, int? MemoryAwbId, int Streaming, int Channels, int SampleRate, long Samples,
    int LoopFlag, long? LoopStart, long? LoopEnd);

/// <summary>A beat-sync row a cue's sequence names: tempo, beats per bar, the beat's note value, and the span in
/// samples it covers.</summary>
public sealed record BeatSync(float Bpm, int BeatsPerBar, int BeatUnit, long StartSample, long EndSample);

/// <summary>One cue of the sheet: its id (what <c>criAtomExPlayer_SetCueId</c> takes), its row, its name, its length
/// in milliseconds (null when the ACB says 0xFFFFFFFF, a cue that loops), what it references, the waveforms it reaches
/// and its beat sync, if any.</summary>
public sealed record BgmCue(
    long CueId, int CueIndex, string? Name, long? LengthMs, int ReferenceType, IReadOnlyList<BgmWave> Waves, BeatSync? Beat);

/// <summary>Reads the cue sheet of a CRI ACB (<c>COMMON/sound/bgm.acb</c>) from its <c>@UTF</c> tables only: the
/// header row nests every table in a data column. The walk from a cue to its waveforms follows vgmstream's
/// <c>src/meta/acb.c</c> (github.com/vgmstream/vgmstream, ISC-style licence, commit 977457a7; our own code, none
/// copied; docs/raw-sources/cri-acb-cue-tables-2026-12-05.md, CREDITS.md): Cue to Waveform, Synth or Sequence;
/// Synth's <c>ReferenceItems</c> and a track's note-on commands name the next object. No audio is read.</summary>
public static class AcbCueReader
{
    private const int Waveform = 1;
    private const int Synth = 2;
    private const int Sequence = 3;
    private const long None = 0xFFFF;
    private const long Endless = 0xFFFFFFFF;
    // vgmstream's command codes for a note-on that names a Synth or Sequence ("noteOn", "noteOnWithNo").
    private const int NoteOn = 2000;
    private const int NoteOnWithNo = 2003;
    // Our inference, not from a source: in bgm.acb (build 548ddc95) 19 sequence commands carry code 113 with
    // 00 01 then an index 0..18, and BeatSyncInfoTable has 19 rows (docs/findings/bgm-cue-table-static.md).
    private const int BeatSyncLink = 113;
    // Synths can nest; vgmstream stops past 3. A cycle in damaged tables stops here too.
    private const int MaxDepth = 8;

    /// <summary>Every cue in the sheet, in the cue table's order, or null when the bytes aren't an ACB with a cue
    /// table.</summary>
    public static IReadOnlyList<BgmCue>? Read(byte[] acb)
    {
        ArgumentNullException.ThrowIfNull(acb);
        if (UtfTable.Parse(acb) is not { } header || Sub(header, "CueTable") is not { } cues)
        {
            return null;
        }
        var sheet = new Sheet(header);
        var names = new Dictionary<long, string>();
        if (Sub(header, "CueNameTable") is { } nameTable)
        {
            for (var row = 0; row < nameTable.RowCount; row++)
            {
                if (nameTable.Number(row, "CueIndex") is { } index && nameTable.Text(row, "CueName") is { } name)
                {
                    names.TryAdd(index, name);
                }
            }
        }
        var result = new List<BgmCue>(cues.RowCount);
        for (var row = 0; row < cues.RowCount; row++)
        {
            var type = (int)(cues.Number(row, "ReferenceType") ?? 0);
            var target = (int)(cues.Number(row, "ReferenceIndex") ?? None);
            var waves = new List<BgmWave>();
            sheet.Walk(type, target, waves, new HashSet<(int, int)>(), 0);
            var length = cues.Number(row, "Length");
            result.Add(new(
                cues.Number(row, "CueId") ?? row,
                row,
                names.GetValueOrDefault(row),
                length is null or Endless ? null : length,
                type,
                waves,
                type == Sequence ? sheet.Beat(target) : null));
        }
        return result;
    }

    /// <summary>The <c>(code, payload)</c> pairs of a CRI command list: a 16-bit code, an 8-bit size, then that many
    /// bytes, all big-endian (vgmstream's <c>load_acb_command_tlvs</c>). A record that runs past the end stops the
    /// list.</summary>
    public static IEnumerable<(int Code, byte[] Payload)> Commands(byte[] command)
    {
        ArgumentNullException.ThrowIfNull(command);
        for (var at = 0; at + 3 <= command.Length;)
        {
            int code = BinaryPrimitives.ReadUInt16BigEndian(command.AsSpan(at));
            var size = command[at + 2];
            if (at + 3 + size > command.Length)
            {
                yield break;
            }
            yield return (code, command[(at + 3)..(at + 3 + size)]);
            at += 3 + size;
        }
    }

    private static UtfTable? Sub(UtfTable header, string name) =>
        header.Data(0, name) is { Length: > 0 } bytes ? UtfTable.Parse(bytes) : null;

    private static IEnumerable<int> Shorts(byte[]? bytes)
    {
        for (var at = 0; bytes is not null && at + 2 <= bytes.Length; at += 2)
        {
            yield return BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(at));
        }
    }

    private static int? Id(UtfTable table, int row, string column) =>
        table.Number(row, column) is { } id and not None ? (int)id : null;

    private sealed class Sheet(UtfTable header)
    {
        private readonly UtfTable? waveforms = Sub(header, "WaveformTable");
        private readonly UtfTable? extensions = Sub(header, "WaveformExtensionDataTable");
        private readonly UtfTable? synths = Sub(header, "SynthTable");
        private readonly UtfTable? sequences = Sub(header, "SequenceTable");
        private readonly UtfTable? tracks = Sub(header, "TrackTable");
        // Newer sheets name it TrackEventTable, older ones CommandTable (vgmstream).
        private readonly UtfTable? events = Sub(header, "TrackEventTable") ?? Sub(header, "CommandTable");
        private readonly UtfTable? sequenceCommands = Sub(header, "SeqCommandTable");
        private readonly UtfTable? beats = Sub(header, "BeatSyncInfoTable");

        public void Walk(int type, int index, List<BgmWave> waves, HashSet<(int, int)> seen, int depth)
        {
            if (depth > MaxDepth || !seen.Add((type, index)))
            {
                return;
            }
            switch (type)
            {
                case Waveform when Wave(index) is { } wave:
                    waves.Add(wave);
                    break;
                case Synth when synths is not null && index < synths.RowCount:
                    var items = synths.Data(index, "ReferenceItems") ?? [];
                    for (var at = 0; at + 4 <= items.Length; at += 4)
                    {
                        Walk(BinaryPrimitives.ReadUInt16BigEndian(items.AsSpan(at)),
                            BinaryPrimitives.ReadUInt16BigEndian(items.AsSpan(at + 2)), waves, seen, depth + 1);
                    }
                    break;
                case Sequence when sequences is not null && index < sequences.RowCount:
                    foreach (var track in Shorts(sequences.Data(index, "TrackIndex")))
                    {
                        WalkTrack(track, waves, seen, depth + 1);
                    }
                    break;
            }
        }

        public BeatSync? Beat(int sequence)
        {
            if (sequences is null || beats is null || sequenceCommands is null ||
                sequences.Number(sequence, "CommandIndex") is not { } command ||
                sequenceCommands.Data((int)Math.Min(command, int.MaxValue), "Command") is not { } bytes)
            {
                return null;
            }
            foreach (var (code, payload) in Commands(bytes))
            {
                if (code == BeatSyncLink && payload.Length == 4)
                {
                    var row = BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(2));
                    if (beats.Real(row, "Bpm") is { } bpm)
                    {
                        return new(bpm, (int)(beats.Number(row, "NumBeats") ?? 0), (int)(beats.Number(row, "BeatDenominator") ?? 0),
                            beats.Number(row, "StartSample") ?? 0, beats.Number(row, "EndSample") ?? 0);
                    }
                }
            }
            return null;
        }

        private void WalkTrack(int track, List<BgmWave> waves, HashSet<(int, int)> seen, int depth)
        {
            if (tracks is null || events is null || Id(tracks, track, "EventIndex") is not { } eventIndex ||
                events.Data(eventIndex, "Command") is not { } command)
            {
                return;
            }
            foreach (var (code, payload) in Commands(command))
            {
                if ((code is NoteOn or NoteOnWithNo) && payload.Length >= 4)
                {
                    Walk(BinaryPrimitives.ReadUInt16BigEndian(payload), BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(2)),
                        waves, seen, depth);
                }
            }
        }

        private BgmWave? Wave(int index)
        {
            if (waveforms is null || index >= waveforms.RowCount)
            {
                return null;
            }
            long? loopStart = null, loopEnd = null;
            if (extensions is not null && Id(waveforms, index, "ExtensionData") is { } extension)
            {
                loopStart = extensions.Number(extension, "LoopStart");
                loopEnd = extensions.Number(extension, "LoopEnd");
            }
            return new(
                index,
                Id(waveforms, index, "StreamAwbId"),
                Id(waveforms, index, "MemoryAwbId") ?? Id(waveforms, index, "Id"),
                (int)(waveforms.Number(index, "Streaming") ?? 0),
                (int)(waveforms.Number(index, "NumChannels") ?? 0),
                (int)(waveforms.Number(index, "SamplingRate") ?? 0),
                waveforms.Number(index, "NumSamples") ?? 0,
                (int)(waveforms.Number(index, "LoopFlag") ?? 0),
                loopStart,
                loopEnd);
        }
    }
}
