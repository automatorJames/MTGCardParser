using System.Text.RegularExpressions;
using MTGDuel.Server.Decks;
using MTGEngine.Core;

namespace MTGDuel.Server.Play;

/// <summary>What a seat begins each game with beyond the usual, by the names of the cards (<see cref="HeadStart"/>, as the setup, the log and a saved match have it).</summary>
/// <param name="Lands">Basic lands of its own library in play.</param>
/// <param name="Cards">Cards more in the opening hand.</param>
/// <param name="InPlay">Permanents in play that aren't from the deck.</param>
public sealed record SeatAhead(int Lands = 0, int Cards = 0, IReadOnlyList<string> InPlay = null)
{
    public HeadStart Start(DeckCatalog catalog) => new(Lands, Cards, (InPlay ?? []).Select(x => Known(catalog, x)).ToList());

    /// <summary>The rules of the house named: each player's own where the card says "you", else one for both.</summary>
    public static IReadOnlyList<HouseRule> House(DeckCatalog catalog, IReadOnlyList<string> names) => names?.Select(name =>
    {
        var card = Known(catalog, name);
        var text = string.Join(" ", catalog.Rules(name).Value.Rules.Lines.Select(x => x.Text).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => char.ToUpperInvariant(x[0]) + x[1..]));
        return new HouseRule(card, Regex.IsMatch(text, @"\byou(rs?)?\b", RegexOptions.IgnoreCase), text);
    }).ToList();

    static CardDefinition Known(DeckCatalog catalog, string name) => catalog.Definition(name) ?? throw new ArgumentException($"the engine can't run {name}");
}
