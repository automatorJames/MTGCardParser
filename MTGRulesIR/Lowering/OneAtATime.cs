using System.Text.RegularExpressions;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A sentence that says several things of one subject, as a sentence for each: "equipped creature gets +3/+1 and must be blocked by an eldrazi
/// if able", "each creature you control has vigilance if it's white, hexproof if it's blue, …", "you gain x life if {g} was spent to cast
/// this spell and x life if {w} was spent to cast this spell". And phrases the grammar knows in other words. Each is tried only where the
/// line isn't read as it stands (<see cref="OtherWords"/>).
/// </summary>
public static class OneAtATime
{
    const string Verb = @"(?:gets?|has|have|is|are|can't|can|loses?|must|costs?|doesn't)";

    static readonly (Regex Said, string Known)[] _phrases =
    [
        (Of(@"\bmana of any type can be spent to\b"), "you may spend mana as though it were mana of any type to"),
        (Of(@"\bpay the activation costs of (this \w+|\{this\})'s abilities\b"), "activate abilities of $1"),
        (Of(@"\bactivate (this \w+|\{this\})'s abilities\b"), "activate abilities of $1"),
        (Of(@"\bprotection from ([\w ]+?) and from "), "protection from $1 and protection from "),
        // "Creature spells you cast gain offspring {2} as you cast them."
        (Of(@"\bgain ([^.,""]+?) as you cast them\b"), "have $1"),
        (Of(@"\bwith an additional x (\S+ )counters\b"), "with x additional $1counters"),
        // "… it deals double that damage to that permanent or player instead": to whom it would.
        (Of(@"\b(deals?(?: double| half)? that (?:damage|much damage(?: plus \w+)?)(?:, rounded down,)?) to that (?:player|permanent|creature)(?:,? or (?:permanent|player)(?: that player controls)?)? instead\b"), "$1 instead"),
        (Of(@"(?<=would deal [^.]*, )that source (?=deals)"), "it "),
        (Of(@"\((?:for example, you may change|this effect lasts indefinitely)[^()]*\)"), ""),
        // (What it has, it has on the battlefield.)
        (Of(@"\bas long as (\{this\}|this \w+|\w+) is on the battlefield, it (?=has )"), "$1 "),
        // A limit on the abilities it has of others.
        (Of(@"(?<=abilit(?:y|ies) of [^.]*)\. you may activate each of those abilities only once each turn(?=\.)"), " each only once each turn"),
        (Of(@"\b(activated abilities of) each other creature with a (\S+) counter on it(?=\.)"), "$1 all other creatures with a $2 counter on them"),
        (Of(@"\bactivate those abilities(?=\.)"), "activate abilities of this creature"),
        (Of(@"\bif turning a face-down permanent face up causes\b"), "if a permanent being turned face up causes"),
        (Of(@"^(splice onto arcane)—an opponent gains"), "$1—each opponent gains"),
        (Of(@"\bdamage that a source of your choice would deal to ([^.]+?) this turn is dealt to\b"), "damage that would be dealt to $1 this turn by a source of your choice is dealt to"),
        (Of(@"\bwhenever an ability of (equipped|enchanted) creature is activated, if it isn't a mana ability,"), "whenever a player activates an ability of $1 creature that isn't a mana ability,"),
        (Of(@"\bcards in your graveyard (?=that are )"), "cards you own in your graveyard "),
        (Of(@"(?<=\bcards that are [^.]*, |\bgraveyard that are [^.]*, )and/or (?=have an adventure)"), "or "),
        (Of(@"^if \{this\} is in your opening hand, you may begin the game with (?:him|her|them|it) on the battlefield"), "if this card is in your opening hand, you may begin the game with it on the battlefield"),
        // Of two players, one is the opponent; no one else sees the choice.
        (Of(@"\bsecretly choose an opponent\b"), "choose an opponent"),
        // What is said of permanents and of cards elsewhere.
        (Of(@"^([\w ]+ you control) and ([\w ]+ cards you own that aren't on the battlefield) (are [^.]+)\."), "$1 $3. the same is true for $2."),
        (Of(@"^all cards that aren't on the battlefield, spells, and permanents (are [^.]+)\."), "all permanents $1. the same is true for all cards that aren't on the battlefield and all spells."),
        // (What such cards have, they have use for as they are cast or discarded: from a hand.)
        (Of(@"^creature cards you own that aren't on the battlefield have flash\."), "you may cast creature spells as though they had flash."),
        (Of(@"^each ([\w ]+) card you own that isn't on the battlefield has madness\."), "each $1 card in your hand has madness."),
        // "You may cast this spell as though it had flash by tapping … in addition to paying its other costs."
        (Of(@"(?<=had flash )by tapping ([^.]+?) in addition to paying its other costs(?=\.)"), "if you tap $1 as an additional cost to cast it"),
        (Of(@"\bthe next (\w+) card you play this turn can be played as though\b"), "the next $1 spell you cast this turn can be cast as though"),
        (Of(@"^(the first [\w ]+ you cast each turn) (costs [^.]+? less to cast) and can be cast as though it had flash\."), "$1 $2. you may cast $1 as though it had flash."),
        (Of(@"^(spend only \w+) and/or (\w+ mana on x)\."), "$1 and $2."),
        // What else must be done to pay is no saying of the card's.
        (Of(@"\bcost an additional ""(sacrifice an? \w+)"" to\b"), "cost an additional $1 to"),
        // One more change to its size is a change of its own.
        (Of(@"\b(gets?) an additional (?=[+-])"), "$1 "),
        (Of(@"\b([^.,;:""]+ spells?(?: you cast)?(?: each turn)?) can be cast as though (it|they) had flash\b"), "you may cast $1 as though $2 had flash"),
    ];

