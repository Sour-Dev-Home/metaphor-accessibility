using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Features.Battle;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Composition;

/// <summary>The recording's port seam (#1872, ADR 0035): each call the hook layer makes straight into a module, through
/// <see cref="ModPorts"/>, is written down where it enters, before the module handles it, so the reads its handling
/// makes come after it. The entry is an event named <c>Port.&lt;port&gt;.&lt;method&gt;</c> with the arguments as a
/// JSON array, which a replay raises on the same port. Questions the hooks ask a port about the mod's own state (such
/// as <c>Any</c>) are forwarded unrecorded. A call that hands in a live view of game memory is written without it, and
/// each read the module makes of the view is written as a game read is (<see cref="RecordedViews"/>). A save slot's row
/// is written as what the rows read from it, never its bytes. The name entry's typed text is written as a stand-in of
/// its length. A call whose arguments can't be written is written as unrecordable, so a replay stops on it and names
/// it. Each interface member, defaults included, is forwarded, which a test checks.
/// </summary>
public static class RecordedPorts
{
    /// <summary>What an entry's name starts with.</summary>
    public const string Prefix = "Port.";

    /// <summary>What a typed name's characters become in a name entry frame's recorded text.</summary>
    public const char TypedStandIn = 'x';

    /// <summary><paramref name="ports"/>, each decorated to record its calls into <paramref name="recorder"/>.</summary>
    public static ModPorts Over(ModPorts ports, IRecorder recorder)
    {
        ArgumentNullException.ThrowIfNull(ports);
        ArgumentNullException.ThrowIfNull(recorder);
        var r = recorder;
        return new()
        {
            BattleHits = ports.BattleHits is { } hits ? new Hits(hits, r) : null,
            BattleEnemies = ports.BattleEnemies is { } enemies ? new EnemyList(enemies, r) : null,
            BattleRounds = ports.BattleRounds is { } rounds ? new Rounds(rounds, r) : null,
            BattleTarget = ports.BattleTarget is { } target ? new Target(target, r) : null,
            BattleBanners = ports.BattleBanners is { } banners ? new Banners(banners, r) : null,
            BattleCommandPanel = ports.BattleCommandPanel is { } panel ? new Panel(panel, r) : null,
            BattleResults = ports.BattleResults is { } results ? new Results(results, r) : null,
            ArchetypeLearns = ports.ArchetypeLearns is { } learns ? new Learns(learns, r) : null,
            ShopQuantity = ports.ShopQuantity is { } quantity ? new Quantity(quantity, r) : null,
            CookingQuantity = ports.CookingQuantity is { } cooking ? new Cooking(cooking, r) : null,
            ExperimentCount = ports.ExperimentCount is { } made ? new Experiments(made, r) : null,
            NameEntry = ports.NameEntry is { } entry ? new NameEntry(entry, r) : null,
            Layouts = new Layouts(ports.Layouts, r),
            MoviePause = new MoviePause(ports.MoviePause, r),
            MoviePauseCalls = new MoviePauseCalls(ports.MoviePauseCalls, r),
            GameCues = new GameCues(ports.GameCues, r),
            ItemGetWindows = new ItemGetWindows(ports.ItemGetWindows, r),
            FieldRewardGrants = new Grants(ports.FieldRewardGrants, r),
            FieldPlace = ports.FieldPlace is { } place ? new Place(place, r) : null,
            FieldPause = ports.FieldPause is { } pause ? new FieldPause(pause, r) : null,
            StoryFlagWrites = ports.StoryFlagWrites is { } writes ? new FlagWrites(writes) : null,
            MapJumps = ports.MapJumps is { } jumps ? new Jumps(jumps) : null,
            MovieCuePause = ports.MovieCuePause is { } cuePause ? new CuePause(cuePause, r) : null,
            TutorialPopups = ports.TutorialPopups is { } tutorials ? new Tutorials(tutorials, r) : null,
            StoryPopups = ports.StoryPopups is { } stories ? new Stories(stories, r) : null,
            TravelMap = ports.TravelMap is { } destination ? new Destination(destination, r) : null,
            TravelMapList = ports.TravelMapList is { } mapList ? new MapList(mapList, r) : null,
            TravelDays = ports.TravelDays is { } days ? new Days(days, r) : null,
            ArchetypeTreeList = ports.ArchetypeTreeList is { } tree ? new Tree(tree, r) : null,
            FieldMapName = ports.FieldMapName is { } mapName ? new MapName(mapName, r) : null,
            SaveSlotRows = ports.SaveSlotRows is { } rows ? new SaveRows(rows, r) : null,
            CornerAdvice = ports.CornerAdvice is { } advice ? new Advice(advice, r) : null,
        };
    }

