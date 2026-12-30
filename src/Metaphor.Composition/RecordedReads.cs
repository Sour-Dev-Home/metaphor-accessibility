using System.Buffers.Binary;
using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Composition;

/// <summary>The hook layer's game reads with each value passing through a read boundary (#1872, ADR 0035): recording
/// in dev mode, answering from a recording in a replay. Every member of every read interface is forwarded here, its
/// defaults included, so a read can't slip past; <c>RecordedReadsTests</c> checks each is. The archive, the pad's
/// motors, the background scheduler (#1871) and the timers aren't reads of game state and pass as they are; each
/// timer's firing is an event (<see cref="RecordedTimers"/>). The speech backend's state is read here too
/// (#1872).</summary>
public static class RecordedReads
{
    /// <summary><paramref name="reads"/> with every read through <paramref name="boundary"/>. Each typed name read is
    /// told to <paramref name="typedName"/> (the scrubber's <see cref="LogScrubber.AddName"/>) before anything can
    /// record a line holding it.</summary>
    public static GameReads Over(GameReads reads, IReadBoundary boundary, Action<string?>? typedName = null)
    {
        ArgumentNullException.ThrowIfNull(reads);
        ArgumentNullException.ThrowIfNull(boundary);
        var b = boundary;
        return reads with
        {
            Names = new Names(reads.Names, b, typedName ?? (_ => { })),
            BattleParty = new Party(reads.BattleParty, b),
            BattleUnits = reads.BattleUnits is { } units ? new Units(units, b) : null,
            TurnIcons = reads.TurnIcons is { } icons ? new Icons(icons, b) : null,
            Purse = reads.Purse is { } purse ? new Purse(purse, b) : null,
            FollowerRanks = reads.FollowerRanks is { } ranks ? new Ranks(ranks, b) : null,
            RoyalVirtues = reads.RoyalVirtues is { } virtues ? new Virtues(virtues, b) : null,
            AreaMap = reads.AreaMap is { } areaMap ? new Map(areaMap, b) : null,
            MessageLogRows = reads.MessageLogRows is { } rows ? new LogRows(rows, b) : null,
            PartyExp = reads.PartyExp is { } exp ? new Exp(exp, b) : null,
            Calendar = reads.Calendar is { } calendar ? new Calendar(calendar, b) : null,
            UnitArchetypes = reads.UnitArchetypes is { } archetypes ? new Archetypes(archetypes, b) : null,
            PlaythroughProbes = reads.PlaythroughProbes is { } probes ? new Probes(probes, b) : null,
            BattleScene = new Scene(reads.BattleScene, b),
            Field = names => new Field(reads.Field(names), b),
            MissionRows = new MissionRows(() => b.Read("MissionRows.Read", null, reads.MissionRows.Read)),
            MissionKind = () => b.Read("MissionKind", null, reads.MissionKind),
            SaveSlots = new SaveHeaders(reads.SaveSlots, b),
            CursorCalled = (asked, live) => b.Read(CursorCalledRead, RecordJson.Args(asked), live),
            GameDevice = () => b.Read("GameDevice", null, reads.GameDevice),
            ActionBindings = () => b.Read("ActionBindings", null, reads.ActionBindings),
            MessageNumber = slot => b.Read("MessageNumber", RecordJson.Args(slot), () => reads.MessageNumber(slot)),
            MessageSerial = slot => b.Read("MessageSerial", RecordJson.Args(slot), () => reads.MessageSerial(slot)),
            VoiceLanguage = () => b.Read("VoiceLanguage", null, reads.VoiceLanguage),
            TextLanguage = () => b.Read("TextLanguage", null, reads.TextLanguage),
            Voice = () => b.Read("Voice", null, reads.Voice),
            VoiceWithNoLine = () => b.Read("VoiceWithNoLine", null, reads.VoiceWithNoLine),
            StoryFlag = flag => b.Read("StoryFlag", RecordJson.Args(flag), () => reads.StoryFlag(flag)),
            TravelPosition = () => b.Read("TravelPosition", null, reads.TravelPosition),
            PickupTaken = pickup => b.Read("PickupTaken", RecordJson.Args(pickup), () => reads.PickupTaken(pickup)),
            QuestState = quest => b.Read("QuestState", RecordJson.Args(quest), () => reads.QuestState(quest)),
            DisplayMode = index => b.Read("DisplayMode", RecordJson.Args(index), () => reads.DisplayMode(index)),
            Bgm = () => b.Read("Bgm", null, reads.Bgm),
            CalendarEventLabels = (month, day) =>
                b.Read("CalendarEventLabels", RecordJson.Args(month, day), () => reads.CalendarEventLabels(month, day)),
            KeyName = key => b.Read("KeyName", RecordJson.Args(key), () => reads.KeyName(key)),
            Clock = () => b.Read(ClockRead, null, reads.Clock),
            Speech = reads.Speech is { } speech ? new Progress(speech, b) : null,
        };
    }

