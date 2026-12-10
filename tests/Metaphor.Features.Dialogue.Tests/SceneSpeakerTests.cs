using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>Speaker names per scene (#1408), behind <see cref="DialogueFeature.SpeakerOncePerScene"/>: a voiced line
/// names its speaker only the first time they talk in the scene, an unvoiced line only when the speaker changes, and the
/// window closing between lines changes neither. A scene ends when <see cref="DialogueAnnouncer.EndScene"/> is called.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SceneSpeakerTests
{
    private const long Message = 0x1315afe20;
    private const int X = 0x8000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly DialogueHistory history = new();

    private DialogueAnnouncer Dialogue(bool oncePerScene = true) =>
        new(announcer, new TextCleaner(TextCleanerRules.None), history, TimeProvider.System, () => VoicedLinesMode.FullLine)
        {
            OncePerScene = () => oncePerScene,
        };

    private static string Voiced(string text) => $"<VOICE \"v_e01_001_000_00_c051\">\n{text}";

    private IReadOnlyList<string> Said => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void AVoicedSpeakerIsNamedOnlyTheFirstTimeInTheScene()
    {
        var dialogue = Dialogue();
        dialogue.Show("Ada", Voiced("One."));
        dialogue.EndConversation();
        dialogue.Show("Bo", Voiced("Two."));
        dialogue.EndConversation();
        dialogue.Show("Ada", Voiced("Three."));

        Assert.Equal(["Ada: One.", "Bo: Two.", "Three."], Said);
    }

    [Fact]
    public void AnUnvoicedSpeakerIsNamedOnAChange()
    {
        var dialogue = Dialogue();
        dialogue.Show("Ada", "One.");
        dialogue.EndConversation();
        dialogue.Show("Ada", "Two.");
        dialogue.EndConversation();
        dialogue.Show("Bo", "Three.");
        dialogue.EndConversation();
        dialogue.Show("Ada", "Four.");

        Assert.Equal(["Ada: One.", "Two.", "Bo: Three.", "Ada: Four."], Said);
    }

    [Fact]
    public void TheWindowClosingBetweenOneSpeakersLinesAddsNoName()
    {
        var dialogue = Dialogue();
        var controls = new DialogueControls(
            DialogueBindings.Default, history, new DialogueReader(announcer), announcer, dialogue.EndConversation);
        controls.WindowRead(Message);
        dialogue.Show("Ada", "One.");
        controls.WindowRead(0);
        controls.WindowRead(Message);
        dialogue.Show("Ada", "Two.");

        Assert.Equal(["Ada: One.", "Two."], Said);
    }

    [Fact]
    public void TheRepeatStillSaysTheName()
    {
        var dialogue = Dialogue();
        var controls = new DialogueControls(DialogueBindings.Default, history, new DialogueReader(announcer), announcer);
        controls.WindowRead(Message);
        dialogue.Show("Ada", Voiced("One."));
        dialogue.EndConversation();
        dialogue.Show("Ada", Voiced("Two."));

        controls.Pad(0, 0);
        controls.Pad(0, X);

        Assert.Equal(["Ada: One.", "Two.", "Ada: Two."], Said);
    }

    [Fact]
    public void ANewSceneNamesEverySpeakerAgain()
    {
        var dialogue = Dialogue();
        dialogue.Show("Ada", Voiced("One."));
        dialogue.Show("Bo", "Two.");
        dialogue.EndScene();
        dialogue.Show("Ada", Voiced("Three."));
        dialogue.Show("Bo", "Four.");

        Assert.Equal(["Ada: One.", "Bo: Two.", "Ada: Three.", "Bo: Four."], Said);
    }

    [Fact]
    public void OffTheWindowClosingStillEndsTheConversation()
    {
        var dialogue = Dialogue(oncePerScene: false);
        dialogue.Show("Ada", Voiced("One."));
        dialogue.EndConversation();
        dialogue.Show("Ada", Voiced("Two."));

        Assert.Equal(["Ada: One.", "Ada: Two."], Said);
    }

    [Fact]
    public void AVoicedSpeakerStaysUnnamedAfterAChoice()
    {
        var dialogue = Dialogue();
        dialogue.Show("Ada", Voiced("One."));
        dialogue.Offer("Yes\nNo");
        dialogue.Show("Ada", Voiced("Two."));

        Assert.Equal("Two.", Said[^1]);
    }

    [Fact]
    public void AnUnvoicedSpeakerIsNamedAfterAChoiceAsBefore()
    {
        var dialogue = Dialogue();
        dialogue.Show("Ada", "One.");
        dialogue.Offer("Yes\nNo");
        dialogue.Show("Ada", "Two.");

        Assert.Equal("Ada: Two.", Said[^1]);
    }

    [Fact]
    public void SpeakersFromBeforeTheSettingWentOffAreForgotten()
    {
        var on = true;
        var dialogue = new DialogueAnnouncer(
            announcer, new TextCleaner(TextCleanerRules.None), history, TimeProvider.System, () => VoicedLinesMode.FullLine)
        {
            OncePerScene = () => on,
        };
        dialogue.Show("Ada", Voiced("One."));
        on = false;
        dialogue.EndConversation();
        on = true;
        dialogue.Show("Ada", Voiced("Two."));

        Assert.Equal(["Ada: One.", "Ada: Two."], Said);
    }

    [Fact]
    public void NameOnlySaysAVoicedSpeakerOncePerScene()
    {
        var dialogue = new DialogueAnnouncer(
            announcer, new TextCleaner(TextCleanerRules.None), history, TimeProvider.System, () => VoicedLinesMode.NameOnly)
        {
            OncePerScene = () => true,
        };
        dialogue.Show("Ada", Voiced("One."));
        dialogue.Show("Bo", Voiced("Two."));
        dialogue.Show("Ada", Voiced("Three."));

        Assert.Equal(["Ada", "Bo"], Said);
    }
}

/// <summary>The scene ends when free roam has held for <see cref="SceneEnds.SettleMilliseconds"/> (#1408), once per
/// return to free roam; a moment of free roam between lines (#709) doesn't end it.</summary>
[Trait("Category", "Unit")]
public sealed class SceneEndsTests
{
    private long now;
    private bool roaming;
    private int ended;

    private SceneEnds Ends() => new(() => roaming, () => now, () => ended++);

    private static void Read(SceneEnds ends) => ends.Keys([]);

    [Fact]
    public void FreeRoamHeldEndsTheSceneOnce()
    {
        var ends = Ends();
        Read(ends);
        roaming = true;
        Read(ends);
        now += SceneEnds.SettleMilliseconds;
        Read(ends);
        now += SceneEnds.SettleMilliseconds;
        Read(ends);

        Assert.Equal(1, ended);
    }

    [Fact]
    public void AMomentOfFreeRoamDoesNotEndTheScene()
    {
        var ends = Ends();
        roaming = true;
        Read(ends);
        now += SceneEnds.SettleMilliseconds / 2;
        roaming = false;
        Read(ends);
        now += SceneEnds.SettleMilliseconds;
        Read(ends);

        Assert.Equal(0, ended);
    }

    [Fact]
    public void EachReturnToFreeRoamEndsTheSceneAgain()
    {
        var ends = Ends();
        roaming = true;
        Read(ends);
        now += SceneEnds.SettleMilliseconds;
        Read(ends);
        roaming = false;
        now += SceneEnds.SettleMilliseconds;
        Read(ends);
        roaming = true;
        now += SceneEnds.SettleMilliseconds;
        Read(ends);
        now += SceneEnds.SettleMilliseconds;
        Read(ends);

        Assert.Equal(2, ended);
    }

    [Fact]
    public void ReadsPassThroughUntouched()
    {
        var ends = Ends();

        Assert.Equal([1, 2], ends.Keys([1, 2]));
        Assert.Equal(5, ends.Pad(0, 5, made: true));
    }
}
