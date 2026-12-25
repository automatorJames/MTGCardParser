using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>A creature of an early set that roams the overworld, and the deck it plays, which is built about its own card.</summary>
public sealed class Rival(string name, string deckName, string cards)
{
    public string Name => name;
    public string DeckName => deckName;
    public IReadOnlyList<DeckEntry> Deck { get; } = [.. cards.Split("; ").Select(x => new DeckEntry(x[(x.IndexOf(' ') + 1)..], int.Parse(x[..x.IndexOf(' ')])))];
}

/// <summary>
/// The decks of the mobs: forty cards each, from any set, old ones first, and a file to a set. Who roams where, how strong each is and how
/// it looks is the client's (src/world/mobs.ts), which goes by the same names. Guards,
/// ambushers and couriers have decks of their own (<see cref="Waylayers"/>).
/// </summary>
public static class Rivals
{
    public static readonly IReadOnlyList<Rival> All =
    [
        .. AlphaRivals.All, .. ArabianRivals.All, .. AntiquitiesRivals.All, .. LegendsRivals.All, .. DarkRivals.All,
        .. FallenRivals.All, .. IceAgeRivals.All, .. HomelandsRivals.All, .. AlliancesRivals.All, .. MirageRivals.All,
        .. VisionsRivals.All, .. WeatherlightRivals.All, .. TempestRivals.All, .. StrongholdRivals.All, .. ExodusRivals.All,
        .. SagaRivals.All, .. LegacyRivals.All, .. DestinyRivals.All, .. MasquesRivals.All, .. NemesisRivals.All,
        .. ProphecyRivals.All, .. InvasionRivals.All, .. PlaneshiftRivals.All, .. ApocalypseRivals.All, .. OdysseyRivals.All,
        .. TormentRivals.All, .. JudgmentRivals.All, .. OnslaughtRivals.All, .. LegionsRivals.All, .. ScourgeRivals.All,
    ];

    static readonly Dictionary<string, Rival> ByName = All.ToDictionary(x => x.Name);
    public static Rival Of(string name) => ByName.GetValueOrDefault(name ?? "") ?? Young.Of(name ?? "");
}

public static class Ante
{
    /// <summary>
    /// A card of a deck at random, each copy as likely as the next. Basic lands are left out, since they cost nothing and
    /// would be no stake, unless there is nothing else.
    /// </summary>
    public static string Draw(Random chance, IReadOnlyList<DeckEntry> deck)
    {
        var stakes = deck.Where(x => !Starters.IsFree(x.Name)).ToList();
        if (stakes.Count == 0)
            stakes = [.. deck];
        var at = chance.Next(Math.Max(1, stakes.Sum(x => x.Count)));
        return stakes.FirstOrDefault(x => (at -= x.Count) < 0)?.Name;
    }
}
