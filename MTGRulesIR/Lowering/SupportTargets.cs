using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Support 2" is "put a +1/+1 counter on each of up to two target creatures", and of a creature that says it "up to two other target creatures"
/// (701.41): targets, chosen as the spell is cast or the ability is put on the stack (Jubilant Mascot by its ruling, before {3}{W} is paid).
/// </summary>
public static class SupportTargets
{
    const string Supported = "#supported";

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (text?.Contains("support ", StringComparison.OrdinalIgnoreCase) != true)
            return abilities;
        var other = text.Contains("other target creatures", StringComparison.OrdinalIgnoreCase);
        PutCounters On(Quantity count) => new(new ObjectSelector(Quantifier.Target, new ObjectFilter([new Term("Creature", "CardType")]), count, UpTo: true, Other: other, Binding: Supported), new CounterSpec("+1/+1", new Fixed(1)));
        return abilities.Select(ability => ability is KeywordLine { Keywords: [{ Keyword: "Support", Amount: { } amount }], Other: null or { Count: 0 } } ? new SpellAbility(On(amount))
            : (Ability)SelfReferenceRepair.Rewrite(ability, node => node is KeywordAction { Actions: [{ Keyword: "Support", Amount: { } count }] } ? On(count) : node)).ToList();
    }
}
