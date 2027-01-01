using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Firebending X, where X is this creature's power" (Firebending Student): the keyword, with that as its amount, and not something
/// done once. So with "mobilize X, where X is the number of creature cards in your graveyard" (Avenger of the Fallen), "trample over
/// planeswalkers" (Thrasta), "artifact offering" (Blast-Furnace Hellkite, which offers no more than artifacts). "If you would get one or more {E}, you get twice that many {E} instead" (Aether Refinery): energy counters, put on you.
/// </summary>
public static class StatedAmounts
{
    static readonly Regex _offering = new(@"^(?<what>\w+) offering\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        abilities.Select(ability => ability switch
        {
            EffectLine { Effect: LetVariable { Definition: { } amount, Effect: KeywordAction { Objects: null, Other: null or { Count: 0 }, Actions: [{ Keyword: "Firebending" or "Mobilize", Amount: Variable } keyword] } } } => new KeywordLine([keyword with { Amount = amount }]),
            // (A variant of trample with a name of its own, 702.19e.)
            EffectLine { Effect: KeywordAction { Objects: Self, Other: null or { Count: 0 }, Actions: [{ Keyword: "Trample", Amount: null } trample] } } when text?.StartsWith("trample over planeswalkers", StringComparison.OrdinalIgnoreCase) == true =>
                new KeywordLine([trample with { Keyword = "TrampleOverPlaneswalkers" }]),
            EffectLine { Effect: KeywordAction { Objects: null, Other: null or { Count: 0 }, Actions: [{ Keyword: "Offering", Parameter: null } offering] } } when _offering.Match(text ?? "") is { Success: true } named =>
                new KeywordLine([offering with { Parameter = named.Groups["what"].Value.ToLowerInvariant() }]),
            ReplacementAbility { Effect: Replacement { Would: WouldHappen { What: GetEnergy { Player: { } who } } would, Instead: Instead { Effect: GetEnergy { Amount: Special { Kind: var more } } } instead } replaced } whole
                when More(more) is { } many =>
                whole with
                {
                    Effect = replaced with
                    {
                        Would = would with { What = new PutCounters(who, new CounterSpec("energy", new Fixed(1), Bound: "OrMore")) },
                        Instead = instead with { Effect = new PutCounters(null, new CounterSpec(null, many)) },
                    },
                },
            _ => ability,
        }).ToList();

    static Quantity More(string kind) => kind switch
    {
        "ThatManyPlusOne" => new Adjusted(new Special("ThatMany"), Adjustment: new Fixed(1)),
        "TwiceThatMany" => new Product(new Special("ThatMany"), new Fixed(2)),
        _ => null,
    };
}
