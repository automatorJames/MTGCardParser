using System.Text.RegularExpressions;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Modes that only say what something is, and a line above them that says what is made so: "choose one at random. create a red and white
/// creature token with those characteristics. • 3/1 human warrior with trample and haste", "choose one. until end of turn, target creature
/// you control has that base power and toughness, becomes that creature type, and gains that ability. • 1/3 turtle with hexproof", "choose up to two. return those cards from your graveyard to your hand. • target artifact card". Each mode
/// is read as the whole sentence, and the line above as the choice alone.
/// </summary>
public static class ThoseCharacteristics
{
    static readonly Regex _created = new(@" create an? (?:(?<colors>[\w ]+?) )?creature token with those characteristics\.", RegexOptions.IgnoreCase);
    static readonly Regex _became = new(@" until end of turn, (?<who>target [^,.]+) has that base power and toughness, becomes that creature type, and gains that ability\.", RegexOptions.IgnoreCase);
    static readonly Regex _moved = new(@"(?<=^choose [\w ]+\.) return those cards from your graveyard to your hand\.", RegexOptions.IgnoreCase);
    static readonly Regex _card = new(@"^• (?<what>target \w+ card)\.$", RegexOptions.IgnoreCase);
    static readonly Regex _mode = new(@"^• (?<stats>\d+/\d+) (?<kind>[\w ]+?) with (?<has>.+?)\.?$", RegexOptions.IgnoreCase);

    /// <summary><paramref name="line"/> of a card whose text is <paramref name="card"/> in full sentences, or null where it isn't such a line.</summary>
    public static string Whole(string card, string line)
    {
        if (card is null || line is null)
            return null;
        if (_created.IsMatch(line) || _became.IsMatch(line) || _moved.IsMatch(line))
            return _moved.Replace(_became.Replace(_created.Replace(line, ""), ""), "");
        // "Choose up to two. return those cards from your graveyard to your hand. • target artifact card."
        if (_card.Match(line) is { Success: true } named)
            return card.Split('\n').Any(x => _moved.IsMatch(x.Trim())) ? $"• return {named.Groups["what"].Value} from your graveyard to your hand." : null;
        if (_mode.Match(line) is not { Success: true } mode)
            return null;
        var (stats, kind, has) = (mode.Groups["stats"].Value, mode.Groups["kind"].Value, mode.Groups["has"].Value);
        if (_created.Match(card) is { Success: true } made)
        {
            var colors = made.Groups["colors"].Success ? made.Groups["colors"].Value + " " : "";
            return $"• create a {stats} {colors}{kind} creature token with {has}{(has.EndsWith('"') ? "" : ".")}";
        }
        return _became.Match(card) is { Success: true } became ? $"• {became.Groups["who"].Value} becomes a {kind} with base power and toughness {stats} and gains {has} until end of turn." : null;
    }
}
