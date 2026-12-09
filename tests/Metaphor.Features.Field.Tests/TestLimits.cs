namespace Metaphor.Features.Field.Tests;

/// <summary>The sonar limits before the grid and the enemy voice graduated (#1783): the baseline the older sonar tests
/// pin their timing and voice counts to, whatever the shipped defaults are.</summary>
internal static class TestLimits
{
    public static SonarLimits Baseline => SonarLimits.Default with { Grid = false, EnemyVoice = false };
}
