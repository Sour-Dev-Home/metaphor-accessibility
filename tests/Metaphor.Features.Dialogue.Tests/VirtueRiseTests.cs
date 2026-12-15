using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>A Royal Virtue rise said with its virtue and amount (#1720; the idea from Unseen Desire's 0.2.0 release
/// notes, as the maintainer recorded it on #1720). Replays the window showing a rise line as
/// <see cref="Metaphor.Core.Messages.LineShown"/> carries it, with the message variables the hook read; the lines'
/// text and labels as a Debug session's message-log dump shows them (2026-11-22, build 548ddc95…; the
/// <c>System_Reward_param_e_</c> lines' <c>&lt;V 4&gt;</c> is cited nowhere else, <c>[NEEDS VERIFICATION]</c>), virtue
/// positions from docs/findings/placeholder-tags-name-file-positions.md. No session has logged a rise yet, so which slot holds the
/// amount and the line's kind are <c>[NEEDS VERIFICATION]</c>: each test follows the line's own <c>&lt;V n&gt;</c>.
/// </summary>
[Trait("Category", "Unit")]
public sealed class VirtueRiseTests
{
    private const string Files =
        "@System_Reward_param_001\n{\nYour Royal Virtue of <COLOR 1><CHAR_PARAM 0 2><COLOR -1> increased by <V 0>!\n<WAIT>\n}\n" +
        "@System_Reward_param_e_004\n{\nYour Royal Virtue of <COLOR 1><CHAR_PARAM 3 2><COLOR -1> increased by <V 4>!\n<WAIT>\n}\n" +
        "@System_Reward_battle_e_006\n{\nMax HP increased by <V 4>!\n<WAIT>\n}\n" +
        "@PcParam_01\n{\nCourage\n<WAIT>\n}\n" +
        "@PcParam_04\n{\nEloquence\n<WAIT>\n}";

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageLibrary messages = new();
    private bool amountsOn = true;

    public VirtueRiseTests() => messages.Compiled(Files);

    // The game's cleaner rules, with every placeholder left out as "more term names" off leaves a virtue's tag.
    private DialogueLines Lines() =>
        new(messages,
            new DialogueAnnouncer(announcer, new TextCleaner(GameTerms.Rules, (_, _) => ""), new DialogueHistory(), TimeProvider.System),
            new FakeClock(), virtueRiseOn: () => amountsOn,
            fill: text => text.Replace("<V 0>", "7", StringComparison.Ordinal));

    private static LineShown Shown(string label, params int?[] numbers) =>
        new(1, MessageLibrary.LabelHash(label), numbers);

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void ARiseSaysTheVirtueAndTheAmountItsSlotHolds()
    {
        Lines().Observe(Shown("System_Reward_param_001", 1, null, null, null, null));

        Assert.Equal(["Your Royal Virtue of Courage increased by 1!"], Said());
    }

    [Fact]
    public void AMultiPointRiseSaysTheWholeAmountFromTheSlotItsLineNames()
    {
        Lines().Observe(Shown("System_Reward_param_e_004", 9, null, null, null, 3));

        Assert.Equal(["Your Royal Virtue of Eloquence increased by 3!"], Said());
    }

    [Fact]
    public void ARiseWhoseSlotHoldsNoNumberStillNamesTheVirtue()
    {
        Lines().Observe(Shown("System_Reward_param_001", null, null, null, null, null));
        Lines().Observe(new LineShown(1, MessageLibrary.LabelHash("System_Reward_param_001")));

        Assert.Equal(["Your Royal Virtue of Courage increased!", "Your Royal Virtue of Courage increased!"], Said());
    }

    [Fact]
    public void OffTheRiseIsSaidAsBefore()
    {
        amountsOn = false;

        Lines().Observe(Shown("System_Reward_param_001", 2, null, null, null, null));

        Assert.Equal(["Your Royal Virtue of increased!"], Said());
    }

    [Fact]
    public void OffARequestedRiseKeepsItsAmountUnsaidToo()
    {
        amountsOn = false;

        Lines().Observe(new LineRequested(0, "System_Reward_param_001"));

        Assert.Equal(["Your Royal Virtue of increased!"], Said());
    }

    [Fact]
    public void AnotherLineWithAnAmountKeepsItsAmountUnsaid()
    {
        Lines().Observe(Shown("System_Reward_battle_e_006", null, null, null, null, 25));

        Assert.Equal(["Max HP increased!"], Said());
    }
}
