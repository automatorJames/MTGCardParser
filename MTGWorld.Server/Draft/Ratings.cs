using System.Text.Json;
using System.Text.RegularExpressions;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGEngine.Core;

namespace MTGWorld.Server;

/// <summary>What a drafter sees in a card: how good it is among forty cards, from 0 to 10 with 5 for a decent creature, what it takes to cast it, and what a shop asks for it.</summary>
public sealed record DraftCard(string Name, double Score, string Colors, IReadOnlyDictionary<char, int> Pips, int Cost, bool Creature, bool Land, int Price);

/// <summary>
/// How good a card is in a draft. What cards are worth on the market (WorldCardValue) comes from tournaments, where nobody
/// plays a Craw Wurm; in a draft one is glad of it. So a card is judged here by what is printed on it:
///
/// - a creature by its power and toughness against what its cost usually buys, somewhat more for being big, and then by its
///   words: flying counts for as much as the power it carries, and so on down to the drawbacks;
/// - another spell by the best thing it does: killing a creature first, then taking one, drawing cards, making tokens, and
///   far below them tricks, auras, and whatever only works against one color;
/// - a small nod to its rarity and to what tournaments thought of it.
/// </summary>
public sealed partial class Ratings(CardPool pool, CardCatalog catalog, DeckCatalog decks, Market market)
{
    readonly Dictionary<string, DraftCard> _cards = [];
    readonly Lock _lock = new();

    public DraftCard Of(string name)
    {
        lock (_lock)
            return _cards.TryGetValue(name, out var card) ? card : _cards[name] = Rate(name);
    }

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Reminder();

    [GeneratedRegex(@"\bthis (creature|enchantment|artifact|aura|land|permanent)\b")]
    private static partial Regex Itself();

    DraftCard Rate(string name)
    {
        var (card, rules) = (pool.Card(name), decks.Definition(name));
        if (card is null || rules is null)
            return new DraftCard(name, 0, "", new Dictionary<char, int>(), 0, false, false, 0);
        var text = "";
        if (catalog.Lookup([name]).TryGetValue(name, out var entry) && entry.GetProperty("faces")[0].TryGetProperty("oracleText", out var oracle) && oracle.ValueKind == JsonValueKind.String)
            text = Itself().Replace(Reminder().Replace(oracle.GetString(), "").Replace(name, "~").ToLowerInvariant(), "~");
        var pips = card.ManaCost.Where("WUBRG".Contains).GroupBy(x => x).ToDictionary(x => x.Key, x => x.Count());
        var land = rules.IsLand;
        var cost = (int)card.ManaValue;
        var value = market.Of(name);
        var score = land ? Land(text) : rules.IsCreature ? Creature(rules, text, cost, card.ManaCost.Contains("{X}")) : Spell(card.Types.ToHashSet(), card.TypeLine, text, cost);
        if (!land)
            score += 0.15 * (value?.Rarity ?? 0) + Math.Clamp(((double)(value?.Strength ?? 0) - 45) / 60, -0.5, 0.6);
        // The colors it has and those it costs: one that is devoid has none, and is no easier to cast for that.
        return new DraftCard(name, Math.Clamp(score, 0, 10), string.Concat(card.Colors.Select(x => x[0]).Union(pips.Keys).Order()), pips, cost, rules.IsCreature, land, value?.Price ?? 0);
    }

    static bool Has(string text, string pattern) => Regex.IsMatch(text, pattern);

    static double Number(string word) => word switch { "a" or "an" or "one" => 1, "two" => 2, "three" => 3, "four" => 4, "five" => 5, "x" => 3, _ => double.TryParse(word, out var x) ? x : 1 };

    static double Land(string text) => Regex.Matches(text, @"add ([^.]*)").SelectMany(x => Regex.Matches(x.Groups[1].Value, "{[wubrg]}").Select(m => m.Value)).Distinct().Count() >= 2 ? 3.5 : 1.5;

