using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>The on-screen keyboard's characters (#870, ADR 0028's WM_CHAR row): posted only from the keyboard's list,
/// only while the setting is on and the typing step is up, and only once the hook layer attached its sender.</summary>
[Trait("Category", "Unit")]
public sealed class NameEntryCharactersTests
{
    private readonly List<char> sent = [];
    private bool typing = true;
    private bool on = true;
    private readonly NameEntryCharacters characters;

    public NameEntryCharactersTests()
    {
        characters = new NameEntryCharacters(() => typing, () => on);
    }

    private void Attach() => characters.Attach(character =>
    {
        sent.Add(character);
        return true;
    });

    [Fact]
    public void NothingIsSentBeforeTheHookAttaches()
    {
        Assert.False(characters.Post('a'));
        Assert.False(characters.Attached);
    }

    [Fact]
    public void AKeyboardCharacterGoesOutWhileTyping()
    {
        Attach();

        Assert.True(characters.Post('W'));
        Assert.True(characters.Post(NameEntryCharacters.Backspace));
        Assert.True(characters.Post(NameEntryCharacters.Enter));

        Assert.Equal(['W', '\b', '\r'], sent);
    }

    [Fact]
    public void NothingGoesOutOffTheTypingStepOrWithTheSettingOff()
    {
        Attach();
        typing = false;
        Assert.False(characters.Post('a'));
        typing = true;
        on = false;
        Assert.False(characters.Post('a'));

        Assert.Empty(sent);
    }

    [Theory]
    [InlineData('\t')]
    [InlineData('\u001b')]
    [InlineData('/')]
    [InlineData('é')]
    [InlineData('\0')]
    public void ACharacterOffTheKeyboardIsNeverSent(char character)
    {
        Attach();

        Assert.False(characters.Post(character));
        Assert.Empty(sent);
    }
}
