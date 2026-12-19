using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>How far the story is, as the objective's step (#1969): the current row of the field objective table
/// (<see cref="MainMissionFlags.CurrentIndex"/>) and of the dungeon objectives
/// (<see cref="DungeonMissionFlags.CurrentRow"/>), each null when none is current or it can't be read.</summary>
public readonly record struct StoryStep(int? Row, int? DungeonRow)
{
    /// <summary>The step now, by <paramref name="storyFlag"/> and the field objective table, null until it loads.
    /// </summary>
    public static StoryStep Read(Func<int, bool?> storyFlag, IReadOnlyList<MainMissionRow>? objectives) => new(
        objectives is null ? null : MainMissionFlags.CurrentIndex(storyFlag, objectives),
        DungeonMissionFlags.CurrentRow(storyFlag));
}

/// <summary>The people whose sonar ping has stopped because the player heard them out (#1969, maintainer decision
/// 2026-12-15). The nearby list keeps them.
/// <list type="bullet">
/// <item><b>Talked to:</b> the game's talk prompt was on them (<see cref="FieldUnit.TalkPrompt"/>) in a
/// free-roam read within <see cref="PromptMilliseconds"/> before the scripts asked for a line of a person's talk
/// (<see cref="IsTalk"/>), and free roam then came back for <see cref="SettleMilliseconds"/> on the same map. A talk
/// that ends any other way (another map, a load) doesn't count; one with a choice does, whatever was picked. Someone
/// without an id, or sharing it with another person there, keeps pinging.</item>
/// <item><b>Back again:</b> the objective's step changes (<see cref="StoryStep"/>), during the talk included; the map
/// changes; or the load screen or title menu opens. Other story flags don't count: they change all the time.</item>
/// <item><b>Shopkeepers:</b> someone whose talk opened the shop's menu (<see cref="CursorScreenId.ShopMenu"/>) keeps
/// pinging, for the session. Nothing known marks one before that
/// (docs/findings/field-units-names-exits-static.md).</item>
/// </list>
/// In doubt a person pings: silence hides someone, a ping is only noise. Evidence, on game build 548ddc95… (Steam
/// build 18330018): docs/findings/talk-line-follows-the-talk-prompt-logged.md. Speaks and plays nothing; safe from any
/// game thread.</summary>
[FeatureSetting<SoundFeature>(SoundFeature.Sonar)]
public sealed class TalkedTo : IInputControls, ILineRequestObserver, IScreenObserver
{
    /// <summary>The least time between two reads of the people.</summary>
    public const long ReadMilliseconds = 100;

    /// <summary>The least time between two reads of the story's step.</summary>
    public const long StoryMilliseconds = 1000;

    /// <summary>How long before a talk's first line the prompt may last have been read on the person: a second, the
    /// mod's own choice.</summary>
    public const long PromptMilliseconds = 1000;

    /// <summary>How long free roam must hold for a talk to be over, since it reads true for a moment between lines
    /// (#709); under the sonar's own <see cref="Sonar.FreeRoamSettleMilliseconds"/>, so the ping is gone before the
    /// sonar comes back.</summary>
    public const long SettleMilliseconds = 500;

    private readonly IFieldReads field;
    private readonly Func<StoryStep> story;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly Action<string>? log;
    private readonly FreeRoamGate settled;
    private readonly Lock gate = new();
    private readonly HashSet<string> quiet = new(StringComparer.Ordinal);
    // By map too: a person's row can repeat across maps.
    private readonly HashSet<(int Map, string Id)> shopkeepers = [];

    private int? map;
    private StoryStep step;
    private long? storyAt;
    private long? readAt;
    private (string Id, long At)? prompted;
    private string? talking;
    private bool closed;

    /// <summary>Follows talks over <paramref name="field"/> and <paramref name="story"/>, timed by
    /// <paramref name="milliseconds"/>; the people are read only while <paramref name="on"/> (the sonar's setting).
    /// Each change goes to <paramref name="log"/>, dev mode only.</summary>
    public TalkedTo(
        IFieldReads field, Func<StoryStep> story, Func<long> milliseconds, Func<bool>? on = null,
        Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(story);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.field = field;
        this.story = story;
        this.milliseconds = milliseconds;
        this.on = on ?? (() => true);
        this.log = log;
        settled = new FreeRoamGate(field, SettleMilliseconds, milliseconds);
    }

    /// <summary>Makes one that hears the context's lines and screens and polls on every keys read. Register it before
    /// the sonar's controls, so a new map is seen before the sonar's scan.</summary>
    internal static TalkedTo Register(
        FeatureContext context, IFieldReads field, Func<IReadOnlyList<MainMissionRow>?> objectives)
    {
        var settings = context.Settings;
        var talked = new TalkedTo(
            field, () => StoryStep.Read(context.StoryFlag, objectives()), context.Clock,
            () => settings.Current.IsOn(SoundFeature.Sonar), context.Log is { } log ? log.FieldRead : null);
        context.Events.ObserveLines(talked);
        context.Screens.Observe(talked);
        context.AddControls(talked);
        return talked;
    }

