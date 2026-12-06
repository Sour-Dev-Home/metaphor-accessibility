using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>When the field sonar sounds (#928, maintainer decision 2026-11-24).</summary>
public enum SonarMode
{
    /// <summary>Silent.</summary>
    Off = 0,

    /// <summary>Always on in free roam (the default).</summary>
    Always = 1,

    /// <summary>Plays only while the sonar key or pad chord is held.</summary>
    Held = 2,
}

/// <summary>The sonar's own keys (#928): the hold key and pad chord for <see cref="SonarMode.Held"/>, and the A/B
/// sound-bank reload key (<see cref="FieldFeature.SoundFiles"/>).</summary>
/// <param name="SonarKey">Held on the keyboard to hear the sonar in held mode.</param>
/// <param name="SonarButton">Held with <see cref="FieldBindings.HoldButtons"/> on the pad to hear the sonar in held
/// mode.</param>
/// <param name="ReloadSoundsKey">Reloads <c>data/sounds</c> from disk and announces the active sound set.</param>
/// <param name="ToggleKey">Turns the sonar on or off (#1727, <see cref="SonarToggle"/>).</param>
/// <param name="ToggleButton">Pressed with <see cref="FieldBindings.HoldButtons"/> on the pad to turn the sonar on
/// or off.</param>
public sealed record SonarBindings(
    int SonarKey, int SonarButton, int ReloadSoundsKey, int ToggleKey = 0x23, int ToggleButton = 0x2000)
{
    /// <summary>Z (<c>0x5A</c>), X (<c>0x8000</c>) under LB, and F5 (<c>0x74</c>), all within the game's keyboard and
    /// pad reads on build 548ddc95… (Steam build 18330018, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md);
    /// whether the game's field keyboard map uses Z or F5 is <c>[NEEDS VERIFICATION]</c>. The toggle (#1727): End
    /// (<c>0x23</c>) and B (<c>0x2000</c>) under LB, same source. Every letter is a game default
    /// (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, same build), which lists no End; the mod's own
    /// keys hold the free F keys, as <c>MenuKeys.ScreenKeysKey</c> says. Under LB, the D-pad, X and Y are taken; B over A, so a slipped chord is a cancel,
    /// not a confirm.</summary>
    public static SonarBindings Default { get; } = new(0x5A, 0x8000, 0x74);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names, each missing or unusable one the
    /// default.</summary>
    public static SonarBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "sonarKey", Default.SonarKey),
            settings.Binding("field", "sonarButton", Default.SonarButton),
            settings.Binding("field", "reloadSoundsKey", Default.ReloadSoundsKey),
            settings.Binding("field", "sonarToggleKey", Default.ToggleKey),
            settings.Binding("field", "sonarToggleButton", Default.ToggleButton));
    }
}

/// <summary>Drives the sonar's held-mode chord and the A/B sound-bank reload key in free roam (#928).</summary>
[FeatureSetting<FieldFeature>(FieldFeature.Sonar, FieldFeature.SoundFiles)]
public sealed class SonarControls : IInputControls
{
    private readonly Lock gate = new();
    private readonly Func<SonarBindings> bindings;
    private readonly Func<FieldBindings> fieldBindings;
    private readonly Func<FieldFeature, bool> isOn;
    private readonly Func<SonarMode> mode;
    private readonly Sonar sonar;
    private readonly Func<string>? reload;
    private readonly IAnnouncer announcer;
    private readonly FreeRoamGate roam;
    private readonly HashSet<int> padHolding = [];
    /// <summary>What is said when the reload key's read fails; the sounds already loaded keep playing.</summary>
    public const string ReloadFailedText = "Sounds not reloaded, the old ones still play";

    private readonly Func<Func<string>, Task<string>> run;
    private bool keyHeld;
    private bool reloadWasDown;
    private Task<string>? reloading;

    /// <summary>The sonar's hold chord and the reload key. <paramref name="reload"/> re-reads the sound files and returns
    /// the active set's name; it runs through <paramref name="run"/> (<c>Task.Run</c> when null),
    /// off the game's input thread, as the beacon's route plans do, and its result is said on a later read once done.
    /// </summary>
    public SonarControls(
        Func<SonarBindings> bindings, Func<FieldBindings> fieldBindings, Func<FieldFeature, bool> isOn,
        Func<SonarMode> mode, Sonar sonar, IAnnouncer announcer, IFieldReads field, Func<string>? reload = null,
        Func<Func<string>, Task<string>>? run = null)
    {
        this.run = run ?? Task.Run;
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(fieldBindings);
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(mode);
        ArgumentNullException.ThrowIfNull(sonar);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(field);
        this.bindings = bindings;
        this.fieldBindings = fieldBindings;
        this.isOn = isOn;
        this.mode = mode;
        this.sonar = sonar;
        this.announcer = announcer;
        this.reload = reload;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Whether the sonar hold key or pad chord is currently held in free roam.</summary>
    public bool ChordHeld
    {
        get
        {
            lock (gate)
            {
                return keyHeld || padHolding.Count > 0;
            }
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            sonar.Tick();
            return buttons;
        }
        var b = bindings();
        var f = fieldBindings();
        var wantHold = isOn(FieldFeature.Sonar) && mode() == SonarMode.Held && f.HoldButtons != 0 && b.SonarButton != 0;
        var held = wantHold && (buttons & (f.HoldButtons | b.SonarButton)) == (f.HoldButtons | b.SonarButton) &&
            roam.Open();
        lock (gate)
        {
            if (held)
            {
                padHolding.Add(pad);
            }
            else
            {
                padHolding.Remove(pad);
            }
        }
        sonar.Tick();
        return held ? buttons & ~b.SonarButton : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var b = bindings();
        var sonarHoldWanted = isOn(FieldFeature.Sonar) && mode() == SonarMode.Held && b.SonarKey != 0;
        var sonarDown = sonarHoldWanted && keys.Contains(b.SonarKey);
        var reloadWanted = reload is not null && isOn(FieldFeature.SoundFiles) && b.ReloadSoundsKey != 0;
        var reloadDown = reloadWanted && keys.Contains(b.ReloadSoundsKey);
        var roaming = (sonarDown || reloadDown) && roam.Open();
        string? reloaded = null;
        lock (gate)
        {
            keyHeld = sonarDown && roaming;
            // One reload at a time; a press while one runs is dropped.
            if (reloadDown && roaming && !reloadWasDown && reload is not null && reloading is null)
            {
                reloading = run(reload);
            }
            reloadWasDown = reloadDown && roaming;
            if (reloading is { IsCompleted: true } done)
            {
                reloading = null;
                // A failed read leaves the old sounds in place and says so.
                reloaded = done.IsCompletedSuccessfully ? $"Sounds reloaded, set {done.Result}" : ReloadFailedText;
                _ = done.Exception;
            }
        }
        if (reloaded is not null)
        {
            announcer.Announce(new Announcement(reloaded, Interrupt: true));
        }
        sonar.Tick();
        if (!roaming)
        {
            return keys;
        }
        return [.. keys.Where(k =>
            !(sonarDown && k == b.SonarKey) && !(reloadDown && k == b.ReloadSoundsKey))];
    }
}