    static Regex Of(string said) => new(said, RegexOptions.IgnoreCase);

    /// <summary>What to read in place of <paramref name="text"/>, the likeliest first.</summary>
    public static IEnumerable<string> In(string text)
    {
        // "Create a black lotus token. (it's a {0} artifact with …)"
        var known = TokensOfCards.Described(text) ?? text;
        foreach (var (said, other) in _phrases)
            known = said.Replace(known, other);
        if (known != text)
            yield return known;
        var plain = Regex.Replace(known, @" ?\([^()]*\)", "");
        var apart = string.Join(" ", Sentences(plain).Select(x => Conditions(x) ?? Amounts(x) ?? Predicates(x) ?? x));
        if (apart != plain && apart != text)
        {
            var again = apart;
            foreach (var (said, other) in _phrases)
                again = said.Replace(again, other);
            yield return again;
        }
    }

    static IEnumerable<string> Sentences(string text)
    {
        var from = 0;
        foreach (Match stop in Regex.Matches(text, @"[.]""? (?=[^ ])"))
        {
            yield return text[from..(stop.Index + stop.Length - 1)];
            from = stop.Index + stop.Length;
        }
        yield return text[from..];
    }

    /// <summary>"Equipped creature has lifelink if you control a cleric, deathtouch if you control a rogue, and flying if you control a wizard."</summary>
    static string Conditions(string sentence)
    {
        // (What lasts a while asks once, as it begins: "until end of turn, creatures you control gain protection from white if you control a plains".)
        if (Regex.Match(sentence, $@"^([^,""]*?) (has|have|gains?|gets?) (.+)\.$", RegexOptions.IgnoreCase) is not { Success: true } said)
            return null;
        var items = Regex.Split(said.Groups[3].Value, @", and |, (?=[^ ]+[^,]* (?:if|as long as) )| and (?=[^,]+ (?:if|as long as) [^,]+$)");
        if (items.Length < 2)
            return null;
        List<string> all = [];
        var verb = said.Groups[2].Value;
        var given = "";
        foreach (var item in items)
        {
            if (Regex.Match(item, @"^(?:(has|have|gains?|gets?) )?([^,]+?|""[^""]+"") ((?:if|as long as) [^,""]+)$", RegexOptions.IgnoreCase) is not { Success: true } one)
                return null;
            var (what, when) = (one.Groups[2].Value, one.Groups[3].Value);
            // "Gain protection from white if you control a plains, from blue if you control an island": protection too.
            if (what.StartsWith("from ", StringComparison.OrdinalIgnoreCase) && given.StartsWith("protection "))
                what = "protection " + what;
            given = what;
            var does = one.Groups[1].Success ? one.Groups[1].Value : verb;
            var whose = said.Groups[1].Value;
            // "… has vigilance if it's white": the white ones do.
            if (Regex.Match(when, @"^if it's (white|blue|black|red|green)$", RegexOptions.IgnoreCase) is { Success: true } color)
            {
                if (Regex.Match(whose, @"^(each (?:other )?)(\w+ .*)$", RegexOptions.IgnoreCase) is not { Success: true } each)
                    return null;
                all.Add($"{each.Groups[1]}{color.Groups[1]} {each.Groups[2]} {does} {what}.");
            }
            else
                all.Add($"{whose} {does} {what} {when}.");
        }
        return string.Join(" ", all);
    }

