using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "This creature loses this ability and becomes an Aura enchantment with enchant creature. Attach it to target creature. You may pay {U}
/// to end this effect" (the Licids): the last sentence closes the ability, and while its effect runs the permanent is without the ability
/// that made it, which is what <see cref="PayToEnd"/> means; the loss is no step of its own.
/// </summary>
public static class PaidToEnd
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        for (var i = abilities.Count - 1; i >= 0; i--)
        {
            if (i > 0 && abilities[i - 1] is ActivatedAbility before && abilities[i] is EffectLine { Effect: PayToEnd end })
            {
                abilities = [.. abilities];
                abilities[i - 1] = before with { Effect = new Sequence([.. before.Effect is Sequence { Steps: var made } ? made : [before.Effect], end]) };
                abilities.RemoveAt(i);
                continue;
            }
            if (abilities[i] is ActivatedAbility { Effect: Sequence { Steps: { Count: > 0 } whole } } ability && whole[^1] is PayToEnd)
            {
                abilities = [.. abilities];
                abilities[i] = ability with { Effect = new Sequence(whole.Where((step, s) => !Loses(step, whole.ElementAtOrDefault(s + 1)) && !(s > 0 && Loses(whole[s - 1], step))).ToList()) };
            }
        }
        return abilities;
    }

    /// <summary>"Loses this ability", as it is read: a loss of nothing named, then the ability itself.</summary>
    static bool Loses(Effect loss, Effect what) =>
        loss is Pump { Remove: true, Objects: Self, Power: null, Toughness: null, Keywords: null or { Count: 0 } } && what is OpaqueEffect { Glyph: nameof(SelfAbility) };
}
