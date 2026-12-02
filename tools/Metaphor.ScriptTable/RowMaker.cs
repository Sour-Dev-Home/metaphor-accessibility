using System.Buffers.Binary;
using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.ScriptTable;

/// <summary>Turns a scene's message into a row: its speaker as <see cref="GameNames.Speaker"/> names them, its text
/// cleaned with the mod's rules for speech (<see cref="GameNames.Rules"/> and <see cref="GameTerms.Rules"/>, as the mod
/// composes them), and its voice clips. A name or term tag the mod can't fill here keeps its tag, so the table shows
/// what is missing rather than the stand-in word the mod would say.</summary>
internal sealed class RowMaker
{
    private static readonly TextCleanerRules Rules = GameNames.Rules.With(GameTerms.Rules);

    private static readonly Dictionary<string, string> TagsByKey =
        Rules.Placeholders.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    private readonly GameNames names;
    private readonly TextCleaner cleaner;
    private bool saidStandIn;

    public RowMaker(GameNames names, MessageFilePositions termFiles)
    {
        this.names = names;
        // Class, enemy and virtue tags say their names, as the dialogue's testing setting has them (#108).
        var terms = new GameTerms(termFiles, missing: (_, _) => saidStandIn = true, moreTerms: () => true);
        cleaner = new TextCleaner(Rules, (key, arguments) =>
        {
            saidStandIn = false;
            var value = names.Placeholder(key, arguments) ?? terms.Placeholder(key, arguments);
            return value is null || saidStandIn ? Tag(key, arguments) : value;
        });
    }

    private static string Tag(string key, string arguments) =>
        "<" + TagsByKey[key] + (arguments.Length == 0 ? "" : " " + arguments) + ">";

    public ScriptRow Row(string scene, string source, int order, string label, GameMessage? message, int? startFrame)
    {
        if (message is null)
        {
            return new(scene, source, order, label, null, null, null, startFrame, null);
        }
        var speaker = names.Speaker(message) is { } name ? cleaner.Clean(name) : "";
        var clips = VoiceClips.Clips(message.Text);
        return new(
            scene, source, order, label, message.SpeakerId, speaker.Length == 0 ? null : speaker, cleaner.Clean(message.Text),
            startFrame, clips.Count == 0 ? null : string.Join('|', clips));
    }
}

/// <summary>The game's character name table read from <c>CharaID.bin</c> on disk: a 16-byte header (<c>CHARA</c>, then
/// the entry count at <c>+0x8</c>) and <see cref="CharacterEntry.Size"/>-byte entries, the layout the game reads at
/// <c>[[0x2eebc18]+0x40]+0x10</c> (docs/raw-sources/game-names-static-2026-11-20.md; the file on disk checked in
/// docs/findings/event-and-scene-data-static.md). Offline there is no save: no story flag is set and no name was typed,
/// so each character goes by its default name.</summary>
internal sealed class CharacterTable(byte[]? file) : IGameNameMemory
{
    private const int HeaderSize = 0x10;

    public byte[]? CharacterEntry(int character)
    {
        if (file is null || file.Length < HeaderSize || !file.AsSpan().StartsWith("CHARA"u8) || character < 0 ||
            character >= BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(8)))
        {
            return null;
        }
        var at = HeaderSize + (long)character * Core.Messages.CharacterEntry.Size;
        return at + Core.Messages.CharacterEntry.Size <= file.Length
            ? file.AsSpan((int)at, Core.Messages.CharacterEntry.Size).ToArray()
            : null;
    }

    public int? FollowerCharacter(int follower) => null;

    public bool? StoryFlag(int flag) => false;

    public byte[]? TypedName(TypedName name) => null;
}
