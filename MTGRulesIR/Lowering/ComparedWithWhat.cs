using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Exile target creature you control, then reveal cards from the top of your library until you reveal a creature card with greater
/// mana value" (Lukka, Coppercoat Outcast), "target attacking creature can't be blocked this turn. It connives. Then choose another
/// attacking creature with lesser power" (Kamiz, Obscura Oculus): greater or lesser than the object a step before named. Left unsaid it
/// is compared with what the trigger is about, or with the card itself, which stays so where no step named another.
/// </summary>
public static class ComparedWithWhat
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        if (!abilities.SelectMany(NodeWalker.Nodes).Any(x => x is RelativeCharacteristic))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            TriggeredAbility { Trigger: PhaseEvent or PlayerEvent or ObjectEvent { Subject: Self }, Effect: { } effect } triggered => Told(effect) is var told && ReferenceEquals(told, effect) ? node : triggered with { Effect = told },
            ActivatedAbility { Effect: { } effect } activated => Told(effect) is var told && ReferenceEquals(told, effect) ? node : activated with { Effect = told },
            LoyaltyAbility { Effect: { } effect } loyalty => Told(effect) is var told && ReferenceEquals(told, effect) ? node : loyalty with { Effect = told },
            _ => node,
        })).ToList();
    }

    static Effect Told(Effect effect)
    {
        Reference before = null;
        return Told(effect, ref before);
    }

    static Effect Told(Effect effect, ref Reference before)
    {
        switch (effect)
        {
            case Sequence sequence:
            {
                List<Effect> steps = null;
                for (var i = 0; i < sequence.Steps.Count; i++)
                    if (Told(sequence.Steps[i], ref before) is var step && !ReferenceEquals(step, sequence.Steps[i]))
                        (steps ??= [.. sequence.Steps])[i] = step;
                return steps is null ? sequence : new Sequence(steps);
            }
            case Optional { Effect: { } inner } optional:
                return Told(inner, ref before) is var may && ReferenceEquals(may, inner) ? effect : optional with { Effect = may };
            case Conditional { Then: { } then } conditional:
                return Told(then, ref before) is var held && ReferenceEquals(held, then) ? effect : conditional with { Then = held };
            // "Exchange control of target nonland permanent you control and target nonland permanent an opponent controls with equal or
            // lesser mana value" (Puca's Mischief): than the first.
            case ExchangeControl { Objects: [ObjectSelector { Quantifier: Quantifier.Target, Binding: { } mine } first, { } second] } exchange when NodeWalker.Nodes(second).Any(x => x is RelativeCharacteristic):
                return new ExchangeControl([first, (Selector)SelfReferenceRepair.Rewrite(second, node => node is RelativeCharacteristic relative
                    ? new CharacteristicCompared(relative.Characteristic, relative.Comparison, new Reference(mine, "that permanent"), relative.Characteristic) : node)]);
            // "When you next cast a creature spell this turn, search …": the spell, which the trigger is about.
            case Delayed:
                return effect;
        }
        var than = before;
        var result = than is null ? effect : (Effect)SelfReferenceRepair.Rewrite(effect, node => node is RelativeCharacteristic relative
            ? new CharacteristicCompared(relative.Characteristic, relative.Comparison, than, relative.Characteristic) : node);
        if (NodeWalker.Nodes(effect).OfType<ObjectSelector>().FirstOrDefault(x => x is { Binding: not null, Quantifier: Quantifier.Target or Quantifier.Any }) is { } named)
            before = new Reference(named.Binding, effect switch { Exile => "the exiled creature", Sacrifice => "the sacrificed creature", _ => "that creature" });
        return result;
    }
}
