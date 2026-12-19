namespace Metaphor.Features.Field;

/// <summary>What the objective key found (#652): a target for the beacon, or what to say instead.</summary>
/// <param name="Target">Where to guide, or null.</param>
/// <param name="Text">What to say when there is no target.</param>
/// <param name="Choice">With neither, the target still to be picked off the game's thread (#2040).</param>
public sealed record ObjectiveAnswer(BeaconTarget? Target, string? Text, BeaconChoice? Choice = null)
{
    /// <summary>The answer while the field can't be read.</summary>
    public static ObjectiveAnswer NotRead { get; } = new(null, ObjectiveGuide.NotReadyText);

    /// <summary>With <see cref="ObjectiveGuide.AtExitText"/>, the exit the player stands at; else null.</summary>
    public BeaconTarget? Exit { get; private init; }

    /// <summary>The answer for a player who already stands at <paramref name="target"/>: an exit that only leads on
    /// toward the objective isn't the objective (#2073).</summary>
    public static ObjectiveAnswer Arrived(BeaconTarget target) => FieldExits.LeadsOn(target)
        ? new(null, target.Arrival ?? ObjectiveGuide.AtExitText) { Exit = target }
        : new(null, ObjectiveGuide.ArrivedText);

    /// <summary>Whether it says that the player's time is free (#2111).</summary>
    public bool Free => Text is ObjectiveFreeTime.Text;

    /// <summary>Whether the text says only that something isn't read yet, which a moment later may be.</summary>
    public bool Unread => Text is ObjectiveGuide.LoadingText or ObjectiveGuide.NotReadyText or ObjectiveGuide.NoObjectiveText;
}
