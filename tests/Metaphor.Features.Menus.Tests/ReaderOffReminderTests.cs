using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The reminder that automatic speech is off (#2077): once per menu opening, only while off, as a queued notice
/// that waits behind a voiced line, never for a sub-screen or the title screen.</summary>
[Trait("Category", "Unit")]
public sealed class ReaderOffReminderTests
{
    private static readonly Screen Main = new("Main menu", "RootMenuChoice@ope@ui@app");
    private static readonly Screen Items = new("Item", "ItemChoice@ope@ui@app");

    private readonly List<Announcement> said = [];
    private bool open = true;
    private bool off = true;

    private ReaderOffReminder Reminder() => new(
        () => off, () => "Automatic speech is off.", new Recorder(said), () => open, TitleMenuFocus.Screen);

    private static ScreenEvent Event(Screen screen, ScreenChange change = ScreenChange.Entered) =>
        new(change, screen, screen.ScreenClass, Index: 0);

    [Fact]
    public void SaysOnceAsTheMenusOpenAndNotForSubScreens()
    {
        var reminder = Reminder();

        reminder.Observe(Event(Main));
        reminder.Observe(Event(Items));
        reminder.Observe(Event(Main));

        var line = Assert.Single(said);
        Assert.Equal("Automatic speech is off.", line.Text);
        Assert.False(line.Interrupt);
        Assert.Equal(SpeechKind.Notice, line.Kind);
        Assert.True(VoiceHold.Holds(line), "A notice waits behind a voiced line.");
    }

    [Fact]
    public void SaysAgainAtTheNextOpening()
    {
        var reminder = Reminder();
        reminder.Observe(Event(Main));

        open = false;
        reminder.Observe(Event(Main, ScreenChange.Left));
        open = true;
        reminder.Observe(Event(Main));

        Assert.Equal(2, said.Count);
    }

    [Fact]
    public void SaysNothingWhileOn()
    {
        off = false;
        var reminder = Reminder();

        reminder.Observe(Event(Main));
        // Turned off inside the menus: the switch said so, and this opening is used up.
        off = true;
        reminder.Observe(Event(Items));

        Assert.Empty(said);
    }

    [Fact]
    public void LeavesTheTitleScreenAlone()
    {
        var reminder = Reminder();

        reminder.Observe(Event(TitleMenuFocus.Screen));

        Assert.Empty(said);
    }

    private sealed class Recorder(List<Announcement> into) : IAnnouncer
    {
        public void Announce(Announcement announcement) => into.Add(announcement);
    }
}
