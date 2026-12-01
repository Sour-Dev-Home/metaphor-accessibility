using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The corner advice (#587): a report line the game opens, by its label or its label's hash, said with its
/// speaker's name from the compiled report file, queued, in free roam. A made-up report file in the shape the
/// 2026-11-23 logs show (docs/findings/corner-advice-report-message-open-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class CornerAdviceTests
{
    private const string Report = """
        @SUP01_Field005_0001
        {
        <NS>Gallica<NE><VOICE "v_co_test"><REPORT 1 1 0 0 0>Made-up advice about appraisal.
        }
        @SUP01_Field005_0002
        {
        <REPORT 1 0 0 0 0>A line with no speaker.
        }
        @Dpv_PC_Stroll_found_03
        {
        <NS>Strohl<NE><VOICE "v_du_Dpv_test"><REPORT 0 7 0 0 0>A made-up voiced bark.
        }
        """;

    private readonly RecordingAnnouncer announcer = new();
    private readonly RoamField field = new();
    private readonly MessageLibrary library = new();
    private readonly List<string> log = [];
    private readonly CornerAdvice advice;
    private long now = 1000;

    public CornerAdviceTests()
    {
        library.Compiled(Report);
        advice = new CornerAdvice(
            library, new TextCleaner(TextCleanerRules.None), announcer, new FreeRoamGate(field), () => now, log.Add);
    }

    private sealed class RoamField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void ALineOpenedByItsLabelHashIsSaidWithItsSpeakerAndQueued()
    {
        advice.Opened(null, MessageLibrary.LabelHash("SUP01_Field005_0001"));

        Assert.Equal(["Gallica: Made-up advice about appraisal."], Said());
        Assert.False(announcer.Said[0].Interrupt);
        Assert.Contains(log, line => line.Contains("SUP01_Field005_0001", StringComparison.Ordinal));
    }

    [Fact]
    public void ALineOpenedByItsLabelIsSaid()
    {
        advice.Opened("SUP01_Field005_0002", null);

        Assert.Equal(["A line with no speaker."], Said());
    }

    [Fact]
    public void AnUnknownKeySaysNothingAndLogsTheMiss()
    {
        advice.Opened(null, MessageLibrary.LabelHash("NO_SUCH_LABEL"));
        advice.Opened("NO_SUCH_LABEL", null);
        advice.Opened(null, null);

        Assert.Empty(announcer.Said);
        Assert.Contains(log, line => line.Contains(MessageLibrary.LabelHash("NO_SUCH_LABEL"), StringComparison.Ordinal));
        Assert.Contains(log, line => line.Contains("NO_SUCH_LABEL", StringComparison.Ordinal));
    }

    [Fact]
    public void ALineOpenedOutsideFreeRoamWaitsForItAndIsSaidOnce()
    {
        field.Roaming = false;
        advice.Opened("SUP01_Field005_0002", null);
        advice.Pad(0, 0, made: true);
        Assert.Empty(announcer.Said);

        field.Roaming = true;
        now += 500;
        Assert.Equal(0x30, advice.Pad(0, 0x30, made: true));
        advice.Keys([]);

        Assert.Equal(["A line with no speaker."], Said());
    }

    [Fact]
    public void TwoMatchesForOneEventSayTheFirstOnly()
    {
        // #926: the labels the 2026-11-24 log shows, one millisecond apart, then again later.
        library.Compiled("""
            @MES_D00_01_found_001
            {
            <NS>Soldier<NE>They're after us! Run for it!
            }
            @Dpv_PC_Gallica_found_01
            {
            <NS>Gallica<NE>They found us! Get ready, everyone!
            }
            """);

        advice.Opened("MES_D00_01_found_001", null);
        now += 1;
        advice.Opened("Dpv_PC_Gallica_found_01", null);
        Assert.Equal(["Soldier: They're after us! Run for it!"], Said());

        now += 5000;
        advice.Opened("Dpv_PC_Gallica_found_01", null);
        Assert.Equal(2, Said().Length);
    }

    [Fact]
    public void ALineHeldTooLongIsDropped()
    {
        field.Roaming = false;
        advice.Opened("SUP01_Field005_0002", null);

        field.Roaming = true;
        now += CornerAdvice.HoldMilliseconds + 1;
        advice.Keys([]);

        Assert.Empty(announcer.Said);
    }

    // A voiced bark follows the "Voiced lines" setting as dialogue does (#1245): its clip, v_du_ here, is a full
    // reading (docs/findings/voice-clip-families.md); the real bark's clip and its source are cited in CornerAdvice.
    private CornerAdvice Voiced(VoicedLinesMode mode, VoiceLanguage language) =>
        new(library, new TextCleaner(TextCleanerRules.None), announcer, new FreeRoamGate(field), () => now, log.Add)
        {
            VoicedLines = () => mode,
            VoiceLanguage = () => language,
        };

    [Fact]
    public void AVoicedBarkUnderAutoWithEnglishVoiceIsSkippedSoTheVoicePlays()
    {
        Voiced(VoicedLinesMode.Auto, VoiceLanguage.English).Opened("Dpv_PC_Stroll_found_03", null);

        Assert.Empty(announcer.Said);
        Assert.Contains(log, line => line.Contains("voiced", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(VoiceLanguage.Japanese)]
    [InlineData(VoiceLanguage.Unknown)]
    public void AVoicedBarkUnderAutoWithOtherVoiceIsReadInFull(VoiceLanguage language)
    {
        Voiced(VoicedLinesMode.Auto, language).Opened("Dpv_PC_Stroll_found_03", null);

        Assert.Equal(["Strohl: A made-up voiced bark."], Said());
    }

    [Fact]
    public void AVoicedBarkUnderNameOnlySaysTheName()
    {
        Voiced(VoicedLinesMode.NameOnly, VoiceLanguage.English).Opened("Dpv_PC_Stroll_found_03", null);

        Assert.Equal(["Strohl"], Said());
        Assert.False(announcer.Said[0].Interrupt);
    }

    [Fact]
    public void AVoicedBarkUnderFullLineIsReadInFull()
    {
        Voiced(VoicedLinesMode.FullLine, VoiceLanguage.English).Opened("Dpv_PC_Stroll_found_03", null);

        Assert.Equal(["Strohl: A made-up voiced bark."], Said());
    }

    [Fact]
    public void AVoicedBarkUnderNothingIsSilent()
    {
        Voiced(VoicedLinesMode.Nothing, VoiceLanguage.Japanese).Opened("Dpv_PC_Stroll_found_03", null);

        Assert.Empty(announcer.Said);
    }

    [Theory]
    [InlineData(VoicedLinesMode.Auto)]
    [InlineData(VoicedLinesMode.NameOnly)]
    [InlineData(VoicedLinesMode.Nothing)]
    public void ALineWithAGenericClipIsUnvoicedAndRead(VoicedLinesMode mode)
    {
        // v_co_ is a reused generic sound, not a reading of the line (#551), so the text is read.
        Voiced(mode, VoiceLanguage.English).Opened("SUP01_Field005_0001", null);

        Assert.Equal(["Gallica: Made-up advice about appraisal."], Said());
    }

    [Fact]
    public void AVoicedBarkHeldOutsideFreeRoamIsStillSkipped()
    {
        field.Roaming = false;
        var voiced = Voiced(VoicedLinesMode.Auto, VoiceLanguage.English);
        voiced.Opened("Dpv_PC_Stroll_found_03", null);

        field.Roaming = true;
        voiced.Keys([]);

        Assert.Empty(announcer.Said);
    }
}
