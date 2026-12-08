using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Core.Tests.Settings;

namespace Metaphor.Core.Tests.Input;

/// <summary>The player's own pad chords at work (#1188): a held chord is handed on as its action's own pad binding, or,
/// for an action with only a key, as that key on the keyboard read; the action's own binding keeps working. And the
/// game's pad bindings, where known, for the clash warning.</summary>
[Trait("Category", "Unit")]
public sealed class PadChordAliasesTests
{
    private const int LB = 0x0400;
    private const int RB = 0x0800;
    private const int LT = 0x0100;
    private const int RT = 0x0200;
    private const int Y = 0x1000;
    private const int X = 0x8000;
    private const int A = 0x4000;
    private const int Up = 0x0010;
    private const int KeyK = 0x4B;
    private const int F11 = 0x7A;

    private static readonly IReadOnlyList<KeyEntry> Entries =
    [
        new(KeyPlaces.Battle, SampleFeature.Menus, new(
            "Next enemy", new("battle", "nextKey", KeyK), new("battle", "nextButton", Up), new("battle", "holdButtons", LT))),
        new(KeyPlaces.Anywhere, SampleFeature.Dialogue, new("Say the screen's keys", new("menus", "screenKeysKey", F11))),
    ];

    private readonly SettingsReloader settings = new(new RecordingAnnouncer(), SampleSettings.Catalogue, _ => { });
    private bool paused;

    private PadChordAliases Aliases => new(() => Entries, () => settings.Current, () => paused);

    [Fact]
    public void AHeldChordIsHandedOnAsTheActionsOwnBinding()
    {
        settings.Load("""{ "keys": { "battle": { "nextButtonChord1Buttons": "LB+Y" } } }""");
        var aliases = Aliases;

        Assert.Equal(LT | Up, aliases.Pad(0, LB | Y, made: true));
        Assert.Equal(LT | Up | A, aliases.Pad(0, LB | Y | A, made: true));
        // One button of it alone, pressed fresh, is no chord, and reaches the game as it is.
        aliases.Pad(0, 0, made: true);
        Assert.Equal(LB, aliases.Pad(0, LB, made: true));
        // The action's own binding still works.
        Assert.Equal(LT | Up, aliases.Pad(0, LT | Up, made: true));
    }

    // #1754, by ear 2026-12-08: a chord set for a battle action took LB+Y in the field, so the walk chord never came.
    [Fact]
    public void AChordWorksOnlyWhereItsActionDoes()
    {
        settings.Load("""{ "keys": { "battle": { "nextButtonChord1Buttons": "LB+Y" } } }""");
        var places = KeyPlaces.Field;
        var aliases = new PadChordAliases(() => Entries, () => settings.Current, () => paused, () => places);

        Assert.Equal(LB | Y, aliases.Pad(0, LB | Y, made: true));
        aliases.Pad(0, 0, made: true);

        places = KeyPlaces.Battle;
        Assert.Equal(LT | Up, aliases.Pad(0, LB | Y, made: true));
    }

    [Fact]
    public void AnAnywhereActionsChordWorksInEveryPlace()
    {
        settings.Load("""{ "keys": { "menus": { "screenKeysKeyChord1Buttons": "LB+RB" } } }""");
        var aliases = new PadChordAliases(() => Entries, () => settings.Current, () => paused, () => KeyPlaces.Field);

        Assert.Equal(0, aliases.Pad(0, LB | RB, made: true));
    }

    [Fact]
    public void TheSecondChordWorksTooAndTheWidestHeldWins()
    {
        settings.Load("""{ "keys": { "battle": { "nextButtonChord2Buttons": "LB+RB+Y" }, "menus": { "screenKeysKeyChord1Buttons": "LB+RB" } } }""");
        var aliases = Aliases;

        Assert.Equal(LT | Up, aliases.Pad(0, LB | RB | Y, made: true));
    }

    [Fact]
    public void AnActionWithOnlyAKeyGetsItOnTheKeyboardReadWhileTheChordIsHeld()
    {
        settings.Load("""{ "keys": { "menus": { "screenKeysKeyChord1Buttons": "LB+RB" } } }""");
        var aliases = Aliases;

        Assert.Equal(0, aliases.Pad(0, LB | RB, made: true));
        Assert.Equal([KeyK, F11], aliases.Keys([KeyK]));

        aliases.Pad(0, 0, made: true);
        Assert.Equal([KeyK], aliases.Keys([KeyK]));
    }

