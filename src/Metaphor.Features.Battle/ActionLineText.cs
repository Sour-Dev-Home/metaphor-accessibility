using System.Globalization;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>One hit of an action as the hit lines hand it on (#1449).</summary>
/// <param name="Hit">The hit.</param>
/// <param name="Order">The party slot, or the enemy's place in the hit lines' order (first hit, the enemy list, or
/// left to right on screen with <c>battleScreenOrder</c>, #1447).</param>
/// <param name="Number">The number as said: "34", "34 healed".</param>
/// <param name="Style">"critical", "weak" or "resist", or null.</param>
/// <param name="Outcome">"knocked out", "defeated" or "revived", or null.</param>
/// <param name="Line">The line the hit says on its own.</param>
/// <param name="Cues">The sounds that line plays first, or null.</param>
public sealed record ActionHit(
    BattleHit Hit, int Order, string Number, string? Style, string? Outcome, string Line, Action? Cues = null);

/// <summary>An enemy's HP as a bar in eighths (#855), never its number: for the action lines and the HP key.</summary>
public static class EnemyBar
{
    /// <summary>The steps an enemy's bar is said in (#855: eighths).</summary>
    public const int BarSteps = 8;

    /// <summary>The eighths a bar shows for <paramref name="hp"/> of <paramref name="max"/>, rounded up, so a unit
    /// still standing shows at least one.</summary>
    public static int Steps(int hp, int max) => hp <= 0 || max <= 0
        ? 0
        : (int)Math.Min(BarSteps, Math.Ceiling((double)hp * BarSteps / max));

    /// <summary>What a bar of <paramref name="steps"/> eighths says: "about 3 eighths left", "about 1 eighth left",
    /// "nearly full" at eight.</summary>
    public static string BarSays(int steps) => steps switch
    {
        >= BarSteps => "nearly full",
        1 => "about 1 eighth left",
        _ => string.Create(CultureInfo.InvariantCulture, $"about {steps} eighths left"),
    };
}

/// <summary>How an action line names a hit's target (#1449): <paramref name="Label"/> as the hit lines label it,
/// <paramref name="Place"/> by its place alone for the bars (#1555), and <paramref name="EnemyName"/> as the target
/// cursor named an enemy, or null.</summary>
internal sealed record ActionLineNames(
    Func<BattleHit, string> Label, Func<BattleHit, string>? Place, Func<BattleHit, string?> EnemyName);

/// <summary>The text of one settled action's line, from its hits and notes (#1746: moved out of
/// <see cref="ActionLines"/>, which keeps when the line is said). <paramref name="startTarget"/> is the target the
/// start line named, or null; <paramref name="saysDamage"/> is asked once per line that has damage and answers whether
/// it says the word "damage". <paramref name="level"/> says whether the action's most notable hit result is a sound
/// too, and whether the words that sound says are left out (#2284); <paramref name="heard"/> says whether a result's
/// sound would be heard, and words are kept for one that wouldn't (all are heard when null).</summary>
internal sealed class ActionLineText(
    IReadOnlyList<ActionHit> hits, IReadOnlyList<(BattleHit Hit, string Part)> notes, ActionLineNames names,
    string? startTarget, Func<bool> saysDamage, HitResultLevel level = HitResultLevel.Words,
    Func<HitResult, bool>? heard = null)
{
    private bool? carried;

    /// <summary>The line, the placed hit sounds it plays first, and the heals line of an action that hit an enemy;
    /// a null line when there is nothing to say.</summary>
    public (string? Line, IReadOnlyList<Action> Cues, string? Heals) Compose()
    {
        var (line, cues, heals, _) = ComposeWithResult();
        return (line, cues, heals);
    }

    /// <summary>As <see cref="Compose"/>, with the result the action's sound plays after its hit sounds (#2284): the
    /// most notable of its hits' results, or null for none, an unknown one, or with the level at words.</summary>
    public (string? Line, IReadOnlyList<Action> Cues, string? Heals, HitResult? Result) ComposeWithResult()
    {
        // The move's name was said as the action started (Named, #1709), so nothing is left without a hit or a note.
        if (hits.Count == 0 && notes.Count == 0)
        {
            return (null, [], null, null);
        }
        var result = level == HitResultLevel.Words ? null : Result();
        var (line, cues, heals) = Text();
        return (line, cues, heals, result);
    }

    // The action's most notable result: from its hits, and its notes that say a result (HitLines.Unnumbered).
    private HitResult? Result() =>
        HitResults.MostNotable(hits.Select(hit => hit.Hit).Concat(notes.Where(IsResult).Select(note => note.Hit)));

    // A note that says its hit's result ("missed", "nulled"), not a condition ("Anxiety").
    private static bool IsResult((BattleHit Hit, string Part) note) =>
        HitResults.Of(note.Hit) is { } result && note.Part == HitResults.Word(result);

    // Whether the result's words are left out (#2284, sounds): only when the sound says all they said, so no result is
    // lost. Every target, hit or noted, came to that one result and nothing else, and a target named only in a result
    // sentence ("Third enemy missed.") was named by the start line, so leaving the sentence out loses no name.
    // A sound that won't be heard (its cue off or at 0) says nothing, so its words stay.
    private bool Carried() => carried ??= level == HitResultLevel.Sounds && Result() is { } result
        && (heard ?? (_ => true))(result)
        && Targets().All(target => target.Results.All(each => each == result))
        && (TargetSaidAlone() || hits.Count > 0 || Targets().Count() > 1);

    // Each target the action hit or noted a result on, with every result its hits and notes came to (null for none).
    private IEnumerable<(long Target, IEnumerable<HitResult?> Results)> Targets() => hits
        .Where(hit => hit.Hit.HpChange <= 0 || !hits.Any(any => any.Hit.Side == BattleSide.Enemy))
        .Select(hit => hit.Hit)
        .Concat(notes.Where(IsResult).Select(note => note.Hit))
        .GroupBy(hit => hit.Target)
        .Select(group => (group.Key, group.Select(HitResults.Of)));

    // The style a hit's words keep: none when the sound carries it.
    private string? StyleOf(ActionHit hit) => Carried() ? null : hit.Style;

    // The notes the words keep: a result note goes when the sound carries it.
    private IEnumerable<(BattleHit Hit, string Part)> KeptNotes() =>
        Carried() ? notes.Where(note => !IsResult(note)) : notes;

    private (string? Line, IReadOnlyList<Action> Cues, string? Heals) Text()
    {
        var sentences = new List<string>();
        if (hits.Count == 1 && hits[0] is var only)
        {
            var onlyLine = only.Line;
            if (only.Style is { } style && StyleOf(only) is null
                && onlyLine.IndexOf($"{only.Number}, {style}", StringComparison.Ordinal) is >= 0 and var styled)
            {
                // The sound says it (#2284): "Third enemy, 34, weak" becomes "Third enemy, 34".
                onlyLine = onlyLine.Remove(styled + only.Number.Length, 2 + style.Length);
            }
            var damage = only.Hit.HpChange < 0 && saysDamage();
            if (TargetSaidAlone())
            {
                // The start named the target: "533 damage, weak".
                onlyLine = string.Join(", ",
                    new[] { only.Number + (damage ? " damage" : ""), StyleOf(only), only.Outcome }.OfType<string>());
            }
            else if (damage && onlyLine.LastIndexOf(only.Number, StringComparison.Ordinal) is >= 0 and var at)
            {
                onlyLine = onlyLine.Insert(at + only.Number.Length, " damage");
            }
            sentences.Add(onlyLine);
            sentences.AddRange(Exceptions(styled: false));
            // Today's line as it was when nothing follows it.
            return (string.Join(". ", sentences) + (sentences.Count > 1 ? "." : ""),
                only.Hit.HpChange < 0 && only.Cues is { } cue ? [cue] : [], null);
        }
        // A party member healed during an action that hit an enemy, such as by an accessory during Slam Shatter, is its
        // own line naming who (#1555), not a number among the enemies' damage: "Basilio healed 26".
        var enemyHit = hits.Any(hit => hit.Hit.Side == BattleSide.Enemy);
        // A revive (a gain equal to the HP left) keeps its number, as its exception says "revived".
        bool Healed(ActionHit hit) => enemyHit && hit.Hit.Side == BattleSide.Ally && hit.Hit.HpChange > 0
            && hit.Hit.HpLeft != hit.Hit.HpChange;
        var healed = hits.Where(Healed).ToList();
        var heals = healed.Count == 0 ? null : string.Join(". ", healed
            .GroupBy(hit => hit.Hit.Target)
            .OrderBy(group => group.First().Order)
            .Select(group => string.Create(CultureInfo.InvariantCulture,
                $"{names.Label(group.First().Hit)} healed {group.Sum(hit => hit.Hit.HpChange)}")));
        var ordered = hits.Where(hit => !Healed(hit)).Select((hit, at) => (hit, at))
            .OrderBy(entry => entry.hit.Hit.Side == BattleSide.Ally ? 1 : 0)
            .ThenBy(entry => entry.hit.Order)
            .ThenBy(entry => entry.at)
            .Select(entry => entry.hit)
            .ToList();
        var numbers = string.Join(", ", ordered.Select(hit => hit.Number));
        if (ordered.All(hit => hit.Hit.HpChange < 0) && saysDamage())
        {
            numbers += " damage";
        }
        // Several hits on one target keep its name, as its own lines did: "Second enemy 50, 60".
        if (ordered.Count > 0)
        {
            sentences.Add(ordered.Select(hit => hit.Hit.Target).Distinct().Count() == 1 && !TargetSaidAlone()
                ? $"{names.Label(ordered[0].Hit)} {numbers}"
                : numbers);
        }
        sentences.AddRange(Exceptions(styled: true));
        // One placed hit sound per target damaged, in the numbers' order: left to right (#636). A heal is no hit.
        var cues = ordered.Where(hit => hit.Hit.HpChange < 0).GroupBy(hit => hit.Hit.Target)
            .Select(group => group.First().Cues).OfType<Action>().ToList();
        // Every word went to the result sound (#2284: "All missed"), so only the sounds are left.
        return (sentences.Count == 0 ? null : string.Join(". ", sentences) + ".", cues, heals);
    }

    // The start line named one target and the action came down on that one enemy alone, the name the cursor gave it
    // (EnemyName) the start's, so its result leaves the name out (#1709). An enemy of another or no known name keeps
    // it. A party member healed during it, its own line, doesn't count.
    private bool TargetSaidAlone() => startTarget is { } named && hits
        .Where(hit => hit.Hit.Side == BattleSide.Enemy || hit.Hit.HpChange <= 0)
        .Select(hit => hit.Hit)
        .Concat(notes.Select(note => note.Hit))
        .DistinctBy(hit => hit.Target)
        .ToList() is [{ Side: BattleSide.Enemy } only] && names.EnemyName(only) == named;

    // The exceptions, as the maintainer's example orders them ("Hulkenberg weak. Basilio Anxiety. Strohl 3 HP."): what
    // the hits were (critical, weak, resist, knocked out, defeated), an enemy's bar, new conditions, then the party's low HP
    // last; each a sentence per target, in the numbers' order. A lone hit's own line already says what it was.
    private List<string> Exceptions(bool styled)
    {
        var said = new List<string>();
        if (styled)
        {
            said.AddRange(Grouped(hits.SelectMany(hit =>
                new[] { StyleOf(hit), hit.Outcome }.OfType<string>().Select(part => (hit.Hit, hit.Order, part)))));
            var bars = Bars().ToList();
            // Every enemy the action hit left at one level is said once for the group (#1486): "All about 6 eighths
            // left", not the sentence three times.
            var targets = hits.Where(hit => hit.Hit.Side == BattleSide.Enemy).Select(hit => hit.Hit.Target).Distinct()
                .Count();
            said.AddRange(bars.Count > 1 && bars.Count == targets && bars.All(bar => bar.Steps == bars[0].Steps)
                ? new[] { $"All {EnemyBar.BarSays(bars[0].Steps)}" }
                : bars.Count > 1
                    ? new[] { Summary(bars) }
                    // One bar by its place too, as the summary names them (#1555: one scheme, no names).
                    : bars.Select(bar => TargetSaidAlone()
                        ? Capital(EnemyBar.BarSays(bar.Steps))
                        : $"{(names.Place ?? names.Label)(bar.Last.Hit)} {EnemyBar.BarSays(bar.Steps)}"));
        }
        said.AddRange(Sentences(KeptNotes().Select(note => (note.Hit,
            hits.FirstOrDefault(known => known.Hit.Target == note.Hit.Target)?.Order ?? int.MaxValue, note.Part))));
        said.AddRange(LowHp());
        return said;
    }

    // A part every enemy the action hit shares is said once for them all (#1555: "All weak", not "Spear weak. Sword
    // weak. Bow weak."), then the rest per target.
    private List<string> Grouped(IEnumerable<(BattleHit Hit, int Order, string Part)> parts)
    {
        var all = parts.ToList();
        var enemies = hits.Where(hit => hit.Hit.Side == BattleSide.Enemy).Select(hit => hit.Hit.Target).Distinct()
            .ToList();
        var shared = enemies.Count < 2 ? [] : all.Select(part => part.Part).Distinct()
            .Where(part => enemies.All(enemy => all.Any(each => each.Hit.Target == enemy && each.Part == part)))
            .ToList();
        var said = new List<string>();
        if (shared.Count > 0)
        {
            said.Add($"All {string.Join(", ", shared)}");
        }
        said.AddRange(Sentences(all.Where(part => part.Hit.Side != BattleSide.Enemy || !shared.Contains(part.Part))));
        return said;
    }

    // Several enemies' bars as one summary by position, in the numbers' order, with no names (#1555, the maintainer's
    // decision of 2026-12-04): "First 5, second 6, third 6 eighths." The position is the hit lines' numbering
    // (ActionHit.Order), left to right on screen with battleScreenOrder (#1447).
    private static string Summary(List<(ActionHit Last, int Steps)> bars)
    {
        var sorted = bars.OrderBy(bar => bar.Last.Order).ToList();
        var lastNumber = sorted.FindLastIndex(bar => bar.Steps < EnemyBar.BarSteps);
        var parts = sorted.Select((bar, at) =>
        {
            var position = HitWords.OrdinalWord(bar.Last.Order + 1);
            position = at == 0 ? position : position.ToLowerInvariant();
            var level = bar.Steps >= EnemyBar.BarSteps
                ? "nearly full"
                : string.Create(CultureInfo.InvariantCulture, $"{bar.Steps}");
            var unit = at != lastNumber ? ""
                : sorted.Count(each => each.Steps < EnemyBar.BarSteps) == 1 && bar.Steps == 1
                    ? " eighth"
                    : " eighths";
            return $"{position} {level}{unit}";
        });
        return string.Join(", ", parts);
    }

    // One sentence per target, its parts joined, the targets in the numbers' order: "Strohl weak, knocked out".
    private List<string> Sentences(IEnumerable<(BattleHit Hit, int Order, string Part)> parts) => parts
        .GroupBy(part => part.Hit.Target)
        .Select(group => (group.First().Hit, group.First().Order, Parts: group.Select(part => part.Part).Distinct()))
        .OrderBy(target => target.Hit.Side == BattleSide.Ally ? 1 : 0)
        .ThenBy(target => target.Order)
        .Select(target => TargetSaidAlone()
            ? Capital(string.Join(", ", target.Parts))
            : $"{TargetOf(target.Hit)} {string.Join(", ", target.Parts)}")
        .ToList();

    // A sentence the start line's target was dropped from starts with a capital: "Missed."
    private static string Capital(string sentence) =>
        sentence.Length == 0 ? sentence : char.ToUpperInvariant(sentence[0]) + sentence[1..];

    // An exception's target: an enemy by the name the cursor gave it when one is known, else as the hit lines label it.
    private string TargetOf(BattleHit hit) =>
        hit.Side == BattleSide.Enemy && names.EnemyName(hit) is { Length: > 0 } name ? name : names.Label(hit);

    // Each party member the action left under LowHpShare of max HP, alive, in party order: "Strohl 3 HP".
    private IEnumerable<string> LowHp() => hits
        .Where(hit => hit.Hit.Side == BattleSide.Ally)
        .GroupBy(hit => hit.Hit.Target)
        .Select(group => group.Last())
        .Where(hit => hit.Hit.HpLeft > 0 && hit.Hit.HpMax is > 0 and var max
            && hit.Hit.HpLeft < max * ActionLines.LowHpShare)
        .OrderBy(hit => hit.Order)
        .Select(hit => string.Create(CultureInfo.InvariantCulture, $"{names.Label(hit.Hit)} {hit.Hit.HpLeft} HP"));

    // Each enemy whose bar the action moved across an eighth, still standing: from before its first hit to after its
    // last, as "about 3 eighths left", with its last hit.
    private IEnumerable<(ActionHit Last, int Steps)> Bars()
    {
        foreach (var group in hits.Where(hit => hit.Hit.Side == BattleSide.Enemy).GroupBy(hit => hit.Hit.Target))
        {
            var first = group.First().Hit;
            var last = group.Last();
            if (last.Hit.HpMax is not (> 0 and var max) || last.Hit.HpLeft <= 0)
            {
                continue;
            }
            var before = EnemyBar.Steps(Math.Clamp(first.HpLeft - first.HpChange, 0, max), max);
            var after = EnemyBar.Steps(last.Hit.HpLeft, max);
            if (before != after)
            {
                yield return (last, after);
            }
        }
    }
}