    /// <summary>Whether <paramref name="label"/> is a line of a person's own talk: their talk script's
    /// (<c>MES_npc_…</c>, <c>MES_dng_npc_…</c>) or a follower's (<c>f11_FieldTalk_…</c>, <c>MES_f02_FLT_…</c>). Lines of
    /// walked-into places, doors and scenes have other names, so one playing beside a person doesn't quiet them. Other
    /// families of talk are [NEEDS VERIFICATION]; a person with one keeps pinging.</summary>
    public static bool IsTalk(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        return label.StartsWith("MES_npc_", StringComparison.Ordinal)
            || label.StartsWith("MES_dng_npc_", StringComparison.Ordinal)
            || label.Contains("_FieldTalk_", StringComparison.Ordinal)
            || label.Contains("_FLT_", StringComparison.Ordinal);
    }

    /// <summary>Whether the sonar leaves <paramref name="unit"/> out.</summary>
    public bool Quiet(FieldUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        lock (gate)
        {
            return unit.Kind == FieldKind.Person && unit.Id is { } id && quiet.Contains(id);
        }
    }

    /// <summary>A line the scripts asked for: a talk's first one starts the talk of whoever the prompt was on.</summary>
    public void Observe(LineRequested line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (!IsTalk(line.Label))
        {
            return;
        }
        lock (gate)
        {
            if (prompted is { } last && milliseconds() - last.At <= PromptMilliseconds)
            {
                closed = closed && talking == last.Id;
                talking = last.Id;
            }
        }
    }

    /// <summary>A menu screen: the shop's menu makes the person being talked to a shopkeeper; the load screen and the
    /// title menu bring everyone back, since a load can enter the same map again.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change == ScreenChange.Left)
        {
            return;
        }
        var screen = CursorScreens.IdOf(change.ScreenClass);
        lock (gate)
        {
            if (screen == CursorScreenId.ShopMenu && talking is { } keeper && map is { } here)
            {
                // Quiet since an earlier talk that opened no shop: they ping again.
                shopkeepers.Add((here, keeper));
                quiet.Remove(keeper);
            }
            else if (screen is CursorScreenId.LoadSlots or CursorScreenId.Title)
            {
                Forget("load");
            }
        }
    }

    /// <summary>Hands the buttons on unchanged.</summary>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Polls; hands the keys on unchanged.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Poll();
        return keys;
    }

    /// <summary>Follows the map, the story's step, the prompt and the end of a talk. A read that throws changes
    /// nothing.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game.")]
    public void Poll()
    {
        lock (gate)
        {
            try
            {
                Follow(milliseconds());
            }
            catch (Exception)
            {
                // The next read tries again.
            }
        }
    }

    private void Follow(long now)
    {
        // A map that can't be read is no change, as for the playthrough probes: a scene can unload the field and come
        // back to the same map.
        if (field.MapId() is { } here && here != map)
        {
            map = here;
            Forget("map");
        }
        // Asked on every poll, so it sees each time free roam ends.
        var over = settled.Open();
        if (!field.InFreeRoam())
        {
            closed = talking is not null;
            return;
        }
        // The window opens some ms after the line, so a talk is over only once free roam was seen to end.
        var ended = over && closed && talking is not null;
        if (ended || storyAt is not { } storyRead || now - storyRead >= StoryMilliseconds)
        {
            storyAt = now;
            var was = step;
            var read = story();
            // A step that can't be read keeps the last one, so it coming back is no change.
            step = new(read.Row ?? was.Row, read.DungeonRow ?? was.DungeonRow);
            if (Moved(was.Row, step.Row) || Moved(was.DungeonRow, step.DungeonRow))
            {
                Forget("story");
            }
        }
        if (over && closed && talking is { } person)
        {
            talking = null;
            closed = false;
            if (map is { } at && !shopkeepers.Contains((at, person)) && quiet.Add(person))
            {
                Note($"sonar quiet id={person}");
            }
        }
        if (on() && (readAt is not { } last || now - last >= ReadMilliseconds))
        {
            readAt = now;
            // Kept until PromptMilliseconds pass: the prompt goes as the button is pressed, some 20 ms before the first
            // line, and a read can land between.
            if (field.Read() is { } view && Prompted(view) is { } id)
            {
                prompted = (id, now);
            }
        }
    }

    // From no row to one is no change, as no row may be an unread one: the first dungeon objective of a game brings nobody
    // back unless the main row moves too.
    private static bool Moved(int? was, int? now) => was is not null && now != was;

    // The one person the prompt is on, if their id is theirs alone here.
    private static string? Prompted(FieldView view)
    {
        var id = view.Units.FirstOrDefault(unit => unit.Kind == FieldKind.Person && unit.TalkPrompt)?.Id;
        return id is not null && view.Units.Count(unit => unit.Id == id) == 1 ? id : null;
    }

    // Everyone pings again, and a talk under way no longer counts. Called under the gate.
    private void Forget(string why)
    {
        if (quiet.Count > 0)
        {
            Note($"sonar quiet cleared why={why} people={quiet.Count.ToString(CultureInfo.InvariantCulture)}");
        }
        quiet.Clear();
        talking = null;
        closed = false;
        prompted = null;
    }

    private void Note(string line) =>
        log?.Invoke(string.Create(CultureInfo.InvariantCulture, $"{line} map={map?.ToString(CultureInfo.InvariantCulture) ?? "?"}"));
}
