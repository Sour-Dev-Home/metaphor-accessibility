using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Menus;
using Metaphor.Features.Battle;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Composition;

/// <summary>Every port the hook layer calls straight into a module through, as the modules provided it (#1872): the
/// battle observers, name entry, the layouts and the menus' and field's hooks. With dev mode's recorder on, the
/// composition hands these over decorated (<see cref="RecordedPorts"/>), so each call is recorded where it enters the
/// mod and a replay can raise it again. A null port is one no module provided.</summary>
public sealed record ModPorts
{
    /// <summary>Each hit the battle hook reads (#247).</summary>
    public IBattleHitObserver? BattleHits { get; init; }

    /// <summary>The battle package's enemy list (#253).</summary>
    public IBattleEnemyObserver? BattleEnemies { get; init; }

    /// <summary>The battle's round (#257).</summary>
    public IBattleRoundObserver? BattleRounds { get; init; }

    /// <summary>The target cursor (#253).</summary>
    public IBattleTargetObserver? BattleTarget { get; init; }

    /// <summary>The battle banners (#692).</summary>
    public IBattleBanners? BattleBanners { get; init; }

    /// <summary>The command panel's frames (#252).</summary>
    public IBattleCommandPanelObserver? BattleCommandPanel { get; init; }

    /// <summary>The results screen (#166).</summary>
    public IBattleResultsObserver? BattleResults { get; init; }

    /// <summary>Each Archetype learned.</summary>
    public IArchetypeLearnObserver? ArchetypeLearns { get; init; }

    /// <summary>The shop's quantity step.</summary>
    public IShopQuantityObserver? ShopQuantity { get; init; }

    /// <summary>The cooking quantity step (#2124).</summary>
    public ICookingQuantityObserver? CookingQuantity { get; init; }

    /// <summary>Special Experiments' how many to make (#2124).</summary>
    public IExperimentCountObserver? ExperimentCount { get; init; }

    /// <summary>The name entry screen's frames (#585); the frame's text is the player's typed name.</summary>
    public INameEntryObserver? NameEntry { get; init; }

    /// <summary>The layout animations the features asked for.</summary>
    public required ILayoutAnimations Layouts { get; init; }

    /// <summary>The movie pause menu's requests (#864).</summary>
    public required IMoviePauseRequests MoviePause { get; init; }

    /// <summary>The game's movie pauses.</summary>
    public required IMoviePauseCalls MoviePauseCalls { get; init; }

    /// <summary>The sound cues the game plays (#809).</summary>
    public required IGameCues GameCues { get; init; }

    /// <summary>The item get window's open.</summary>
    public required IItemGetWindows ItemGetWindows { get; init; }

    /// <summary>The field's reward grants.</summary>
    public required IFieldRewardGrants FieldRewardGrants { get; init; }

    /// <summary>The field place names.</summary>
    public IFieldPlace? FieldPlace { get; init; }

    /// <summary>The settings menu's field pause.</summary>
    public ISettingsFieldPause? FieldPause { get; init; }

    /// <summary>The dev-mode story jump's flag change (#1919).</summary>
    public IStoryFlagWrites? StoryFlagWrites { get; init; }

    /// <summary>The dev-mode map jump's request (#2055).</summary>
    public IMapJumps? MapJumps { get; init; }

    /// <summary>The movie cue pause.</summary>
    public IMovieCuePause? MovieCuePause { get; init; }

    /// <summary>The tutorial popups.</summary>
    public ITutorialPopups? TutorialPopups { get; init; }

    /// <summary>The story popups.</summary>
    public IStoryPopups? StoryPopups { get; init; }

    /// <summary>The travel map's destination.</summary>
    public ITravelMapDestination? TravelMap { get; init; }

    /// <summary>The travel map's list.</summary>
    public ITravelMapList? TravelMapList { get; init; }

    /// <summary>The travel map's dev-mode days check.</summary>
    public ITravelDaysCheck? TravelDays { get; init; }

    /// <summary>The Archetype tree's list.</summary>
    public IArchetypeTreeList? ArchetypeTreeList { get; init; }

    /// <summary>The field's map name.</summary>
    public IFieldMapName? FieldMapName { get; init; }

    /// <summary>The save slot rows (#622).</summary>
    public ISaveSlotRows? SaveSlotRows { get; init; }

    /// <summary>The corner advice.</summary>
    public ICornerAdvice? CornerAdvice { get; init; }

    /// <summary>The ports <paramref name="context"/>'s modules provided.</summary>
    public static ModPorts Of(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new()
        {
            BattleHits = context.Find<IBattleHitObserver>(),
            BattleEnemies = context.Find<IBattleEnemyObserver>(),
            BattleRounds = context.Find<IBattleRoundObserver>(),
            BattleTarget = context.Find<IBattleTargetObserver>(),
            BattleBanners = context.Find<BattleBanners>(),
            BattleCommandPanel = context.Find<IBattleCommandPanelObserver>(),
            BattleResults = context.Find<IBattleResultsObserver>(),
            ArchetypeLearns = context.Find<IArchetypeLearnObserver>(),
            ShopQuantity = context.Find<IShopQuantityObserver>(),
            CookingQuantity = context.Find<ICookingQuantityObserver>(),
            ExperimentCount = context.Find<IExperimentCountObserver>(),
            NameEntry = context.Find<NameEntrySpeech>(),
            Layouts = context.Layouts,
            MoviePause = context.MoviePause,
            MoviePauseCalls = context.MoviePauseCalls,
            GameCues = context.GameCues,
            ItemGetWindows = context.ItemGetWindows,
            FieldRewardGrants = context.FieldRewardGrants,
            FieldPlace = context.Find<FieldPlace>(),
            FieldPause = context.Find<SettingsFieldPause>(),
            StoryFlagWrites = context.Find<StoryFlagWrites>(),
            MapJumps = context.Find<MapJumps>(),
            MovieCuePause = context.Find<MovieCuePause>(),
            TutorialPopups = context.Find<TutorialPopups>(),
            StoryPopups = context.Find<StoryPopups>(),
            TravelMap = context.Find<TravelMapDestination>(),
            TravelMapList = context.Find<TravelMapList>(),
            TravelDays = context.Find<TravelDaysCheck>(),
            ArchetypeTreeList = context.Find<ArchetypeTreeList>(),
            FieldMapName = context.Find<FieldMapName>(),
            SaveSlotRows = context.Find<SaveSlotRows>(),
            CornerAdvice = context.Find<CornerAdvice>(),
        };
    }
}