    /// <summary>The read of <see cref="GameReads.CursorCalled"/>; recordings made before #1991 have none.</summary>
    public const string CursorCalledRead = "Cursors.Called";

    /// <summary>The header entry naming the optional reads the hook layer had, so a replay has the same ones: a
    /// feature may read only when one is there.</summary>
    public const string PresentHeader = "reads";

    /// <summary>The header entry holding <see cref="GameReads.Clock"/>'s value as the recording starts (#1872): the
    /// clock less the entry's own time is the offset a replay adds to each entry's time, so the mod's clock follows the
    /// recording's, for a recording without <see cref="ClockRead"/>s.</summary>
    public const string ClockHeader = "clock";

    /// <summary>The read of <see cref="GameReads.Clock"/>, written when its value changes, as any read is. The game's
    /// clock (<see cref="Environment.TickCount64"/>) steps about every 16 ms, so it is written at most about 64 times a
    /// second; the recording's own times are another clock, and a feature timed by this one (a field check due every so
    /// many milliseconds) ran on frames a replay timed by the header alone can't find (#1872).</summary>
    public const string ClockRead = "Clock";

    /// <summary>The names of <paramref name="reads"/>' optional reads that are there.</summary>
    public static IReadOnlyList<string> Present(GameReads reads)
    {
        ArgumentNullException.ThrowIfNull(reads);
        return [.. typeof(GameReads).GetProperties()
            .Where(property => property.PropertyType.IsInterface && property.GetValue(reads) is not null)
            .Select(property => property.Name)];
    }

    /// <summary>What a recording keeps of a typed-name field (#585): the scrubber's stand-in,
    /// <see cref="LogScrubber.Name"/>, in the field's own encoding, so a replay says the stand-in where the scrubbed
    /// speech has it.</summary>
    public static byte[]? TypedNameStandIn(byte[]? field)
    {
        if (field is null)
        {
            return null;
        }
        var standIn = new byte[field.Length];
        var at = 0;
        foreach (var unit in LogScrubber.Name.EnumerateRunes())
        {
            if (at + 4 > standIn.Length - 4)
            {
                break;
            }
            BinaryPrimitives.WriteUInt32LittleEndian(standIn.AsSpan(at), (uint)unit.Value);
            at += 4;
        }
        return standIn;
    }

    // The speech backend's state (#1872): the policy holds a queued line while it says speaking, and drops it on an
    // interrupt, so a replay without a backend must hear what the game's said.
    private sealed class Progress(Core.Announcements.ISpeechProgress inner, IReadBoundary b)
        : Core.Announcements.ISpeechProgress
    {
        public long Cuts => b.Read("Speech.Cuts", null, () => inner.Cuts);

        public bool EstimatesEnd => b.Read("Speech.EstimatesEnd", null, () => inner.EstimatesEnd);

        public bool? IsSpeaking() => b.Read("Speech.IsSpeaking", null, inner.IsSpeaking);
    }

