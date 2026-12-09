using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

// The hook layer's own limits on the row reads the cursor hook makes at offsets Core computes (#1399): CursorScreens'
// row reads and the shop's record read. Core is outside the security-review scope (scripts/ci/security-stamp.sh), so
// the hook doesn't trust the offsets and counts Core returns: it reads nothing outside these limits, whatever a later
// Core edit says. Plain C# with no Windows types, so Core's tests compile it in and check every real read against it.

/// <summary>One kind of owner's fixed limits: every read lies in its first <see cref="OwnerBytes"/>, a row is read only
/// when the count read is at most <see cref="MaxRows"/> and holds it, and a row read is at most
/// <see cref="MaxReadBytes"/> long. A plain class, not a positional record, whose <c>Deconstruct</c> would write through
/// <c>out</c> parameters (architecture rule on pointer writes).</summary>
internal sealed class RowLimit(int ownerBytes, int maxRows, int maxReadBytes)
{
    public int OwnerBytes { get; } = ownerBytes;

    public int MaxRows { get; } = maxRows;

    public int MaxReadBytes { get; } = maxReadBytes;
}

/// <summary>Runs a row read inside a <see cref="RowLimit"/>, whatever offsets and counts Core returns.</summary>
internal static class RowReadLimits
{
    /// <summary>The list screens' owners (<see cref="CursorScreens"/>' row reads). The furthest real read ends at
    /// 0x77b0, the camp Item list's last row (CampItemRows: rows at 0x47b0, 8 bytes each, 1536 of them, game build
    /// 548ddc95…, Steam 18330018); rounded up to 32 KiB. 1536 rows is the camp and Equipment item lists' capacity, the
    /// largest real one; every read is one 32-bit int.</summary>
    internal static RowLimit Lists { get; } = new(0x8000, 1536, sizeof(int));

    /// <summary>The shop list's owner (#197): its row array ends at 0x2d4e0, where the builder's next array starts, and
    /// holds 1536 records (ShopRows, same build); a row read is a record's first 12 bytes.</summary>
    internal static RowLimit Shop { get; } = new(0x2d4e0, 1536, 0xc);

    /// <summary>The cursor hook's reads at fixed offsets Core names in a screen's owner (#1397): modes, dev-mode owner
    /// states, the shop quantity box, the Calendar month, a settings page's working copy, the level-up screen, Key
    /// Configuration's fields and cells, and battle's item rows; and the capture probes' reads of the Key Configuration
    /// choice (CaptureProbes.KeyConfigWait). The furthest real read ends at 0x44c0, battle's item
    /// list's logged span (game build 548ddc95…, Steam 18330018), inside the same 32 KiB as <see cref="Lists"/>; the
    /// longest is battle's item rows, 511 of 8 bytes, rounded up to 4 KiB. No rows: <see cref="Outside"/> takes no
    /// count.</summary>
    internal static RowLimit Fields { get; } = new(0x8000, 0, 0x1000);

    /// <summary>Why a read of <paramref name="length"/> bytes at <paramref name="offset"/> into the owner falls outside
    /// <paramref name="limit"/>, which the hook then doesn't make; null when it lies wholly inside.</summary>
    internal static string? Outside(RowLimit limit, long offset, int length)
    {
        ArgumentNullException.ThrowIfNull(limit);
        if (length <= 0 || length > limit.MaxReadBytes)
        {
            return $"read of {length} bytes, more than {limit.MaxReadBytes}";
        }
        return offset >= 0 && offset <= limit.OwnerBytes - length
            ? null
            : $"offset 0x{offset:x} outside the owner's 0x{limit.OwnerBytes:x} bytes";
    }

    /// <summary>The focused <paramref name="row"/>'s int, read through <paramref name="readAt"/> (an offset into the
    /// owner to its 32-bit value, null when unreadable) inside <see cref="Lists"/>; null when there's no such row or a
    /// read fails. Refusal names a rule offset outside the limits, which is then not read; null otherwise.</summary>
    internal static (int? Value, string? Refusal) Read(RowIntRead read, int row, Func<int, int?> readAt)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(readAt);
        var at = Offset(Lists, read.CountOffset, read.Offset, row, sizeof(int), readAt);
        return (at.Value is { } offset ? readAt(offset) : null, at.Refusal);
    }

    /// <summary>Where the focused <paramref name="row"/>'s <paramref name="readBytes"/> bytes are in the owner, when
    /// every read stays inside <paramref name="limit"/>: the count at <paramref name="countOffset"/> is read through
    /// <paramref name="readCount"/>, then <paramref name="offsetOf"/>(row, count) is asked only for a row the count
    /// holds. Value is null when there's no such row or a read fails; Refusal names an offset or length outside the
    /// limit, which is then not read.</summary>
    internal static (int? Value, string? Refusal) Offset(
        RowLimit limit, int countOffset, Func<int, int?, int?> offsetOf, int row, int readBytes,
        Func<int, int?> readCount)
    {
        ArgumentNullException.ThrowIfNull(limit);
        ArgumentNullException.ThrowIfNull(offsetOf);
        ArgumentNullException.ThrowIfNull(readCount);
        if (readBytes <= 0 || readBytes > limit.MaxReadBytes)
        {
            return (null, $"row read of {readBytes} bytes, more than {limit.MaxReadBytes}");
        }
        if (!Inside(limit, countOffset, sizeof(int)))
        {
            return (null, $"row count offset 0x{countOffset:x} outside the owner's 0x{limit.OwnerBytes:x} bytes");
        }
        var count = readCount(countOffset);
        if (count is not { } rows || rows <= 0 || rows > limit.MaxRows || row < 0 || row >= rows
            || offsetOf(row, count) is not { } offset)
        {
            return (null, null);
        }
        return Inside(limit, offset, readBytes)
            ? (offset, null)
            : (null, $"row {row} offset 0x{offset:x} outside the owner's 0x{limit.OwnerBytes:x} bytes");
    }

    // A read of length bytes at this offset lies wholly inside the owner's first OwnerBytes (length is at most
    // MaxReadBytes, so the subtraction can't overflow).
    private static bool Inside(RowLimit limit, int offset, int length) =>
        offset >= 0 && offset <= limit.OwnerBytes - length;
}
