namespace Metaphor.Core.Battle;

/// <summary>The four numbers a won battle's results screen shows (#1092): EXP, archetype EXP, money and MAG, as the
/// screen's setup hands them to its layout, before the player closes it.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018), static only
/// (docs/findings/battle-results-screen-numbers-static.md): the results setup <c>0xf1de90</c> fills a rewards record
/// on its stack and passes it to <c>0xb24b10</c>, which tail-calls <c>0xb257b0</c> to fill the layout's four
/// <c>result::Line</c>s. Each kind is three <c>int</c>s, the shown total first; a kind of 0 gets no line. Money's and
/// MAG's totals are the amounts the screen's component adds to the purse at <c>+0x22c58</c> and <c>+0x233fc</c> after
/// the player presses A. Which of the first two is EXP and which archetype EXP is from the screen's order alone
/// (<c>[NEEDS VERIFICATION]</c> by ear).</remarks>
public readonly record struct BattleResultNumbers(int Exp, int ArchetypeExp, int Money, int Mag)
{
    /// <summary>The EXP total's offset in the rewards record.</summary>
    public const int ExpOffset = 0x0;

    /// <summary>The archetype EXP total's offset.</summary>
    public const int ArchetypeExpOffset = 0xc;

    /// <summary>The money total's offset.</summary>
    public const int MoneyOffset = 0x18;

    /// <summary>The MAG total's offset.</summary>
    public const int MagOffset = 0x24;

    /// <summary>How many bytes of the record are read: through MAG's three <c>int</c>s.</summary>
    public const int Length = 0x30;

    /// <summary>The numbers in <paramref name="record"/>, or null when it is shorter than <see cref="Length"/> or
    /// holds a negative total, which no results screen shows.</summary>
    public static BattleResultNumbers? Read(ReadOnlySpan<byte> record)
    {
        if (record.Length < Length)
        {
            return null;
        }
        var numbers = new BattleResultNumbers(
            BitConverter.ToInt32(record[ExpOffset..]),
            BitConverter.ToInt32(record[ArchetypeExpOffset..]),
            BitConverter.ToInt32(record[MoneyOffset..]),
            BitConverter.ToInt32(record[MagOffset..]));
        return numbers is { Exp: >= 0, ArchetypeExp: >= 0, Money: >= 0, Mag: >= 0 } ? numbers : null;
    }
}

/// <summary>A feature that hears the results screen's numbers as the screen is set up (#1092). A feature provides one;
/// the hook finds it.</summary>
public interface IBattleResultsObserver
{
    /// <summary>The results screen was handed <paramref name="numbers"/>; heard on a game thread, before the screen
    /// draws them, with the items it shows (<see cref="BattleSpoils"/>, #166), none when unread.</summary>
    void Opened(BattleResultNumbers numbers, IReadOnlyList<BattleSpoil>? spoils = null);
}
