namespace Metaphor.Core.Features;

/// <summary>What the battle results screen last said, for the dialogue's repeat binding to say again (#1092): the
/// battle module provides it through the <see cref="FeatureContext"/>, behind the rewards' settings, and the dialogue
/// reads it on each input read, after the pop-up's.</summary>
public sealed class BattleResultsOnScreen(Func<string?> said)
{
    /// <summary>The results line, or null while the results screen isn't up or its settings are off.</summary>
    public string? Said => said();
}
