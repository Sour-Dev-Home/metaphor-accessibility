using Metaphor.Core.Announcements;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The menus module's save slot wiring, composed as the mod composes it (ADR 0026).</summary>
[Trait("Category", "Unit")]
public sealed class SaveSlotWiringTests
{
    // #622: the row hook finds the place store in the context; without it the hook layer can't start.
    [Fact]
    public void TheMenusModuleProvidesTheSaveSlotRows()
    {
        var composed = ModCompositionTests.Compose(new RecordingAnnouncer());

        Assert.NotNull(composed.Context.Find<SaveSlotRows>());
    }
}
