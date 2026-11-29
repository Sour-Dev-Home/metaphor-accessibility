using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The "Skip?" menu the Menu button opens in a 2D cutscene (#809): it has no cursor and fetches no message the
/// mod sees, so <see cref="StartPressed"/> says the question and its two buttons, for the device the game draws glyphs
/// for (#778), when Start is pressed while a movie plays (the maintainer's decision of 2026-11-24).</summary>
/// <remarks>On build 548ddc95 (Steam 18330018) neither game signal the mod hears is the open: the layout's
/// <c>ui-anim class=MoviePauseLayout@ui@app anim=4768</c> landed on each back press (by ear, 2026-11-23 evening, mod
/// 4d936b2), and every <c>UUIC_Common_MoviePause</c> show request (value 1) landed 0.25 to 0.7 s after the A press that
/// closes the menu (by ear, 2026-11-24, mod 2fdf9f63). So nothing wires this yet: no read pins "a movie is playing"
/// (<c>[NEEDS VERIFICATION]</c>, the capture build's Start-press lines are the lead). The words are the mod's own;
/// confirm is A on a pad or Space on the keyboard, as on the game-over screen (#623); B, Escape and C all go back
/// (heard 2026-11-23).</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.SkipSceneQuestion)]
public sealed class SkipSceneQuestion
{
    /// <summary>The skip menu's layout class.</summary>
    public const string Layout = "MoviePauseLayout@ui@app";

    /// <summary>The animation the layout starts as the menu closes, not as it opens.</summary>
    public const int CloseAnimation = 4768;

    private readonly IAnnouncer announcer;
    private readonly LastInputDevice device;

    /// <param name="announcer">Where the question is said, behind its setting.</param>
    /// <param name="device">The device the game draws button glyphs for, to name the buttons.</param>
    public SkipSceneQuestion(IAnnouncer announcer, LastInputDevice device)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(device);
        this.announcer = announcer;
        this.device = device;
    }

    /// <summary>A Start press: the menu opens when <paramref name="moviePlaying"/>, so the question is said.</summary>
    public void StartPressed(bool moviePlaying)
    {
        if (moviePlaying)
        {
            Opened();
        }
    }

    /// <summary>Says the question as the menu opens.</summary>
    public void Opened()
    {
        var (confirm, back) = device.Current == InputDevice.Keyboard ? ("Space", "Escape") : ("A", "B");
        announcer.Announce(new Announcement($"Skip scene? {confirm} to skip, {back} to keep watching.", Interrupt: true));
    }
}
