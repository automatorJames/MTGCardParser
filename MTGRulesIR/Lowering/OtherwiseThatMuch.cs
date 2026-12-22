using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "If this spell was kicked, you gain life equal to that card's mana value. Otherwise, you lose that much life" (Sheoldred's
/// Restoration): as much as the other branch would have, which hasn't happened.
/// </summary>
public static class OtherwiseThatMuch
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        Quantity stated = null;
        return abilities.Select(ability =>
        {
            if (ability is SpellAbility { Effect: { } spell } said)
                return Told(spell, ref stated) is var told && ReferenceEquals(told, spell) ? ability : said with { Effect = told };
            stated = null;
            return (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Told(sequence) : node);
        }).ToList();
    }

    static Effect Told(Sequence sequence)
    {
        Quantity stated = null;
        List<Effect> steps = null;
        for (var i = 0; i < sequence.Steps.Count; i++)
            if (Told(sequence.Steps[i], ref stated) is var step && !ReferenceEquals(step, sequence.Steps[i]))
                (steps ??= [.. sequence.Steps])[i] = step;
        return steps is null ? sequence : new Sequence(steps);
    }

    static Effect Told(Effect step, ref Quantity stated)
    {
        if (step is Otherwise { Effect: { } other } otherwise && stated is { } amount)
        {
            stated = null;
            return other switch
            {
                LoseLife { Amount: Special { Kind: "ThatMuch" } } lose => otherwise with { Effect = lose with { Amount = amount } },
                GainLife { Amount: Special { Kind: "ThatMuch" } } gain => otherwise with { Effect = gain with { Amount = amount } },
                _ => step,
            };
        }
        stated = step is Conditional { Else: null, Then: LoseLife { Amount: CharacteristicOf lost } } ? lost
            : step is Conditional { Else: null, Then: GainLife { Amount: CharacteristicOf gained } } ? gained : null;
        return step;
    }
}
