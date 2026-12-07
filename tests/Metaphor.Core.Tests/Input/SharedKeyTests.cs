using Metaphor.Core.Input;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Input;

/// <summary>#1739: a mod key that shares a game key by hold or tap, decided from the key bound now. Held past the hold
/// time it is the mod's and the game sees nothing; tapped, the game gets it as a press after the release; on a key no
/// game key uses it acts at once; a key the game holds or repeats is never the mod's.</summary>
[Trait("Category", "Unit")]
public sealed class SharedKeyTests
{
    private const int One = 0x31;
    private const int Four = 0x34;
    private const int W = 0x57;

    private long now = 1000;
    private int pressed;
    private int bound = One;
    private bool inScope = true;

    private static KeyShare Share(int code) => code switch
    {
        One => KeyShare.HoldOrTap,
        W => KeyShare.NeverShared,
        _ => KeyShare.Free,
    };

    private SharedKey Key() => new(() => bound, () => inScope, Share, () => pressed++)
    {
        HoldTime = () => 200,
        Milliseconds = () => now,
    };

    // The game's view of reads through the frame, which adds what the key sends.
    private static InputFrame Frame(SharedKey key) =>
        new(new Game(), new MenuScreens([]), [key], null, null, null);

    [Fact]
    public void AHoldPastTheHoldTimeIsTheModsAndTheGameSeesNothing()
    {
        var key = Key();
        var frame = Frame(key);
        List<IReadOnlyList<int>> game = [frame.Keys([One]).Keys];
        now += 199;
        game.Add(frame.Keys([One]).Keys);
        Assert.Equal(0, pressed);
        now += 1;
        game.Add(frame.Keys([One]).Keys);
        Assert.Equal(1, pressed);
        now += 300;
        game.Add(frame.Keys([One]).Keys);
        for (var read = 0; read < 30; read++)
        {
            now += 5;
            game.Add(frame.Keys([]).Keys);
        }

        Assert.Equal(1, pressed);
        Assert.All(game, keys => Assert.Empty(keys));
    }

    [Fact]
    public void ATapReachesTheGameAsAPressAfterTheRelease()
    {
        var key = Key();
        var frame = Frame(key);

        Assert.Empty(frame.Keys([One]).Keys);
        now += 80;
        Assert.Empty(frame.Keys([One]).Keys);
        now += 5;
        var released = frame.Keys([]).Keys;
        var reads = 1;
        while (frame.Keys([]).Keys is [One])
        {
            reads++;
            now += 5;
        }

        Assert.Equal([One], released);
        Assert.Equal(0, pressed);
        Assert.InRange(reads, SharedKey.TapReads, SharedKey.TapReads + 1);
        Assert.Empty(frame.Keys([]).Keys);
    }

    [Fact]
    public void ATapLastsAtLeastItsMillisecondsAndNoLongerThanItsLimit()
    {
        var key = Key();
        key.Keys([One]);
        key.Keys([]);
        var sent = 0;
        for (var read = 0; read < 100 && key.Sent([]) is [One]; read++)
        {
            sent++;
        }
        Assert.True(sent >= SharedKey.TapReads);
        Assert.Equal(100, sent);

        now += SharedKey.TapMilliseconds;
        Assert.Empty(key.Sent([]));

        key.Keys([One]);
        key.Keys([]);
        key.Sent([]);
        now += SharedKey.TapWithinMilliseconds;
        Assert.Empty(key.Sent([]));
    }

    [Fact]
    public void AKeyNoGameKeyUsesActsAtOnce()
    {
        bound = Four;
        var key = Key();

        Assert.Empty(key.Keys([Four]));
        Assert.Equal(1, pressed);
        key.Keys([]);
        Assert.Empty(key.Sent([]));
    }

    [Fact]
    public void AKeyTheGameHoldsIsNeverTheMods()
    {
        bound = W;
        var key = Key();
        now += 1000;

        Assert.Equal([W], key.Keys([W]));
        now += 1000;
        Assert.Equal([W], key.Keys([W]));
        key.Keys([]);
        Assert.Equal(0, pressed);
        Assert.Empty(key.Sent([]));
    }

    [Fact]
    public void ARebindingToAFreeKeyActsAtOnceWithNoWait()
    {
        var key = Key();
        key.Keys([One]);
        key.Keys([]);
        Assert.Equal(0, pressed);

        bound = Four;
        key.Keys([Four]);

        Assert.Equal(1, pressed);
        Assert.Empty(key.Sent([]));
    }

    [Fact]
    public void ATapLetGoOutOfScopeIsDropped()
    {
        var key = Key();
        key.Keys([One]);
        inScope = false;
        key.Keys([]);

        Assert.Empty(key.Sent([]));
        Assert.Equal(0, pressed);
    }

    [Fact]
    public void OutOfScopeThePressReachesTheGame()
    {
        inScope = false;
        var key = Key();
        now += 500;

        Assert.Equal([One], key.Keys([One]));
        Assert.Equal(0, pressed);
    }

    // Rollover: a second key pressed during a hold reaches the game, the held key never does, and letting the second go
    // is no new press.
    [Fact]
    public void AnotherKeyPressedDuringAHoldNeverHandsTheSharedKeyToTheGame()
    {
        const int two = 0x32;
        var key = Key();

        Assert.Empty(key.Keys([One]));
        now += 50;
        Assert.Equal([two], key.Keys([One, two]));
        now += 200;
        Assert.Equal([two], key.Keys([One, two]));
        Assert.Equal(1, pressed);
        Assert.Empty(key.Keys([One]));
        now += 300;
        Assert.Empty(key.Keys([One]));
        key.Keys([]);

        Assert.Equal(1, pressed);
        Assert.Empty(key.Sent([]));
    }

    [Fact]
    public void AHoldThatEndsOutOfScopeSaysNothing()
    {
        var key = Key();
        key.Keys([One]);
        inScope = false;
        now += 200;

        Assert.Empty(key.Keys([One]));
        key.Keys([]);
        Assert.Equal(0, pressed);
        Assert.Empty(key.Sent([]));
    }

    [Fact]
    public void ANewPressEndsATapAndIsDecidedAgain()
    {
        var key = Key();
        key.Keys([One]);
        key.Keys([]);
        Assert.Equal([One], key.Sent([]));

        Assert.Empty(key.Keys([One]));
        Assert.Empty(key.Sent([]));
    }

    private sealed class Game : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }
}