    /// <summary>Writes a call to <paramref name="name"/> with <paramref name="args"/>, each by its own type, or as
    /// unrecordable when one can't be written.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A call the recorder can't write must never stop the mod.")]
    private static void Call(IRecorder recorder, string name, params object?[] args)
    {
        string? json;
        try
        {
            json = JsonSerializer.Serialize(args, RecordJson.Options);
        }
        catch (Exception)
        {
            json = null;
        }
        recorder.Add(json is null ? RecordKind.Unrecordable : RecordKind.Event, Prefix + name, json, null);
    }

    private sealed class Hits(IBattleHitObserver inner, IRecorder r) : IBattleHitObserver
    {
        public void Observe(BattleHit hit)
        {
            Call(r, "BattleHits.Observe", hit);
            inner.Observe(hit);
        }
    }

    private sealed class EnemyList(IBattleEnemyObserver inner, IRecorder r) : IBattleEnemyObserver
    {
        public void Enemies(long package, IReadOnlyList<long> records)
        {
            Call(r, "BattleEnemies.Enemies", package, records);
            inner.Enemies(package, records);
        }

        public void Enemies(long package, IReadOnlyList<long> records, IReadOnlyList<int>? places)
        {
            Call(r, "BattleEnemies.Enemies", package, records, places);
            inner.Enemies(package, records, places);
        }
    }

    private sealed class Rounds(IBattleRoundObserver inner, IRecorder r) : IBattleRoundObserver
    {
        public bool Wanted => inner.Wanted;

        public void Round(long package, BattleRound round)
        {
            Call(r, "BattleRounds.Round", package, round);
            inner.Round(package, round);
        }
    }

    private sealed class Target(IBattleTargetObserver inner, IRecorder r) : IBattleTargetObserver
    {
        public void Focused(long cursor, int slot)
        {
            Call(r, "BattleTarget.Focused", cursor, slot);
            inner.Focused(cursor, slot);
        }
    }

    private sealed class Banners(IBattleBanners inner, IRecorder r) : IBattleBanners
    {
        public string? Shown(int kind, int id, BannerName? subject = null)
        {
            Call(r, "BattleBanners.Shown", kind, id, subject);
            return inner.Shown(kind, id, subject);
        }
    }

    private sealed class Panel(IBattleCommandPanelObserver inner, IRecorder r) : IBattleCommandPanelObserver
    {
        public void Frame(int state, long member)
        {
            Call(r, "BattleCommandPanel.Frame", state, member);
            inner.Frame(state, member);
        }
    }

    private sealed class Results(IBattleResultsObserver inner, IRecorder r) : IBattleResultsObserver
    {
        public void Opened(BattleResultNumbers numbers, IReadOnlyList<BattleSpoil>? spoils = null)
        {
            Call(r, "BattleResults.Opened", numbers, spoils);
            inner.Opened(numbers, spoils);
        }
    }

    private sealed class Learns(IArchetypeLearnObserver inner, IRecorder r) : IArchetypeLearnObserver
    {
        public void Learned(int member, int classId)
        {
            Call(r, "ArchetypeLearns.Learned", member, classId);
            inner.Learned(member, classId);
        }
    }

    private sealed class Quantity(IShopQuantityObserver inner, IRecorder r) : IShopQuantityObserver
    {
        public void Stepped(int count, int unitPrice)
        {
            Call(r, "ShopQuantity.Stepped", count, unitPrice);
            inner.Stepped(count, unitPrice);
        }
    }

    private sealed class Cooking(ICookingQuantityObserver inner, IRecorder r) : ICookingQuantityObserver
    {
        public void Stepped(int dish, int count, int most)
        {
            Call(r, "CookingQuantity.Stepped", dish, count, most);
            inner.Stepped(dish, count, most);
        }
    }

