namespace MTGWorld.Server;

/// <summary>
/// What a draft of a set is played with: three packs of fifteen for everyone, and the sets each is made of. The big sets are
/// drafted alone and the small ones after the big one they followed, as it was done: Tempest, Tempest, Stronghold, and then
/// Tempest, Stronghold, Exodus. The packs of eight are filled up to fifteen from a neighbor that came before.
/// </summary>
public sealed record Mix(CardSet Set, IReadOnlyList<IReadOnlyList<(CardSet Set, Recipe Recipe)>> Packs)
{
    public const int Rounds = 3;
    public const int Cards = 15;

    /// <summary>What a pack of eight lacks of a usual fifteen. Its own two uncommons may be rares, which will do.</summary>
    static readonly Recipe Filling = new(5, 2, 0);

    /// <summary>The packs of the sets drafted with others, the newest last. Homelands can't be drafted alone, whatever one thinks of it.</summary>
    static readonly Dictionary<string, string> With = new()
    {
        ["hml"] = "ice ice hml", ["all"] = "ice ice all", ["vis"] = "mir mir vis", ["wth"] = "mir vis wth", ["sth"] = "tmp tmp sth", ["exo"] = "tmp sth exo",
        ["ulg"] = "usg usg ulg", ["uds"] = "usg ulg uds", ["nem"] = "mmq mmq nem", ["pcy"] = "mmq nem pcy", ["pls"] = "inv inv pls", ["apc"] = "inv pls apc",
        ["tor"] = "ody ody tor", ["jud"] = "ody tor jud", ["lgn"] = "ons ons lgn", ["scg"] = "ons lgn scg",
    };

    static readonly Dictionary<string, string> Neighbors = new() { ["arn"] = "lea", ["atq"] = "lea", ["drk"] = "leg", ["fem"] = "leg" };

    public static Mix Of(CardSet set, Calendar calendar)
    {
        IReadOnlyList<(CardSet, Recipe)> Made(string code) => Neighbors.TryGetValue(code, out var other)
            ? [(calendar.Set(code), Pack.Small), (calendar.Set(other), Filling)]
            : [(calendar.Set(code), Pack.Usual)];
        return new Mix(set, [.. (With.GetValueOrDefault(set.Code) ?? $"{set.Code} {set.Code} {set.Code}").Split(' ').Select(Made)]);
    }

    /// <summary>What each of the three packs is, in words.</summary>
    public IReadOnlyList<string> Names => [.. Packs.Select(x => string.Join(" and ", x.Select(p => p.Set.Name)))];

    /// <summary>
    /// What it costs to sit down: the packs at a shop's price and two fifths as much again for the table and the prizes, in fives. Someone who takes
    /// nothing but the dearest card of every pack, loses every match and carries each card to whoever gives most for it mustn't come to as much.
    /// </summary>
    public int Fee(Market market) => (int)Math.Round(Packs.Sum(x => Pack.Worth(x, market)) * Pack.Share * 1.4 / 5) * 5;

    /// <summary>What it costs when the shop lends the cards.</summary>
    public int LentFee(Market market) => Math.Clamp((int)Math.Round(Packs.Average(x => Pack.Worth(x, market)) * 0.35 / 5) * 5, 60, 120);
}
