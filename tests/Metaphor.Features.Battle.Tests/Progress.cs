using Metaphor.Core.Announcements;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The speech's progress as the test sets it: speaking or not.</summary>
internal sealed class Progress : ISpeechProgress
{
    public bool? Speaking { get; set; } = false;

    public long Cuts => 0;

    public bool? IsSpeaking() => Speaking;
}