    static double Creature(CardDefinition card, string text, int cost, bool open)
    {
        double Size(int? size, string printed) => printed?.Contains('*') == true ? 2.5 : size ?? 1;
        var (power, toughness) = (Size(card.Power, card.PrintedPower), Size(card.Toughness, card.PrintedToughness));
        if (open)
            (cost, power, toughness) = (cost + 3, power + 2.5, toughness + 2.5);
        // Nothing by itself: it comes with counters, or as another's likeness.
        if (Regex.Match(text, @"enters with (\w+) \+1/\+[01] counters?") is { Success: true } counters && !open)
            (power, toughness) = (power + Number(counters.Groups[1].Value), toughness + (counters.Value.Contains("+1/+1") ? Number(counters.Groups[1].Value) : 0));
        else if (Has(text, @"enter as a copy"))
            (power, toughness) = (4, 4);
        var wall = Has(text, @"\bdefender\b|~ can't attack\b(?! unless| if)");
        // One far too big for its cost has some catch to it, and one far too small is there for what it does.
        var body = Math.Clamp(power * (wall ? 0.2 : 1) + 0.8 * toughness - 0.3 - 1.35 * cost, -1.8, 2.6);
        var score = 3.9 + 0.8 * body + 0.25 * Math.Min(cost, 6);
        void If(string pattern, double worth)
        {
            if (Has(text, pattern))
                score += worth;
        }
        if (wall)
            score -= 0.8;
        else if (power < 1.5)
            score -= power < 1 ? 1.5 : 0.9;
        if (cost >= 7)
            score -= 0.7 * (cost - 6);
        var fighting = wall ? 0.2 : power;
        If(@"(^|\n|, )flying\b", 0.6 + 0.6 * fighting);
        If(@"(^|\n|, )shadow\b|~ can't be blocked(\.|$)", 0.4 + 0.5 * fighting);
        If(@"(^|\n|, )fear\b|can't be blocked except", 0.2 + 0.35 * fighting);
        If(@"walk\b", 0.2 + 0.15 * fighting);
        If(@"first strike", 0.7);
        If(@"(^|\n|, )trample", 0.15 * fighting);
        If(@"(^|\n|, )(haste|vigilance)", 0.4);
        If(@"protection from", 0.6);
        If(@"regenerate ~", 1);
        If(@"flanking|provoke|(^|\n|, )banding", 0.3);
        If(@"\+1/\+0 until end of turn", 0.5);
        If(@": [^\n]*\+1/\+1 until end of turn", 1.2);
        If(@"morph \{", 0.5 + 0.15 * Math.Max(0, cost - 3));
        If(@"cycling", 0.4);
        // What it does besides fighting.
        If(@"\{t\}[^:\n]*: [^\n]*deals? (\d|x) damage to (any target|target creature|target attacking)", 2.4);
        If(@"\{t\}[^:\n]*: [^\n]*destroy target (creature|\w+ creature|nonblack|permanent)", 2.4);
        If(@"\{t\}[^:\n]*: tap target (creature|permanent)", 1.8);
        If(@"\{t\}[^:\n]*: (add|draw)", 0.8);
        If(@"\{t\}[^:\n]*: [^\n]*prevent", 0.4);
        If(@"(when|whenever) ~ (enters|dies|is turned face up)[^\n]*(destroy target (\w+ )?creature|deals? \d damage to (any target|target creature))", 2.2);
        If(@"when ~ enters[^\n]*(draw (a|two|three)|search your library|return target)", 1.1);
        If(@"when ~ enters[^\n]*(create|discards?)", 0.9);
        If(@"deals (combat )?damage to (a player|an opponent)[^\n]*(discards?|draw)", 1);
        If(@"other creatures you control get \+|creatures you control get \+|sliver[^\n]*get \+", 1.1);
        If(@"whenever ~ becomes blocked|whenever ~ blocks[^\n]*destroy", 0.5);
        // And what it costs.
        If(@"cumulative upkeep", -1.4);
        If(@"at the beginning of your upkeep, (sacrifice|~ deals|you lose)", -1.1);
        If(@"(^|\n)echo", -0.6);
        If(@"can't attack unless|when you control no", -1.8);
        If(@"doesn't untap during", -1.1);
        If(@"~ can't block", -0.7);
        If(@"attacks each (turn|combat) if able", -0.4);
        If(@"when ~ enters[^\n]*(sacrifice (it|~|a|two)|return a)|as an additional cost|fading", -1.1);
        If(@"when ~ attacks[^\n]*sacrifice|sacrifice ~ at end|sacrifice it at end", -1.6);
        If(@"deals \d damage to you", -0.4);
        If(@"if ~ (would|is) [^\n]*skip|you skip", -1.5);
        return score;
    }

