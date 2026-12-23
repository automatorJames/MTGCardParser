using System.Text.RegularExpressions;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Turns of phrase that say what another one says, put in the one the grammar reads: "loses 1 life at the beginning of their next draw step
/// unless they pay {1} before that step" is "at the beginning of that player's next draw step, that player loses 1 life unless they pay {1}".
/// Only for a line that isn't read as it stands, and only where all of it is read then (OtherWords).
/// </summary>
public static class SaidOtherwise
{
    // The start of a sentence or of what a trigger does, and what one sentence can hold.
    const string Start = @"(?<=^|[.] |— |: |• |, )";
    const string Counters = @"with an? \S+ counter on it|with \S+ counters on them";

    const RegexOptions Any = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    static readonly (Regex Said, string With)[] _wordings =
    [
        // "That player loses 1 life at the beginning of their next draw step unless they pay {1} before that draw step".
        (new(@"(?:that|the) player ((?:gets|loses) [^.,]+?) at the beginning of their next ([a-z]+(?: step)?) unless they pay ([^.,]+?) before that (?:[a-z]+ )?step", Any),
            "at the beginning of that player's next $2, that player $1 unless they pay $3"),
        (new(@"(?<=\bthat player gets )another (?=\S+ counter\b)", Any), "a "),
        // "Half x food tokens, rounded up", "half x damage, rounded down, to any target": the rounding beside the half.
        (new(@"\bhalf x ([^.,]+?), rounded (up|down)\b,?", Any), "half x rounded $2 $1"),
        // "Target exiled card with flashback you own", "all exiled cards with aegis counters on them", "target suspended card".
        (new($@"\btarget (face-up )?((?:\S+ )?)exiled card( with \w+|)( you own|)(?= (?:to|into|on)\b|[.])", Any), "target $1$2card$3$4 from exile"),
        (new($@"\btarget (face-up )?exiled card (?={Counters})", Any), "target $1card from exile "),
        (new(@"\ball exiled cards( you own)? (with \S+ counters on them)", Any), "all cards$1 in exile $2"),
        (new(@"\b(up to \w+) (face-up )?exiled cards you own\b", Any), "$1 $2cards you own in exile"),
        (new($@"\bcard you own ({Counters}) from exile", Any), "card $1 you own from exile"),
        // "Target creature card with mana value x exiled with this creature".
        (new(@"\b((?:target|two|an?) (?:\S+ )?cards?(?: with mana value (?:x|\d+))?) exiled with (?=this \w+\b|\{this\}|\w+)", Any), "$1 from exile exiled with "),
        (new(@"\b(target |an? |each )suspended card( you own)?", Any), "$1card$2 from exile while suspended"),
        (new(@"\b(target (?:nonland )?permanent(?: you control)?) or suspended card( you own)?", Any), "$1 or target card$2 from exile while suspended"),
        // "Target creature attacks you during its controller's next turn if able", "that creature can't attack during its controller's next turn".
        (new(Start + @"([^.,:]+? (?:attacks?(?: [^.,]+?)?|can't attack(?: [^.,]+?)?)) during its controller's next turn( if able)?(?=[.])", Any), "during its controller's next turn, $1$2"),
        (new(Start + @"that player can't attack you during their next turn(?=[.])", Any), "until the end of that player's next turn, that player can't attack you"),
        // "Exile target creature that attacked you this turn": with two players, what attacked did it to the other.
        (new(@"\b(that attacked) you this turn", Any), "$1 this turn"),
        // "Each player exiles …, then sacrifices …, then puts all cards they exiled this way onto the battlefield".
        (new(Start + @"each player (exiles all [^.,]+?), then (sacrifices all [^.,]+?), then puts all cards they exiled this way onto the battlefield", Any),
            "each player $1. each player $2. put all cards exiled this way onto the battlefield under their owners' control"),
        (new(@"\beach player discards their hand and returns to their hand each card they exiled this way", Any), "each player discards their hand, then return all cards exiled this way to their owners' hands"),
        // "Sacrifice each other creature you control".
        (new(@"\bsacrifice each other (creature|artifact|permanent|land|enchantment) ", Any), "sacrifice all other $1s "),
        // "Two mana in any combination of {u}, {b}, and/or {r}".
        (new(@"(?<=\bin any combination of [^.]*)\band/or\b", Any), "and"),
        // "Counter all spells your opponents control and all abilities your opponents control".
        (new(@"\bcounter all spells (your opponents control) and all abilities \1", Any), "counter all spells $1 and counter all abilities $1"),
        // "Gain control of each permanent with a corruption counter on it".
        (new(@"\bgain control of each (creature|permanent|artifact|land) with an? (\S+) counter on it\b", Any), "gain control of all $1s with $2 counters on them"),
        (new(@"\bgain control of each (creature|permanent|artifact|land) (?=with (?:mana value|power|toughness) )", Any), "gain control of all $1s "),
        // "Target creature you control assigns combat damage equal to its toughness rather than its power this turn".
        (new(Start + @"([^.,:]+? assigns combat damage equal to its toughness rather than its power) this turn(?=[.])", Any), "until end of turn, $1"),
        (new(@"(?<= counter on it )plus (?=an additional )", Any), "and "),
        (new(@"\bgive (that [^.,]+?) another counter of that kind", Any), "put another counter of that kind on $1"),
        // "When this creature enters during the declare attackers step, …": only then.
        (new(@"\b(when(?:ever)? [^.,]+? enters) during the declare attackers step, ", Any), "$1, if it's the declare attackers step, "),
        // "Destroy one of them chosen at random".
        (new(@"\b(one of (?:them|those \w+)) chosen at random\b", Any), "$1 at random"),
        // "Otherwise, the player casts it without paying its mana cost if able": nothing is cast that can't be.
        (new(@"\b(casts it without paying its mana cost) if able(?=[.])", Any), "$1"),
        // "Each creature with power 4 or greater you control".
        (new(@"\b(each creature|creatures) (with [^.,]+? or (?:greater|less)) you control\b", Any), "$1 you control $2"),
        // Outside of Commander no creature is anyone's commander.
        (new(@"\bnoncommander ", Any), ""),
        (new(@"\bthe rest of the revealed cards\b", Any), "the rest"),
        // "Exile all creatures … from the battlefield and all creature cards … from all graveyards".
        (new(@"\bexile all ([^.]+?) from the battlefield and (all [^.]+? from all graveyards)", Any), "exile all $1. exile $2"),
        // "{this} deals damage to target spell's controller equal to that spell's mana value".
        (new(Start + @"([^.,:]+? deals damage to )target spell's controller( equal to that spell's mana value)", Any), "choose target spell. $1that spell's controller$2"),
        // "Remove a loyalty counter from each of any number of permanents you control".
        (new(Start + @"(?:you may )?remove (an? \S+ counter) from each of (any number of [^.,]+? you control)", Any), "choose $2. remove $1 from each of them"),
        // "Look at the top x cards of your library, where x is …, then put them back in any order".
        (new(@"\b(look at the top x cards of your library), (where x is [^.]+?), (then put them back in any order)(?=[.])", Any), "$1, $3, $2"),
        (new(@"\bshuffle (?:it|this card) into your library from your graveyard", Any), "shuffle this card from your graveyard into your library"),
        // "Another target creature attacking the same player …", "for each player being attacked": with two players there is the one.
        (new(@"\b(switch the power and toughness|double the (?:power|toughness|power and toughness)) of each of ", Any), "$1 of "),
    ];

    /// <summary><paramref name="said"/> in those other words, or as it is.</summary>
    public static string Of(string said)
    {
        foreach (var (from, with) in _wordings)
            said = from.Replace(said, with);
        return said;
    }
}
