using System.Text.RegularExpressions;
using MTGDuel.Server.Decks;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGDuel.Server.Play;

/// <summary>What a seat begins each game with beyond the usual, by the names of the cards (<see cref="HeadStart"/>, as the setup, the log and a saved match have it).</summary>
/// <param name="Lands">Basic lands of its own library in play.</param>
/// <param name="Cards">Cards more in the opening hand.</param>
/// <param name="InPlay">Permanents in play that aren't from the deck.</param>
/// <param name="Worn">What the player wears, by the names in gear.jsonl (<see cref="DeckCatalog.Worn"/>).</param>
public sealed record SeatAhead(int Lands = 0, int Cards = 0, IReadOnlyList<string> InPlay = null, IReadOnlyList<string> Worn = null)
{
    public HeadStart Start(DeckCatalog catalog) => new(Lands, Cards, (InPlay ?? []).Select(x => Known(catalog, x)).ToList(),
        Worn?.Select(x => catalog.Worn(x) ?? throw new ArgumentException($"nobody can wear {x}")).ToList());

    /// <summary>The rules of the house named: each player's own where the card says "you", else one for both.</summary>
    public static IReadOnlyList<HouseRule> House(DeckCatalog catalog, IReadOnlyList<string> names) => names?.Select(name =>
    {
        var card = Known(catalog, name);
        var text = Said(catalog.Rules(name).Value.Rules);
        return new HouseRule(card, Regex.IsMatch(text, @"\byou(rs?)?\b", RegexOptions.IgnoreCase), text);
    }).ToList();

    /// <summary>A card's text in one piece, each line beginning as a sentence does.</summary>
    public static string Said(CardRules rules) => string.Join(" ", rules.Lines.Select(x => x.Text).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => char.ToUpperInvariant(x[0]) + x[1..]));

    static CardDefinition Known(DeckCatalog catalog, string name) => catalog.Definition(name) ?? throw new ArgumentException($"the engine can't run {name}");
}
