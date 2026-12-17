using Metaphor.Core.Input;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The flag key (#1021): a press during or right after a description logs a flag with its scene, anchor and
/// kind, stepping through the kinds; outside the window or with the setting off nothing is logged. Scene ids are made
/// up.</summary>
[Trait("Category", "Unit")]
public sealed class DescriptionFlagsTests
{
    private static readonly SceneEntry Box = new("box", "A lamp.", "MES_e90_001_001_002");
    private static readonly SceneEntry Summary = new("orientation", "Dusk.");

    private readonly List<string> report = [];
    private readonly RecordingAnnouncer announcer = new();
    private long now = 1_000;
    private bool on = true;
    private readonly DescriptionFlags flags;

    public DescriptionFlagsTests() =>
        flags = new DescriptionFlags(() => now, report.Add, announcer) { On = () => on };

    [Fact]
    public void EachPressStepsTheKindAndLogsItWithTheSceneAndAnchors()
    {
        flags.Said("e90_001_001", [Summary, Box]);

        for (var press = 0; press < 5; press++)
        {
            now += 1_000;
            flags.Press();
        }

        const string Flag = "description-flag scene=e90_001_001 anchor=orientation,box:MES_e90_001_001_002:1 kind=";
        Assert.Equal(
            [Flag + "too-long", Flag + "wrong", Flag + "missing", Flag + "cleared", Flag + "too-long"], report);
        Assert.Equal(
            ["Flagged: too long", "Flagged: wrong", "Flagged: missing something", "Flag cleared", "Flagged: too long"],
            announcer.Said.Select(said => said.Text));
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void APressFlagsOnlyWithinTheWindowAfterTheDescriptionOrTheLastPress()
    {
        flags.Press();
        flags.Said("e90_001_001", [Box]);
        now += DescriptionFlags.WindowMilliseconds;
        flags.Press();
        now += DescriptionFlags.WindowMilliseconds;
        flags.Press();
        now += DescriptionFlags.WindowMilliseconds + 1;
        flags.Press();

        Assert.Equal(2, report.Count);
        Assert.EndsWith("kind=wrong", report[^1], StringComparison.Ordinal);
        Assert.Equal(
            [DescriptionFlags.NothingToFlag, "Flagged: too long", "Flagged: wrong", DescriptionFlags.NothingToFlag],
            announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void ANewDescriptionStartsAtTheFirstKind()
    {
        flags.Said("e90_001_001", [Box]);
        flags.Press();
        flags.Said("e90_002_001m", [new SceneEntry("card", "A cliff.")]);
        flags.Press();

        Assert.Equal("description-flag scene=e90_002_001m anchor=card kind=too-long", report[^1]);
    }

    [Fact]
    public void OffNothingIsKeptLoggedOrSaid()
    {
        on = false;
        flags.Said("e90_001_001", [Box]);
        flags.Press();
        on = true;
        flags.Press();

        Assert.Empty(report);
        Assert.Equal([DescriptionFlags.NothingToFlag], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void TheKeyPressesOnceAPressAndHidesItsKeyFromTheGame()
    {
        var presses = 0;
        var key = new DescriptionFlagKey(() => 0x38, () => presses++);

        Assert.Equal([0x41], key.Keys([0x38, 0x41]));
        Assert.Equal([0x41], key.Keys([0x38, 0x41]));
        Assert.Equal([0x41], key.Keys([0x41]));
        key.Keys([0x38]);

        Assert.Equal(2, presses);
        Assert.Equal(0x1234, key.Pad(0, 0x1234, made: true));
    }

    // #1787: LT and RT with A by default, a press per chord, hidden while held; off, it reaches the game.
    [Fact]
    public void ThePadChordPressesOnceAPressAndHidesItself()
    {
        const int triggers = 0x0100 | 0x0200;
        const int a = 0x4000;
        var presses = 0;
        var on = true;
        var key = new DescriptionFlagKey(() => 0x38, () => presses++)
        {
            On = () => on,
            Buttons = () => DescriptionFlagKey.ButtonsBinding.Default,
        };

        Assert.Equal(a, key.Pad(0, a, made: true));
        key.Pad(0, triggers, made: true);
        Assert.Equal(triggers, key.Pad(0, triggers | a, made: true));
        key.Pad(0, triggers | a, made: true);
        Assert.Equal(1, presses);

        on = false;
        key.Pad(0, triggers, made: true);
        Assert.Equal(triggers | a, key.Pad(0, triggers | a, made: true));
        Assert.Equal(1, presses);
    }

    [Fact]
    public void OffTheKeyReachesTheGameAndPressesNothing()
    {
        var presses = 0;
        var key = new DescriptionFlagKey(() => 0x38, () => presses++) { On = () => false };

        Assert.Equal([0x38], key.Keys([0x38]));
        Assert.Equal(0, presses);
    }

    [Fact]
    public void AnUnboundKeyPressesNothing()
    {
        var presses = 0;
        var key = new DescriptionFlagKey(() => 0, () => presses++);

        Assert.Equal([0, 0x38], key.Keys([0, 0x38]));
        Assert.Equal(0, presses);
    }

    [Fact]
    public void TheTipNamesTheBoundKey()
    {
        Assert.StartsWith("Press 8 during a description, or up to 30 seconds after, to flag it: once for too long,",
            DescriptionFlags.TipText(DescriptionFlagKey.Binding.Default), StringComparison.Ordinal);
        Assert.Null(DescriptionFlags.TipText(0));
    }

    [Fact]
    public void OnAControllerTheTipNamesThePadChord()
    {
        var tip = DescriptionFlags.TipText(
            DescriptionFlagKey.Binding.Default, DescriptionFlagKey.ButtonsBinding.Default, InputDevice.Controller);

        Assert.StartsWith("Press LT and RT, then A, during a description, or up to 30 seconds after, to flag it:",
            tip, StringComparison.Ordinal);
        Assert.Null(DescriptionFlags.TipText(DescriptionFlagKey.Binding.Default, 0, InputDevice.Controller));
    }
}