    static double Spell(HashSet<string> types, string typeLine, string text, int cost)
    {
        var aura = typeLine.Contains("Aura");
        var quick = types.Contains("Instant") || types.Contains("Sorcery");
        var best = aura ? 1.8 : types.Contains("Artifact") ? 2.6 : quick ? 2.3 : 1.9;
        void Does(string pattern, Func<Match, double> worth)
        {
            if (Regex.Match(text, pattern) is { Success: true } match)
                best = Math.Max(best, worth(match));
        }
        var late = 0.35 * Math.Max(0, cost - 2);
        // Getting rid of a creature.
        Does(@"(destroy|exile) target (creature|permanent|nonblack|nonartifact|nonwhite|attacking|blocking|tapped)\b(?! with| you (own|control))", _ => 8 - late);
        Does(@"destroy target (\w+ )?creature with", _ => 4.5);
        Does(@"deals? (\d+|x) damage (to (any target|target creature|target attacking|up to)|divided)", x => (x.Groups[1].Value == "x" ? 8.2 : 4.6 + 0.9 * Math.Min(5, Number(x.Groups[1].Value))) - (x.Groups[1].Value == "x" ? 0 : 0.35 * Math.Max(0, cost - 1)));
        Does(@"deals? (\d+|x) damage to target (player|opponent)", _ => 2.8);
        Does(@"(enchanted|target) creature (gets|gains) -(\d+|x)/-(\d+|x)", x => (x.Groups[4].Value == "0" ? 2.6 : 4.4 + Math.Min(4, Number(x.Groups[4].Value))) - 0.35 * Math.Max(0, cost - 1));
        Does(@"enchanted creature can't attack or block|enchanted creature can't block or attack", _ => 7.4);
        Does(@"enchanted creature can't attack", _ => 5.2);
        Does(@"enchanted creature doesn't untap", _ => 6.4);
        Does(@"(you )?(gain )?control (of )?(enchanted|target) (creature|permanent)(?! you control)", _ => text.Contains("until end of turn") ? 4 : 8.8 - 0.2 * late);
        Does(@"(target (player|opponent)|defending player) sacrifices (a|an attacking) creature", _ => 6 - late);
        Does(@"(destroy|exile) all (nonartifact |nonblack |nonwhite )?creatures|damage to each creature|all creatures get -", _ => 6.4);
        // Making more of what one has.
        Does(@"draws? (two|three|four|five|x) cards", x => 4 + 0.9 * Number(x.Groups[1].Value) - late);
        Does(@"create (a|an|one|two|three|four|x) (\d+)/(\d+)[^.]*creature token", x => 3.4 + 0.9 * Math.Min(3, Number(x.Groups[1].Value)) * (Number(x.Groups[2].Value) + 0.8 * Number(x.Groups[3].Value)) * 0.7 - 0.45 * cost + (text.Contains("flying") ? 1 : 0));
        Does(@"return (target|two|up to two) creature cards? [^.]*to (your|its owner's) hand", _ => 3.8);
        Does(@"(return|put) (target|enchanted) creature card [^.]*(to|onto) the battlefield", _ => 5);
        Does(@"creatures you control get \+(\d)", x => text.Contains("until end of turn") ? 3.8 : 5.4);
        Does(@"discards? (two|three|x) cards|discards (that card|a card)", x => x.Groups[1].Success && x.Groups[1].Value != "" ? 4.4 : 3.2);
        Does(@"counter target (creature )?spell(\.| unless)", _ => 4.4);
        Does(@"return target (nonland |nontoken )?(creature|permanent)[^.]* to (its|their) owner's hand", _ => 4);
        Does(@"\{t\}: add", _ => cost <= 3 ? 4.3 : 3.2);
        Does(@"search your library for (a|two|up to two) basic land", _ => 3.7);
        Does(@"\{t\}[^:\n]*: [^\n]*deals? (\d|x) damage to (any target|target creature)", _ => 6.6 - 0.3 * late);
        Does(@"\{t\}[^:\n]*: (tap target creature|draw)", _ => 5.4);
        // The small change.
        Does(@"target creature gets \+(\d+|x)/\+(\d+|x)", x => 2.6 + 0.35 * Math.Min(4, Number(x.Groups[1].Value)));
        Does(@"enchanted creature gets \+(\d+)/\+(\d+)", x => 2.2 + 0.3 * (Number(x.Groups[1].Value) + Number(x.Groups[2].Value)) - 0.2 * cost);
        Does(@"enchanted creature (gets [^.]*and )?has (flying|\w+walk|shadow|fear)", _ => 3);
        Does(@"destroy target artifact or enchantment", _ => 2.8);
        if (Has(text, @"draw a card") && best < 6)
            best += quick || aura ? 0.7 : 0.5;
        if (aura && Has(text, @"return ~ to its owner's hand"))
            best += 0.6;
        if (Has(text, @"cycling|buyback|flashback|kicker"))
            best += 0.6;
        // Good against some, and against others no card at all.
        if (Has(text, @"if it's (white|blue|black|red|green)"))
            best = Math.Min(best, 2.4);
        if (Has(text, @"(?<!non)\b(white|blue|black|red|green) (creature|permanent|spell|source|enchantment)s?") && !Has(text, @"create|white, blue"))
            best = Math.Min(best, 2.4);
        if (Has(text, @"(destroy|all|target) (all )?(plains|islands?|swamps?|mountains?|forests?)\b") || (best < 3 && Has(text, @"destroy (target|all) (land|enchantment)s?|artifacts?")))
            best = Math.Min(best, 1.8);
        if (Has(text, @"skip your|you lose the game|cumulative upkeep|players? (can't|don't)|ante"))
            best -= 0.8;
        return best;
    }
}