    private sealed class Names(IGameNameMemory inner, IReadBoundary b, Action<string?> typedName) : IGameNameMemory
    {
        public byte[]? CharacterEntry(int character) =>
            b.Read("Names.CharacterEntry", RecordJson.Args(character), () => inner.CharacterEntry(character));

        public int? FollowerCharacter(int follower) =>
            b.Read("Names.FollowerCharacter", RecordJson.Args(follower), () => inner.FollowerCharacter(follower));

        public bool? StoryFlag(int flag) =>
            b.Read("Names.StoryFlag", RecordJson.Args(flag), () => inner.StoryFlag(flag));

        public byte[]? TypedName(TypedName name) =>
            b.ReadPrivate("Names.TypedName", RecordJson.Args(name), () => Learn(inner.TypedName(name)), TypedNameStandIn);

        private byte[]? Learn(byte[]? field)
        {
            if (field is not null)
            {
                typedName(TypedNameText.Decode(field));
            }
            return field;
        }
    }

    private sealed class Party(IBattleParty inner, IReadBoundary b) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => b.Read("BattleParty.Members", null, inner.Members);

        public PartyMember? Member(int unit) =>
            b.Read("BattleParty.Member", RecordJson.Args(unit), () => inner.Member(unit));

        public (int Slot, int Unit)? Find(long record) =>
            b.Read("BattleParty.Find", RecordJson.Args(record), () => inner.Find(record));

