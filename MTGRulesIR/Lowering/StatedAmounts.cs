using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Firebending X, where X is this creature's power" (Firebending Student): the keyword, with that as its amount, and not something
/// done once. "If you would get one or more {E}, you get twice that many {E} instead" (Aether Refinery): energy counters, put on you.
/// </summary>
public static class StatedAmounts
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => ability switch
        {
            EffectLine { Effect: LetVariable { Definition: { } amount, Effect: KeywordAction { Objects: null, Other: null or { Count: 0 }, Actions: [{ Keyword: "Firebending", Amount: Variable } keyword] } } } => new KeywordLine([keyword with { Amount = amount }]),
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
