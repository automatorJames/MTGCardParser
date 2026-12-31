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
