using System.Text.RegularExpressions;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Lines about what is done before the game: drafting ("draft this card face up", "reveal this card as you draft it and note …", "as you draft a creature card, you may reveal it, note its
/// name") and what a deck must be like for a companion ("companion — each nonland card in your starting deck has a different name"). In
/// the game they do nothing, and neither does what a permanent has from notes taken in the draft, as there are none.
/// (And "choose two players", where there are only two.)
/// </summary>
public static class BeforeTheGame
{
    static readonly Regex _before = new(
        @"^(?:companion — |draft this card face up\.|reveal this card as you draft it\b(?!\. (?:the player to your right|reveal the next card))|as you draft a |as this \w+ enters, choose two players\.$|during the draft, |before you shuffle your deck to start the game, "
        + @"|(?:as long as you control|other creatures you control|this creature (?:enters|attacks)) [^.]*\byou noted for cards named )",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static bool Says(string line) => line is not null && _before.IsMatch(line);
}