    /// <summary>"This spell costs {1} less to cast if you control an artifact and {1} less to cast if you control an enchantment."</summary>
    static string Amounts(string sentence)
    {
        if (Regex.Match(sentence, @"^(you gain|\{this\} deals|this spell costs|this \w+ enters with|\{this\} enters with) ([^.,""]+?) (if|for each) ([^.,""]+?) (?:and|plus) ([^.,""]+?) \3 ([^.,""]+)\.$", RegexOptions.IgnoreCase) is not { Success: true } two)
            return null;
        string Said(int what, int when) => two.Groups[3].Value == "if" && two.Groups[1].Value != "this spell costs"
            ? $"if {two.Groups[when]}, {two.Groups[1]} {two.Groups[what]}." : $"{two.Groups[1]} {two.Groups[what]} {two.Groups[3]} {two.Groups[when]}.";
        return $"{Said(2, 4)} {Said(5, 6)}";
    }

    /// <summary>"Equipped creature gets +3/+1 and must be blocked by an eldrazi if able."</summary>
    static string Predicates(string sentence)
    {
        // What is in quotes says nothing of the sentence's own parts.
        List<string> quotes = [];
        var bare = Regex.Replace(sentence, @"""[^""]*""", x =>
        {
            quotes.Add(x.Value);
            return $"<{quotes.Count - 1}>" + (x.Value[^2] is ',' or '.' ? x.Value[^2..^1] : "");
        });
        // A time or a condition may be said of all of it or of the last part only.
        if (Regex.IsMatch(bare, @"\b(?:until|this turn|this combat|as long as|unless|where|for each|except|during|if(?! able))\b", RegexOptions.IgnoreCase))
            return null;
        if (Regex.Match(bare, $@"^([^,""<]+?) ({Verb} [^""]+?)\.?$", RegexOptions.IgnoreCase) is not { Success: true } said)
            return null;
        var subject = said.Groups[1].Value;
        if (Regex.IsMatch(subject, @"\b(?:when|whenever|if|at|target|then|you|it|they)\b", RegexOptions.IgnoreCase))
            return null;
        var parts = Regex.Split(said.Groups[2].Value, $@"(?:,? and|,) (?:it )?(?={Verb} )", RegexOptions.IgnoreCase);
        if (parts.Length < 2)
            return null;
        // What it loses is what it had before the rest of it: "has defender, loses all other abilities".
        return string.Join(" ", parts.OrderBy(x => !x.StartsWith("loses all", StringComparison.OrdinalIgnoreCase)).Select(part =>
        {
            var whole = $"{subject} {part.Trim(',', '.', ' ')}";
            whole = Regex.Replace(whole, @"<(\d+)>", x => quotes[int.Parse(x.Groups[1].Value)]);
            whole = Regex.Replace(whole, @",""$", ".\"");
            return whole.EndsWith(".\"") ? whole : whole + ".";
        }));
    }
}
