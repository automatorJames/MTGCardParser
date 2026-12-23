using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Search target player's library for a card and exile it" (Extract), "search its controller's graveyard, hand, and library for …"
/// (Quash): you search and you choose, though the zones are another player's, where "target player searches their library" (Fertilid's
/// Favor) is that player's own search. What follows a search and does something with the card found is the search's own: "search your
/// library for up to X basic land cards, where X is this creature's power, put them onto the battlefield, then shuffle" (Rampant
/// Rejuvenator), "you may search your library for a … card, reveal it, then shuffle and put that card on top" (Conduit of Ruin), "each player
/// searches their library for up to X basic land cards, where …, puts them onto the battlefield tapped, then shuffles" (Collective Voyage), "target player searches their library for a card, then shuffles and puts that card on top" (Varragoth).
/// </summary>
public static class WhoSearches
{
    static readonly Regex _yours = new(@"\bsearch (?:target|that|its|their|an?|the|each|defending|enchanted)\b(?: \w+){0,3}?(?:'s|s') (?:library|graveyard|hand)\b", RegexOptions.IgnoreCase);
    static readonly Regex _eachSearches = new(@"\beach player searches their library\b", RegexOptions.IgnoreCase);
    static readonly Regex _theirs = new(@"\bsearches\b", RegexOptions.IgnoreCase);
    static readonly Regex _them = new(@"\bputs? (it|them|that card|those cards)\b", RegexOptions.IgnoreCase);
    static readonly Regex _onTop = new(@"\bthen shuffles and puts that card on top\b", RegexOptions.IgnoreCase);

    /// <summary>Said of a line written by hand as well: an older one may leave out who searches.</summary>
    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_yours.IsMatch(text) || _theirs.IsMatch(text))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is SearchLibrary { By: null, Optional: false, Searcher: not (null or PlayerSelector { Kind: PlayerKind.You }) } search
                ? search with { By = new PlayerSelector(PlayerKind.You) } : node)).ToList();
    }

    public static List<Ability> Whole(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains("search", StringComparison.OrdinalIgnoreCase) || !_them.IsMatch(text))
            return abilities;
        // "Choose two target players. Each of them searches their library …" (Scheming Symmetry): the players chosen.
        var chosen = abilities.SelectMany(NodeWalker.Nodes).OfType<ChooseEffect>().SelectMany(x => x.From ?? []).OfType<ObjectSelector>()
            .FirstOrDefault(x => x is { Binding: not null, Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] })?.Binding;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Whole(sequence, chosen, text) : node)).ToList();
    }

    static Effect Whole(Sequence sequence, string chosen, string text)
    {
        if (sequence.Steps is [Optional { Effect: SearchLibrary { Placement: null, Ending: null, Reveal: false } found } may, Reveal { What: ObjectSelector { Quantifier: Quantifier.Those } }, Shuffle shuffle,
            ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Those }, To: { Zone: "Library", Position: "Top" } } onTop])
            return may with { Effect = found with { Reveal = true, Placement = onTop with { Objects = Found }, Ending = shuffle } };
        for (var i = 0; i + 2 < sequence.Steps.Count; i++)
        {
            var let = sequence.Steps[i] as LetVariable;
            if ((let?.Effect ?? sequence.Steps[i]) is not SearchLibrary { Placement: null, Ending: null } search)
                continue;
            Effect whole = null;
            if (let is not null && sequence.Steps[i + 1] is ChangeZone { Objects: Reference { Text: "them" } } theirs && sequence.Steps[i + 2] is Shuffle
                && _eachSearches.IsMatch(text) && search.Searcher is PlayerSelector { Kind: PlayerKind.ThatPlayer })
                whole = let with { Effect = search with { Searcher = new PlayerSelector(PlayerKind.EachPlayer), Placement = theirs with { Objects = Found }, Ending = new Shuffle() } };
            if (let is not null && sequence.Steps[i + 1] is ChangeZone { Objects: Self or ObjectSelector { Quantifier: Quantifier.Those } } put && sequence.Steps[i + 2] is Shuffle)
                whole = let with { Effect = search with { Placement = put with { Objects = Found }, Ending = new Shuffle() } };
            else if (let is null && _onTop.IsMatch(text) && sequence.Steps[i + 1] is Shuffle
                && (sequence.Steps[i + 2] is PlayerDoes { Player: var by } does ? (by, does.Effect) : (null, sequence.Steps[i + 2])) is (var who, ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Those }, To: { Zone: "Library", Position: "Top" } } top)
                && (who ?? (chosen is null ? null : new Reference(chosen, "them"))) is { } searcher)
                whole = search with { Searcher = searcher, Placement = top with { Objects = Found }, Ending = new Shuffle() };
            if (whole is null)
                continue;
            List<Effect> steps = [.. sequence.Steps.Take(i), whole, .. sequence.Steps.Skip(i + 3)];
            return steps.Count == 1 ? whole : new Sequence(steps);
        }
        return sequence;
    }

    static ObjectSelector Found => new(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier(nameof(Provenance.Found), Vocabulary: nameof(Provenance))]));
}
