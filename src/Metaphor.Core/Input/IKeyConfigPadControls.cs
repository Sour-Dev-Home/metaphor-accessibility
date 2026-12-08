namespace Metaphor.Core.Input;

/// <summary>Controls that hear each pad read on Key Configuration (#1756), where no control takes the read (#1324) and the
/// game gets every button as read: they hear it and cannot hold anything back.</summary>
public interface IKeyConfigPadControls
{
    /// <summary>One made read of <paramref name="pad"/>'s <paramref name="buttons"/> on Key Configuration.</summary>
    void KeyConfigPad(int pad, int buttons);
}
