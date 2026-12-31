namespace MTGWorld.Server;

/// <summary>
/// What a draft of a set is played with, as far as anybody still knows how it was done: whole packs as they were sold, one
/// after another, three to a player. The big sets are drafted alone and the small ones after the big one they followed: Tempest, Tempest, Stronghold, and then
/// Tempest, Stronghold, Exodus. Homelands came last after two packs of a big set, as at the Pro Tour in Los Angeles of 1996 (there the
/// Fourth Edition, which isn't among our sets). How the first four sets of eights were drafted when they were new nobody wrote down. Whoever
/// drafts Fallen Empires alone now takes six packs each and opens two at a time, and so it is done here with all four. Nor is it known for Alpha: a third of its packs are basic lands, so that it
/// takes four of them to come by as many cards to play with as three hold of any other set.
/// </summary>
/// <param name="Packs">The packs of each round, for everyone: one, or two opened together.</param>
public sealed record Mix(CardSet Set, IReadOnlyList<IReadOnlyList<CardSet>> Packs)
{
    /// <summary>The packs of the sets that aren't drafted alone, one a round, the newest last.</summary>
    static readonly Dictionary<string, string> With = new()
    {
        ["hml"] = "ice ice hml", ["all"] = "ice ice all", ["vis"] = "mir mir vis", ["wth"] = "mir vis wth", ["sth"] = "tmp tmp sth", ["exo"] = "tmp sth exo",
        ["ulg"] = "usg usg ulg", ["uds"] = "usg ulg uds", ["nem"] = "mmq mmq nem", ["pcy"] = "mmq nem pcy", ["pls"] = "inv inv pls", ["apc"] = "inv pls apc",
        ["tor"] = "ody ody tor", ["jud"] = "ody tor jud", ["lgn"] = "ons ons lgn", ["scg"] = "ons lgn scg",
    };

    public static Mix Of(CardSet set, Calendar calendar) => new(set, With.TryGetValue(set.Code, out var others)
        ? [.. others.Split(' ').Select(x => new[] { calendar.Set(x) })]
        : [.. Enumerable.Range(0, set.Sheets[0].Any(x => Starters.IsFree(x.Name) && x.Copies > 1) ? 4 : 3).Select(_ => Enumerable.Repeat(set, Pack.IsSmall(set) ? 2 : 1).ToArray())]);

    /// <summary>How many packs everyone opens at once.</summary>
    public int AtOnce => Packs[0].Count;

    /// <summary>How many cards everyone picks.</summary>
    public int Cards => Packs.Sum(x => x.Sum(p => p.Booster.Count));

    /// <summary>Which set the packs of each round are of, in words.</summary>
    public IReadOnlyList<string> Names => [.. Packs.Select(x => x[0].Name)];

    /// <summary>
    /// What it costs to sit down: the packs at a shop's price and two fifths as much again for the table and the prizes, in fives. Someone who takes
    /// nothing but the dearest card of every pack, loses every match and carries each card to whoever gives most for it mustn't come to as much.
    /// </summary>
    public int Fee(Market market) => (int)Math.Round(Packs.Sum(x => x.Sum(p => Pack.Worth(p, market))) * Pack.Share * 1.4 / 5) * 5;

    /// <summary>What it costs when the shop lends the cards.</summary>
    public int LentFee(Market market) => Math.Clamp((int)Math.Round(Packs.Average(x => x.Sum(p => Pack.Worth(p, market))) * 0.35 / 5) * 5, 60, 120);
}
