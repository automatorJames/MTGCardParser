using MTGEngine.Agents.Heuristics;

namespace ConsoleUtility;

/// <summary>
/// <c>profilecheck rules.jsonl [decks=premodern]</c>: each playable tournament deck's <see cref="DeckProfile"/> beside the
/// archetype it was filed under, to check that the profile, read from the cards alone, names decks as a player would.
/// </summary>
static class ProfileCommands
{
    public static void Check(string rulesPath, IEnumerable<string> settings)
    {
        var options = settings.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        var format = options.GetValueOrDefault("decks", "premodern");
        var decks = NetDecks.Load(rulesPath, "decks").Where(x => x.Format == format && x.Playable).OrderBy(x => x.Archetype).ThenBy(x => x.Id).ToList();
        Console.WriteLine($"{"archetype",-28} {"kind",-10} lands crea   mv cheap  ctr  rem swp flow rean fat storm red gy manac");
        foreach (var deck in decks)
        {
            var p = DeckProfile.Of(deck.Deck.Cards);
            Console.WriteLine($"{deck.Archetype,-28} {p.Kind,-10} {p.Lands,5} {p.Creatures,4:P0} {p.ManaValue,4:F1} {p.Cheap,5:P0} {p.Counters,4:P0} {p.Removal,4:P0} {p.Sweepers,3:P0} {p.CardFlow,4:P0} {p.Reanimation,4} {p.Fatties,3} {p.Storm,5} {p.Reducers,3} {p.Graveyard,2} {p.ManaCreatures,5}");
        }
        Console.WriteLine();
        foreach (var kind in decks.GroupBy(x => DeckProfile.Of(x.Deck.Cards).Kind).OrderBy(x => x.Key))
            Console.WriteLine($"{kind.Key}: {string.Join(", ", kind.Select(x => x.Archetype).Distinct())}");
    }
}
