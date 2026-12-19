using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The enemy weaknesses key (#2211), in the settings file's <c>keys.field</c>. Buttons are bits of the game's
/// 16-bit pad mask; keys are Windows virtual-key codes.</summary>
/// <param name="Key">The key that says the nearest enemy's line.</param>
/// <param name="Buttons">The pad chord for it, or 0 for none.</param>
public sealed record EnemyWeaknessBindings(int Key, int Buttons)
{
    /// <summary>LB, the nearby list's held button, held back in free roam (<see cref="FieldShoulderHold"/>) and never
    /// hidden.</summary>
    public const int Layer = 0x0400;

    /// <summary>Home (<c>0x24</c>), beside the sonar's End, and LB with A (<c>0x4000</c>). The mod's own choices (#2211):
    /// the mod binds no Home anywhere (F7 is dev mode's interesting mark, <c>MarkKey</c>), and the game's default
    /// keyboard map gives no action Home
    /// (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, game build 548ddc95…, Steam build 18330018; action
    /// 94 is missing from it, so that it isn't either is [NEEDS VERIFICATION]). Under RB every face button, the D-pad,
    /// View, Menu and both sticks are the mod's; under LB A was the one face button left, as RB's A clears the bumps
    /// (<see cref="BumpClearControl"/>). The masks are docs/raw-sources/pad-and-keyboard-state-2026-11-16.md's. LB is
    /// held back in free roam and A is hidden while the chord is held, so the game sees neither.</summary>
    public static EnemyWeaknessBindings Default { get; } = new(0x24, Layer | 0x4000);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names, each missing or unusable one the
    /// default.</summary>
    public static EnemyWeaknessBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "enemyWeaknessesKey", Default.Key),
            settings.Binding("field", "enemyWeaknessesButtons", Default.Buttons));
    }
}

/// <summary>The enemy weaknesses key (#2211), testing: in free roam, a press says the nearest living field enemy's fight
/// (<see cref="EnemyWeaknesses"/>), or that none is near; the key, or its chord's face button, is kept from the game.
/// The first press also starts reading the enemy tables, so a press before they are read says so.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.EnemyWeaknesses)]
public sealed class EnemyWeaknessesControl : IInputControls
{
    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> on;
    private readonly Func<EnemyWeaknessBindings> bindings;
    private readonly Func<FieldUnit, string> line;
    private readonly Action load;
    private readonly FreeRoamGate roam;
    private readonly KeyPress pad = new();
    private bool keyHeld;

    /// <summary>The key and chord of <paramref name="bindings"/>, which read <paramref name="field"/> and say
    /// <paramref name="line"/> of its nearest enemy through <paramref name="announcer"/> while <paramref name="on"/>;
    /// <paramref name="load"/> starts reading the tables the line needs, and is called on each press.</summary>
    public EnemyWeaknessesControl(
        IFieldReads field, IAnnouncer announcer, Func<bool> on, Func<EnemyWeaknessBindings> bindings,
        Func<FieldUnit, string> line, Action load)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(load);
        this.field = field;
        this.announcer = announcer;
        this.on = on;
        this.bindings = bindings;
        this.line = line;
        this.load = load;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Hears each line said with the enemy's encounter and distance (dev mode); none when null.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>Takes one read of the pad: a press of the chord in free roam says the line, and the chord's face button
    /// is hidden while held.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var chord = bindings().Buttons;
        var held = chord != 0 && KeyPress.HoldsChord(buttons, chord) && on() && roam.Open();
        bool say;
        lock (gate)
        {
            say = this.pad.Update(pad, held);
        }
        if (say)
        {
            Say();
        }
        return held ? buttons & ~(chord & ~EnemyWeaknessBindings.Layer) : buttons;
    }

    /// <summary>Takes one read of the keys: a press of the key in free roam says the line, and the key is hidden.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var key = bindings().Key;
        var down = key != 0 && keys.Contains(key);
        bool pressed;
        lock (gate)
        {
            pressed = down && !keyHeld;
            keyHeld = down;
        }
        if (!down || !on() || !roam.Open())
        {
            return keys;
        }
        if (pressed)
        {
            Say();
        }
        return [.. keys.Where(k => k != key)];
    }

    private void Say()
    {
        load();
        string text;
        if (field.Read() is { } view && EnemyWeaknesses.Nearest(view) is { } enemy)
        {
            text = line(enemy);
            Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"enemy weaknesses: encounter={enemy.Encounter?.ToString(CultureInfo.InvariantCulture) ?? "?"} distance={EnemyWeaknesses.Distance(view, enemy):0} said={text}"));
        }
        else
        {
            text = EnemyWeaknesses.NoEnemyText;
        }
        announcer.Announce(new Announcement(text, Interrupt: true));
    }
}
