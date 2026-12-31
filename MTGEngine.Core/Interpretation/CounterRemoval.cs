namespace MTGEngine.Core;

/// <summary>
/// "Remove a counter from target permanent", "remove up to three counters from target creature": counters of no kind said, so of
/// which kinds, and how many of "up to" that many, is the remover's to say as it happens (Hex Parasite, Heartless Act). Likewise of
/// counters moved (Nesting Grounds, Goldberry).
/// </summary>
static class CounterRemoval
{
    /// <summary>Kinds whose loss a permanent or player is better for.</summary>
    static bool Harms(string kind) => kind.StartsWith('-') || kind is "stun" or "poison" or "rad" or "finality" or "slumber" or "doom" or "bounty";

    /// <summary>
    /// How many of each kind <paramref name="remover"/> takes, <paramref name="most"/> together (or, for "one or more", <paramref name="atLeast"/> and any
    /// number beyond): all of them where there's nothing to choose.
    /// </summary>
    public static List<(string Kind, int Taken)> Choose(Game game, PlayerId remover, string from, PlayerId owner, IEnumerable<KeyValuePair<string, int>> counters, int most, bool upTo, ObjectId? on = null, string verb = "Remove", int? atLeast = null)
    {
        // Asked in the order the remover is likeliest to care: what helps an opponent, or harms its own, first.
        bool Wanted(string kind) => Harms(kind) == (owner == remover);
        var kinds = counters.Where(x => x.Value > 0 && !Game.IsMarkerCounter(x.Key)).OrderBy(x => Wanted(x.Key) ? 0 : 1).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
        var taken = new List<(string, int)>();
        var needed = upTo ? 0 : Math.Min(most, atLeast ?? most);
        for (var i = 0; i < kinds.Count && most > 0; i++)
        {
            var (kind, have) = kinds[i];
            var limit = Math.Min(have, most);
            var least = Math.Max(0, Math.Min(limit, needed - kinds.Skip(i + 1).Sum(x => x.Value)));
            var take = least == limit ? limit
                : Math.Clamp(game.Decide(new ChooseNumber(remover, $"{verb} how many {kind} counters from {from}?", least, limit, on) { Suggested = Wanted(kind) ? limit : least }).Number, least, limit);
            if (take > 0)
                taken.Add((kind, take));
            most -= take;
            needed = Math.Max(0, needed - take);
        }
        return taken;
    }

    /// <summary>
    /// "Remove two +1/+1 counters from among creatures you control": so many in all of the group's, not from each of it. (One counter of each of a
    /// group, "remove a time counter from each other card you own in exile", is read alike but for the number.)
    /// </summary>
    public static bool IsFromAmong(CounterSpec counters) =>
        counters.Prefix == "UpTo" || counters.Count is Fixed { Value: > 1 } or Variable or Special { Kind: "AnyNumber" or "OneOrMore" };

    /// <summary>The fewest and the most counters "two", "up to three", "any number of" and "one or more" are.</summary>
    public static (int Least, int Most) Bounds(CounterSpec counters, EffectContext ctx) => counters.Count switch
    {
        Special { Kind: "AnyNumber" } => (0, int.MaxValue),
        Special { Kind: "OneOrMore" } => (1, int.MaxValue),
        var count => (Quantities.Evaluate(count, ctx) ?? 1) is var number && counters.Prefix == "UpTo" ? (0, number) : (number, number),
    };

    /// <summary>
    /// Removes counters of <paramref name="kind"/> (null: of any) from among <paramref name="holders"/>, how many of each being <paramref name="remover"/>'s
    /// to say, and tells how many that were: <paramref name="most"/> at the most, and <paramref name="least"/> where there are that many.
    /// </summary>
    public static int FromAmong(Game game, PlayerId remover, IEnumerable<ObjectId> holders, string kind, int least, int most)
    {
        var held = holders.Select(game.State.Object).Where(x => x is not null).SelectMany(x => x.CounterMap
            .Where(c => c.Value > 0 && (kind is null ? !Game.IsMarkerCounter(c.Key) : c.Key == kind))
            .OrderBy(c => Harms(c.Key) == (x.Controller == remover) ? 0 : 1).ThenBy(c => c.Key, StringComparer.Ordinal)
            .Select(c => (Holder: x, Kind: c.Key, Have: c.Value))).ToList();
        var taken = 0;
        for (var i = 0; i < held.Count && taken < most; i++)
        {
            var (holder, its, have) = held[i];
            var limit = Math.Min(have, most - taken);
            var needed = Math.Clamp(least - taken - held.Skip(i + 1).Sum(x => x.Have), 0, limit);
            var take = needed == limit ? limit
                : Math.Clamp(game.Decide(new ChooseNumber(remover, $"Remove how many {its} counters from {holder.Card.Name}?", needed, limit, holder.Id)
                    { Suggested = most == int.MaxValue || Harms(its) == (holder.Controller == remover) ? null : needed }).Number, needed, limit);
            if (take > 0)
                game.Emit(new CountersChanged(holder.Id, its, -take));
            taken += take;
        }
        return taken;
    }

    /// <summary>The counters a player has, poison and energy among them.</summary>
    public static IEnumerable<KeyValuePair<string, int>> Of(PlayerState player) =>
        [new("poison", player.Poison), new("energy", player.Energy), .. player.Counters ?? System.Collections.Immutable.ImmutableDictionary<string, int>.Empty];

    public static GameEvent Loss(PlayerId player, string kind, int amount) => kind switch
    {
        "poison" => new PoisonChanged(player, -amount),
        "energy" => new EnergyChanged(player, -amount),
        _ => new PlayerCountersChanged(player, kind, -amount),
    };
}