    [Fact]
    public void NothingChangesWhileOffPausedUnsetOrForAReadNotMade()
    {
        var aliases = Aliases;
        Assert.Equal(LB | Y, aliases.Pad(0, LB | Y, made: true));

        settings.Load("""{ "keys": { "battle": { "nextButtonChord1Buttons": "LB+Y" } } }""");
        Assert.Equal(LB | Y, aliases.Pad(0, LB | Y, made: false));
        paused = true;
        Assert.Equal(LB | Y, aliases.Pad(0, LB | Y, made: true));
        paused = false;

        settings.Load("""{ "speech": { "menus": false }, "keys": { "battle": { "nextButtonChord1Buttons": "LB+Y" } } }""");
        Assert.Equal(LB | Y, aliases.Pad(0, LB | Y, made: true));
    }

    [Fact]
    public void ChordsAreStoredBesideTheActionsOwnBindings()
    {
        var actions = PadChords.Of(Entries);

        Assert.Equal(["nextButtonChord1Buttons", "nextButtonChord2Buttons"], actions[0].Chords.Select(chord => chord.Name));
        Assert.Equal("menus", actions[1].Chords[0].Group);
        Assert.Equal("screenKeysKeyChord1Buttons", actions[1].Chords[0].Name);
        settings.Load("""{ "keys": { "battle": { "nextButtonChord1Buttons": "LB+Y", "nextButtonChord2Buttons": "LT+A" } } }""");
        Assert.Equal("LB and Y, and LT and A", actions[0].Said(settings.Current));
        Assert.Null(actions[1].Said(settings.Current));
    }

    // Review: the button let go last stays taken until let go, so it isn't a press of the game's.
    [Fact]
    public void AChordsButtonsStayTakenUntilEachIsLetGo()
    {
        settings.Load("""{ "keys": { "battle": { "nextButtonChord1Buttons": "LB+Y" } } }""");
        var aliases = Aliases;

        aliases.Pad(0, LB | Y, made: true);
        Assert.Equal(0, aliases.Pad(0, Y, made: true));
        Assert.Equal(A, aliases.Pad(0, Y | A, made: true));
        Assert.Equal(0, aliases.Pad(0, 0, made: true));
        Assert.Equal(Y, aliases.Pad(0, Y, made: true));
    }

    // Review: a pad that stops making reads leaves no key held.
    [Fact]
    public void AReadNotMadeLetsAKeyOnlyActionsKeyGo()
    {
        settings.Load("""{ "keys": { "menus": { "screenKeysKeyChord1Buttons": "LB+RB" } } }""");
        var aliases = Aliases;

        aliases.Pad(0, LB | RB, made: true);
        aliases.Pad(0, LB | RB, made: false);

        Assert.Equal([KeyK], aliases.Keys([KeyK]));
    }

    // Review: entries sharing a binding are one action, on while any of their features is.
    [Fact]
    public void AnActionSharedByTwoEntriesWorksWhileEitherFeatureIsOn()
    {
        IReadOnlyList<KeyEntry> shared =
        [
            new(KeyPlaces.Menu, SampleFeature.Menus, new("Details", null, new("menus", "detailsButtons", 0x0004))),
            new(KeyPlaces.Menu, SampleFeature.Dialogue, new("Read back", null, new("menus", "detailsButtons", 0x0004))),
        ];
        settings.Load("""{ "speech": { "menus": false }, "keys": { "menus": { "detailsButtonsChord1Buttons": "LB+Y" } } }""");
        var aliases = new PadChordAliases(() => shared, () => settings.Current, () => false);

        Assert.Single(PadChords.Of(shared));
        Assert.Equal(0x0004, aliases.Pad(0, LB | Y, made: true));
    }

    [Fact]
    public void ChordsOverlapWhenOneHoldsTheOtherOrASingleButtonOfIt()
    {
        Assert.True(PadChordAction.Overlaps(LT | RT, LT | RT | 0x0001));
        Assert.True(PadChordAction.Overlaps(LB | Y, LB | Y));
        Assert.True(PadChordAction.Overlaps(Y, LB | Y));
        Assert.False(PadChordAction.Overlaps(LB | Y, LB | A));
        Assert.False(PadChordAction.Overlaps(0, LB | A));
    }

    [Fact]
    public void TheGamesPadBindingIsTheLiveMapsElseItsDefaultButton()
    {
        Assert.Equal(X, BoundKeys.Defaults.Pad(GameActions.Melee));
        var live = new BoundKeys(() => new Dictionary<int, ActionBinding> { [GameActions.Melee.Id] = new(Y, 0, 0x46) }, _ => null);
        Assert.Equal(Y, live.Pad(GameActions.Melee));
    }

    [Fact]
    public void AChordHoldingAGameButtonWhereTheActionWorksClashes()
    {
        var uses = GameKeyUses.ClashingPad(X | LT, KeyPlaces.Battle, BoundKeys.Defaults);
        Assert.Contains(uses, use => use.Does == "Melee");

        Assert.DoesNotContain(
            GameKeyUses.ClashingPad(X | LT, KeyPlaces.Field, BoundKeys.Defaults), use => use.Does == "Melee");
    }
}
