namespace Metaphor.Core.Features;

/// <summary>Whether the mod's settings menu is open and asks the field's sounds to go quiet (#1446), for the field
/// feature to read through the <see cref="FeatureContext"/>: the field's free-roam gate treats it like a cutscene taking
/// control (#702), so sight zones, sonar, walls, route pings and the beacon stop, and come back the moment this reads
/// false again (the menu closed, or its setting turned off). Read on the thread that calls it.</summary>
public sealed class SettingsMenuQuietNow(Func<bool> read)
{
    /// <summary>Whether the field's sounds should be quiet now; a read that throws reaches the caller.</summary>
    public bool Read() => read();
}