    private sealed class Experiments(IExperimentCountObserver inner, IRecorder r) : IExperimentCountObserver
    {
        public void Stepped(int recipe, int count, int most)
        {
            Call(r, "ExperimentCount.Stepped", recipe, count, most);
            inner.Stepped(recipe, count, most);
        }
    }

    // The typed text is the player's name (#585): recorded as a stand-in of its length, so a replay types as many
    // characters, and a private line about it is recorded by its length as the one the game ran.
    private sealed class NameEntry(INameEntryObserver inner, IRecorder r) : INameEntryObserver
    {
        public void Observe(NameEntryFrame frame)
        {
            ArgumentNullException.ThrowIfNull(frame);
            Call(r, "NameEntry.Observe",
                new NameEntryFrame(frame.Entry, frame.PlayerName, new string(TypedStandIn, frame.Text.Length)));
            inner.Observe(frame);
        }
    }

    private sealed class Layouts(ILayoutAnimations inner, IRecorder r) : ILayoutAnimations
    {
        public bool Any => inner.Any;

        public bool Wants(string? layout) => inner.Wants(layout);

        public void Played(LayoutAnimation played)
        {
            Call(r, "Layouts.Played", played);
            inner.Played(played);
        }
    }

    private sealed class MoviePause(IMoviePauseRequests inner, IRecorder r) : IMoviePauseRequests
    {
        public bool Any => inner.Any;

        public void Observe(IMoviePauseObserver observer, Func<bool>? wanted = null) => inner.Observe(observer, wanted);

        public void Requested(int? value)
        {
            Call(r, "MoviePause.Requested", value);
            inner.Requested(value);
        }
    }

    private sealed class MoviePauseCalls(IMoviePauseCalls inner, IRecorder r) : IMoviePauseCalls
    {
        public bool Any => inner.Any;

        public void Paused(int id, bool paused)
        {
            Call(r, "MoviePauseCalls.Paused", id, paused);
            inner.Paused(id, paused);
        }
    }

    private sealed class GameCues(IGameCues inner, IRecorder r) : IGameCues
    {
        public bool Any => inner.Any;

        public void Played(int cue)
        {
            Call(r, "GameCues.Played", cue);
            inner.Played(cue);
        }
    }

    private sealed class ItemGetWindows(IItemGetWindows inner, IRecorder r) : IItemGetWindows
    {
        public void Opened()
        {
            Call(r, "ItemGetWindows.Opened");
            inner.Opened();
        }
    }

    private sealed class Grants(IFieldRewardGrants inner, IRecorder r) : IFieldRewardGrants
    {
        public void Granted(FieldRewardGrant grant)
        {
            Call(r, "FieldRewardGrants.Granted", grant);
            inner.Granted(grant);
        }
    }

    private sealed class Place(IFieldPlace inner, IRecorder r) : IFieldPlace
    {
        public void LookedUp(int entry, int label, int? mapId)
        {
            Call(r, "FieldPlace.LookedUp", entry, label, mapId);
            inner.LookedUp(entry, label, mapId);
        }

        public string? Name(int? mapId) => inner.Name(mapId);
    }

    // The rate setter is the mod's output to the game, not written; a replay hands in one that does nothing.
    private sealed class FieldPause(ISettingsFieldPause inner, IRecorder r) : ISettingsFieldPause
    {
        public void FieldFrame(Action<double, bool> setRate)
        {
            Call(r, "FieldPause.FieldFrame");
            inner.FieldFrame(setRate);
        }

        // A question about the mod's own state, so unrecorded: a replay steps no crowd.
        public double CrowdStepSeconds(double seconds) => inner.CrowdStepSeconds(seconds);
    }

    // A question the frame asks, forwarded unrecorded: the change it answers is the mod's output to the game, and the
    // key press that asked for it is already in the recording's keyboard reads.
    private sealed class FlagWrites(IStoryFlagWrites inner) : IStoryFlagWrites
    {
        public StoryFlagChange? Take() => inner.Take();
    }

    // As the flag writes: a question, whose answer is the mod's call to the game.
    private sealed class Jumps(IMapJumps inner) : IMapJumps
    {
        public bool Wanted => inner.Wanted;

