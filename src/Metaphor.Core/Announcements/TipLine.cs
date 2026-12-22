namespace Metaphor.Core.Announcements;

/// <summary>What makes an <see cref="Announcement"/> a tip (<see cref="Announcement.Tip"/>) to the voice hold
/// (<see cref="VoiceHold"/>, #2490): a line that explains something and can come back later, so it is worth saying only
/// while it still fits. <see cref="Settings.TipStore"/>'s first-time tips derive from it to learn they were held.</summary>
public class TipLine
{
    /// <summary>Whether the tip still fits where the player is, such as its screen still being up; asked once, as a hold
    /// hands it on. It may be asked on any thread while another holds its own lock, so it must not take a lock under
    /// which anything speaks.</summary>
    public Func<bool> Fits { get; init; } = () => true;

    /// <summary>A hold keeps the line back: nothing said from now on is this line. Called under the hold's lock, so it
    /// must only note it.</summary>
    public virtual void Held()
    {
    }

    /// <summary>The hold is about to hand the line on, still fitting.</summary>
    public virtual void Released()
    {
    }
}
