using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>A choice the scripts ask for by number (#1952, <c>MsgRequestSelectID</c>): the compile id of its file and
/// the positions of its prompt and options in that file, the pair the label route looks a label up to
/// (docs/raw-sources/select-by-id-route-2026-12-11.md). It goes on as the label route's choice and select window, so
/// every feature that speaks a scripted choice speaks it. Made-up messages only.</summary>
[Trait("Category", "Unit")]
public sealed class ChoicesByIdTests
{
    private readonly MessageEvents events = new();
    private readonly MessageFilesById files = new();
    private readonly List<string> seen = [];

    public ChoicesByIdTests()
    {
        events.ObserveFiles(files);
        events.ObserveChoicesById(new ChoicesById(files, events));
        var recording = new Recording(seen);
        events.ObserveChoices(recording);
        events.ObserveSelects(recording);
    }

    private sealed class Recording(List<string> seen) : IChoiceRequestObserver, ISelectRequestObserver
    {
        public void Observe(ChoiceRequested choice) =>
            seen.Add($"choice:{choice.Kind}:{choice.PromptLabel ?? "-"}:{choice.ChoiceLabel ?? "-"}");

        public void Observe(SelectRequested window) =>
            seen.Add($"window:{window.Kind}:{window.PromptLabel ?? "-"}:{window.ChoiceLabel ?? "-"}");
    }

    private const string Source = """
        @MES_a_000
        {
        Pick a number.
        }

        @MES_a_001 SEL 0
        {
        One
        Two
        }

        @MES_a_002
        {
        Anything else?
        }
        """;

    [Fact]
    public void AChoiceByNumberOpensAsTheChoiceAndWindowItsLabelsName()
    {
        events.Compiled(new MessageFileCompiled("EN/message/field/a.msg", 12, Source));

        events.ChoiceOpenedById(new ChoiceRequestedById(Kind: 0, File: 12, Prompt: 2, Choice: 1));

        Assert.Equal(["choice:0:MES_a_002:MES_a_001", "window:0:MES_a_002:MES_a_001"], seen);
    }

    [Fact]
    public void APositionNoFileUnderTheIdHoldsOpensWithNoLabel()
    {
        events.Compiled(new MessageFileCompiled("EN/message/field/a.msg", 12, Source));

        events.ChoiceOpenedById(new ChoiceRequestedById(Kind: 0, File: 12, Prompt: 0, Choice: 3));
        events.ChoiceOpenedById(new ChoiceRequestedById(Kind: 1, File: 13, Prompt: 0, Choice: 1));

        Assert.Equal(
            ["choice:0:MES_a_000:-", "window:0:MES_a_000:-", "choice:1:-:-", "window:1:-:-"],
            seen);
    }

    [Fact]
    public void AnUnsetNumberOpensWithNoLabel()
    {
        events.Compiled(new MessageFileCompiled("EN/message/field/a.msg", 12, Source));

        events.ChoiceOpenedById(new ChoiceRequestedById(Kind: 0, File: 12, Prompt: -1, Choice: 1));

        Assert.Equal(["choice:0:-:MES_a_001", "window:0:-:MES_a_001"], seen);
    }
}