        public MapJumpRequest? Take() => inner.Take();
    }

    private sealed class CuePause(IMovieCuePause inner, IRecorder r) : IMovieCuePause
    {
        public bool Wanted => inner.Wanted;

        public MovieCueAction Frame(int id, double seconds)
        {
            Call(r, "MovieCuePause.Frame", id, seconds);
            return inner.Frame(id, seconds);
        }

        public void Played(int id)
        {
            Call(r, "MovieCuePause.Played", id);
            inner.Played(id);
        }
    }

    private sealed class Tutorials(ITutorialPopups inner, IRecorder r) : ITutorialPopups
    {
        public void WindowUpdated(long window, int number, long model, int? page, bool ended)
        {
            Call(r, "TutorialPopups.WindowUpdated", window, number, model, page, ended);
            inner.WindowUpdated(window, number, model, page, ended);
        }
    }

    private sealed class Stories(IStoryPopups inner, IRecorder r) : IStoryPopups
    {
        public void WindowUpdated(long window, int id, int page, bool shown)
        {
            Call(r, "StoryPopups.WindowUpdated", window, id, page, shown);
            inner.WindowUpdated(window, id, page, shown);
        }
    }

    private sealed class Days(ITravelDaysCheck inner, IRecorder r) : ITravelDaysCheck
    {
        public void Pointed(int? region, int destination)
        {
            Call(r, "TravelDays.Pointed", region, destination);
            inner.Pointed(region, destination);
        }

        public void Counted(int region, int days)
        {
            Call(r, "TravelDays.Counted", region, days);
            inner.Counted(region, days);
        }

        public void Done()
        {
            Call(r, "TravelDays.Done");
            inner.Done();
        }
    }

    private sealed class Destination(ITravelMapDestination inner, IRecorder r) : ITravelMapDestination
    {
        public string? Shown(TravelPlace? place, MessageReference? name, MessageReference? detail)
        {
            Call(r, "TravelMap.Shown", place, name, detail);
            return inner.Shown(place, name, detail);
        }
    }

    // The view reads game memory as the list asks: the call is written with no arguments, and each read the list makes
    // of the view after it, which a replay answers from the recording (RecordedViews).
    private sealed class MapList(ITravelMapList inner, IRecorder r) : ITravelMapList
    {
        private readonly RecordingBoundary reads = new(r);

        public void Frame(ITravelMapView view)
        {
            Call(r, "TravelMapList.Frame");
            inner.Frame(RecordedViews.Map(view, reads));
        }
    }

    // As the travel map's.
    private sealed class Tree(IArchetypeTreeList inner, IRecorder r) : IArchetypeTreeList
    {
        private readonly RecordingBoundary reads = new(r);

        public void Frame(IArchetypeTreeView view)
        {
            Call(r, "ArchetypeTreeList.Frame");
            inner.Frame(RecordedViews.Tree(view, reads));
        }
    }

    private sealed class MapName(IFieldMapName inner, IRecorder r) : IFieldMapName
    {
        public string? Shown(int id, string? placeName = null)
        {
            Call(r, "FieldMapName.Shown", id, placeName);
            return inner.Shown(id, placeName);
        }
    }

    // A save slot's row record holds more of the save than the list reads, so its bytes are never written: only what
    // the rows read from it, the file and the place, which a replay hands in as the read row.
    private sealed class SaveRows(ISaveSlotRows inner, IRecorder r) : ISaveSlotRows
    {
        public void Built(ReadOnlySpan<byte> row)
        {
            if (SaveSlotRows.Read(row) is { } read)
            {
                Built(read);
            }
        }

        public void Built(SaveSlotRow row)
        {
            Call(r, "SaveSlotRows.Built", row);
            inner.Built(row);
        }

        public string? Place(int file) => inner.Place(file);
    }

    private sealed class Advice(ICornerAdvice inner, IRecorder r) : ICornerAdvice
    {
        public Func<bool> Wanted => inner.Wanted;

        public void Opened(string? label, string? labelHash)
        {
            Call(r, "CornerAdvice.Opened", label, labelHash);
            inner.Opened(label, labelHash);
        }
    }
}
