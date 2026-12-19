using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Clears the blocked-bump spots near the player (#2198), in dev mode with
/// <see cref="WalkFeature.RouteAroundBumps"/> on: a wrong spot goes with one press. <see cref="Key"/> (Delete) on the
/// keyboard, or <see cref="Chord"/> (RB with A) on the pad, forgets every spot within
/// <see cref="BumpSpots.BlockRadius"/> of the player, confirmed or not, and says how many went. In free roam only; the
/// key is hidden from the game while it acts. RB is the field's category layer, whose other chords use Y, X, B, L3, R3
/// and the D-pad, so A is free (docs/players/reference/keys-and-speech.md); the game's mask puts RB at <c>0x0800</c> and
/// A at <c>0x4000</c> (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, game build 548ddc95…, Steam 18330018).
/// That the game binds neither Delete nor RB with A in the field is [NEEDS VERIFICATION].</summary>
[FeatureSetting<WalkFeature>(WalkFeature.RouteAroundBumps)]
public sealed class BumpClearControl : IInputControls
{
    /// <summary>Delete (VK_DELETE).</summary>
    public const int Key = 0x2E;

    /// <summary>RB held with A, in the game's mask.</summary>
    public const int Chord = 0x0800 | 0x4000;

    private const int RightShoulder = 0x0800;

    private readonly Lock gate = new();
    private readonly BumpObstacles store;
    private readonly IFieldReads field;
    private readonly Func<int, (int A, int B)?> fileOf;
    private readonly FreeRoamGate roam;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> on;
    private readonly KeyPress press = new();

    public BumpClearControl(
        BumpObstacles store, IFieldReads field, Func<int, (int A, int B)?> fileOf, IAnnouncer announcer, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(fileOf);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(on);
        this.store = store;
        this.field = field;
        this.fileOf = fileOf;
        this.announcer = announcer;
        this.on = on;
        roam = new FreeRoamGate(field);
    }

    /// <summary>The control, in dev mode only; nothing at all without it, so its key reaches the game.</summary>
    internal static void AddTo(FeatureContext context, FieldWiring w)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(w);
        if (!context.DevMode.IsOn)
        {
            return;
        }
        context.AddControls(new BumpClearControl(
            w.BumpLog, w.Field, w.NavFiles, context.Output(WalkFeature.RouteAroundBumps).Now,
            () => context.Settings.Current.IsOn(WalkFeature.RouteAroundBumps)));
    }

    /// <summary>Takes one read of the pad: exactly the chord acts, and A is hidden while held.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var held = on() && buttons == Chord;
        Pressed(pad, held);
        return held ? RightShoulder : buttons;
    }

    /// <summary>Takes one read of the keys: the key acts alone and is hidden while held.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var held = on() && keys.Contains(Key);
        Pressed(KeyPress.KeyboardSource, held);
        return held ? [.. keys.Where(key => key != Key)] : keys;
    }

    private void Pressed(int source, bool held)
    {
        bool pressed;
        lock (gate)
        {
            pressed = press.Update(source, held);
        }
        if (pressed)
        {
            announcer.Announce(new Announcement(Clear(), Interrupt: true));
        }
    }

    private string Clear()
    {
        if (!roam.Open() || field.ReadPose() is not { } pose || field.MapId() is not { } map ||
            fileOf(map) is not { } file)
        {
            return "Can't clear bump spots here.";
        }
        var cleared = store.Clear(BumpLogFile.FieldName(file.A, file.B), pose.X, pose.Y, pose.Z);
        return cleared switch
        {
            0 => "No bump spots near.",
            1 => "Cleared 1 bump spot.",
            _ => string.Create(CultureInfo.InvariantCulture, $"Cleared {cleared} bump spots."),
        };
    }
}