        public int? Tactic() => b.Read("BattleParty.Tactic", null, inner.Tactic);
    }

    private sealed class Units(IBattleUnits inner, IReadBoundary b) : IBattleUnits
    {
        public int? Hp(long record) => b.Read("BattleUnits.Hp", RecordJson.Args(record), () => inner.Hp(record));

        public int? Mp(long record) => b.Read("BattleUnits.Mp", RecordJson.Args(record), () => inner.Mp(record));

        public int? TableId(long record) =>
            b.Read("BattleUnits.TableId", RecordJson.Args(record), () => inner.TableId(record));

        public int? Conditions(long record) =>
            b.Read("BattleUnits.Conditions", RecordJson.Args(record), () => inner.Conditions(record));

        public UnitBuffs? Buffs(long record) =>
            b.Read("BattleUnits.Buffs", RecordJson.Args(record), () => inner.Buffs(record));

        public int? KnownAffinities(int tableId) =>
            b.Read("BattleUnits.KnownAffinities", RecordJson.Args(tableId), () => inner.KnownAffinities(tableId));
    }

    private sealed class Icons(IBattleTurnIcons inner, IReadBoundary b) : IBattleTurnIcons
    {
        public TurnIcons? Read() => b.Read("TurnIcons.Read", null, inner.Read);
    }

    private sealed class Purse(IBattlePurse inner, IReadBoundary b) : IBattlePurse
    {
        public int? Money() => b.Read("Purse.Money", null, inner.Money);

        public int? Mag() => b.Read("Purse.Mag", null, inner.Mag);
    }

    private sealed class Ranks(IFollowerRanks inner, IReadBoundary b) : IFollowerRanks
    {
        public int? RankOf(int follower) =>
            b.Read("FollowerRanks.RankOf", RecordJson.Args(follower), () => inner.RankOf(follower));
    }

    private sealed class Virtues(IRoyalVirtues inner, IReadBoundary b) : IRoyalVirtues
    {
        public bool ScreenOpen() => b.Read("RoyalVirtues.ScreenOpen", null, inner.ScreenOpen);

        public int? Points(int virtue) =>
            b.Read("RoyalVirtues.Points", RecordJson.Args(virtue), () => inner.Points(virtue));

        public int? Threshold(int virtue, int stage) =>
            b.Read("RoyalVirtues.Threshold", RecordJson.Args(virtue, stage), () => inner.Threshold(virtue, stage));
    }

    private sealed class Map(IAreaMap inner, IReadBoundary b) : IAreaMap
    {
        public bool Open() => b.Read("AreaMap.Open", null, inner.Open);
    }

    private sealed class LogRows(IMessageLogRows inner, IReadBoundary b) : IMessageLogRows
    {
        public MessageLogRow? RowAt(long manager, int index) =>
            b.Read("MessageLogRows.RowAt", RecordJson.Args(manager, index), () => inner.RowAt(manager, index));
    }

    private sealed class Exp(IPartyExp inner, IReadBoundary b) : IPartyExp
    {
        public int LastUnit => b.Read("PartyExp.LastUnit", null, () => inner.LastUnit);

        public UnitExp? Read(int unit) => b.Read("PartyExp.Read", RecordJson.Args(unit), () => inner.Read(unit));
    }

    private sealed class Calendar(IGameCalendar inner, IReadBoundary b) : IGameCalendar
    {
        public GameDate? Today() => b.Read("Calendar.Today", null, inner.Today);

        // #192: newer than older recordings, so nullable: a replay of one fills it unread (#2309).
        public int? DaysLeft() => b.Read("Calendar.DaysLeft", null, inner.DaysLeft);

        // #192: newer still, nullable for the same reason.
        public int? Weather() => b.Read("Calendar.Weather", null, inner.Weather);
    }

    private sealed class Archetypes(IUnitArchetypes inner, IReadBoundary b) : IUnitArchetypes
    {
        public int LastUnit => b.Read("UnitArchetypes.LastUnit", null, () => inner.LastUnit);

        public byte[]? Read(int unit) => b.Read("UnitArchetypes.Read", RecordJson.Args(unit), () => inner.Read(unit));
    }

    private sealed class Probes(IPlaythroughProbeReads inner, IReadBoundary b) : IPlaythroughProbeReads
    {
        public byte[]? StoryFlags() => b.Read("Probes.StoryFlags", null, inner.StoryFlags);

        public byte[]? QuestRecords() => b.Read("Probes.QuestRecords", null, inner.QuestRecords);

        public BgmState? Bgm() => b.Read("Probes.Bgm", null, inner.Bgm);

        public FollowerMap? Followers() => b.Read("Probes.Followers", null, inner.Followers);
    }

    // Read from the save files, which later saves overwrite: a replay must not ask the disk again (#1991).
    private sealed class SaveHeaders(ISaveSlotHeaders inner, IReadBoundary b) : ISaveSlotHeaders
    {
        public SaveSlotHeader? Read(int slot) =>
            b.Read("SaveSlots.Read", RecordJson.Args(slot), () => inner.Read(slot));
    }

    private sealed class Scene(IBattleScene inner, IReadBoundary b) : IBattleScene
    {
        public bool InBattle() => b.Read("BattleScene.InBattle", null, inner.InBattle);
    }

    private sealed class Field(IFieldReads inner, IReadBoundary b) : IFieldReads
    {
        public bool InFreeRoam() => b.Read("Field.InFreeRoam", null, inner.InFreeRoam);

        public bool InputLocked() => b.Read("Field.InputLocked", null, inner.InputLocked);

        public bool? InputLockState() => b.Read("Field.InputLockState", null, inner.InputLockState);

        public FieldView? Read() => b.Read("Field.Read", null, inner.Read);

        public FieldView? ReadArea() => b.Read("Field.ReadArea", null, inner.ReadArea);

        public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) =>
            b.Read("Field.ReadOptIn", RecordJson.Args(around, lists), () => inner.ReadOptIn(around, lists));

        public int? MapId() => b.Read("Field.MapId", null, inner.MapId);

        public FieldPose? ReadPose() => b.Read("Field.ReadPose", null, inner.ReadPose);

        public string? PlayerLocks() => b.Read("Field.PlayerLocks", null, inner.PlayerLocks);
    }
}
