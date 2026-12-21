using System.Globalization;

namespace Metaphor.FieldWalk;

/// <summary>Walks one dungeon stage that has a walk (#2037): its legs in turn (#2397), each from where the one before
/// stopped and with the flags it left, then its goal. The stage is reached when every walk is.</summary>
public static class StageRun
{
    /// <summary>The walk of <paramref name="plan"/> over <paramref name="stages"/>, each leg played by a new player from
    /// <paramref name="player"/>; <paramref name="played"/> hears each leg's summary and session as it ends.</summary>
    public static StageWalk Walk(
        StageWalks stages, StagePlan plan, Func<IWalkPlayer> player, string settings, Action<WalkSummary, WalkSession>? played = null)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(player);
        if (plan is not { Goal: { } goal, Start: { } start })
        {
            throw new ArgumentException($"stage 0x{plan.Flag:x} has no walk: {plan.Problem}", nameof(plan));
        }
        var name = string.Create(CultureInfo.InvariantCulture, $"flag 0x{plan.Flag:x}");
        var legs = (plan.Legs ?? []).Select(leg => (leg.Goal, Name: string.Create(CultureInfo.InvariantCulture,
            $"{name}, {leg.Thing} (0x{leg.Goal.Flag:x})"))).Append((Goal: goal, Name: name)).ToList();
        var (at, flags) = (start, plan.Flags);
        long milliseconds = 0;
        var presses = 0;
        var crossed = new List<string>();
        for (var i = 0; i < legs.Count; i++)
        {
            var (leg, legName) = legs[i];
            var last = i == legs.Count - 1;
            using var field = VirtualField.Start(stages.Fixture(leg, at, flags), settings);
            var session = new WalkSession(field, Sweep.StageBudgetMilliseconds);
            var walker = player();
            walker.Play(session);
            var summary = WalkSummary.Of(legName, walker.Name, session);
            played?.Invoke(summary, session);
            milliseconds += summary.Milliseconds;
            presses += summary.ObjectivePresses;
            if (Sweep.Crossed(field.Game) is { Length: > 0 } used)
            {
                crossed.Add(used);
            }
            var game = field.Game;
            if (!summary.Reached)
            {
                var why = Sweep.Reason(session, summary);
                return new(plan.Flag, plan.Row, plan.Trigger, start.Map, goal.Map, game.Map.Id, false, milliseconds, presses,
                    last ? why : $"on the way to {legName[(name.Length + 2)..]}: {why}", string.Join(", ", crossed));
            }
            if (last)
            {
                return new(plan.Flag, plan.Row, plan.Trigger, start.Map, goal.Map, game.Map.Id, true, milliseconds, presses,
                    Sweep.WalkedOn(session), string.Join(", ", crossed));
            }
            (at, flags) = (new Arrival(game.Map.Id, game.X, game.Y, game.Z, game.Heading), game.Flags);
        }
        throw new InvalidOperationException("a stage's walk ends at its goal");
    }
}
