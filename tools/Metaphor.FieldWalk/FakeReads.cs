using Metaphor.Composition;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>Game reads with nothing behind them: no battle, no field, no names. A virtual walk and the composition's
/// tests fill in what they fake.</summary>
public static class FakeReads
{
    public static GameReads Make(
        IBattleScene? scene = null, IFieldReads? field = null, IBattleParty? party = null,
        IGameNameMemory? names = null) =>
        new()
        {
            Names = names ?? new NoNames(),
            BattleParty = party ?? new NoParty(),
            BattleScene = scene ?? new NoBattle(),
            Field = _ => field ?? new NoField(),
            MissionRows = new MissionRows(() => null),
            GameDevice = () => null,
            VoiceLanguage = () => VoiceLanguage.Unknown,
            StoryFlag = _ => null,
            OpenArchive = () => throw new FileNotFoundException("no archive in a test"),
        };

    private sealed class NoNames : IGameNameMemory
    {
        public byte[]? CharacterEntry(int character) => null;

        public int? FollowerCharacter(int follower) => null;

        public bool? StoryFlag(int flag) => null;

        public byte[]? TypedName(TypedName name) => null;
    }

    private sealed class NoParty : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [];
    }

    private sealed class NoBattle : IBattleScene
    {
        public bool InBattle() => false;
    }

    private sealed class NoField : IFieldReads
    {
        public bool InFreeRoam() => false;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }
}
