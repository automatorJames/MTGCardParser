using System.Runtime.CompilerServices;
using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>What a spell is for, which decides when a sensible player casts it.</summary>
public enum Role
{
    /// <summary>A permanent: cast on its own main phase (or, with flash, at the end of the opponent's turn).</summary>
    Permanent,
    /// <summary>Counters a spell: cast only in response to an opponent's spell.</summary>
    Counter,
    /// <summary>Destroys, exiles or damages every creature (or every one of a kind): cast when behind on the board.</summary>
    Sweeper,
    /// <summary>Harms a target: cast at a target worth it, before combat or during the opponent's attack.</summary>
    Removal,
    /// <summary>Helps a target creature (+N/+N, untap, regenerate, protection): cast in combat.</summary>
    Trick,
    /// <summary>Draws, looks at or searches for cards: an instant one is cast at the end of the opponent's turn.</summary>
    CardFlow,
    /// <summary>Anything else.</summary>
    Other,
}

/// <summary>Reads a card's role from its rules: the effects of its spell abilities, worked out once per card.</summary>
public static class CardRoles
{
    static readonly ConditionalWeakTable<CardDefinition, StrongBox<Role>> _known = new();

    public static Role Of(CardDefinition card) => _known.GetValue(card, x => new StrongBox<Role>(Read(x))).Value;

    static Role Read(CardDefinition card)
    {
        if (!card.IsInstant && !card.IsSorcery)
            return Role.Permanent;
        var effects = card.Abilities.OfType<SpellAbility>().SelectMany(x => NodeWalker.Nodes(x)).OfType<Effect>().ToList();
        if (effects.Any(x => x is CounterSpell))
            return Role.Counter;
        if (effects.Any(x => Harms(x) && Selects(x, Quantifier.All, Quantifier.Each)))
            return Role.Sweeper;
        if (effects.Any(x => Harms(x) && Selects(x, Quantifier.Target)))
            return Role.Removal;
        if (effects.Any(x => x is Pump or PutCounters or Untap or Regenerate or GrantAbility or PreventDamage && Selects(x, Quantifier.Target)))
            return Role.Trick;
        if (effects.Any(x => x is Draw or LookAt or SearchLibrary))
            return Role.CardFlow;
        return Role.Other;
    }

    static bool Harms(Effect effect) =>
        effect switch
        {
            Destroy or Exile or DealDamage or Fight or GainControl => true,
            ChangeZone move => move.To?.Zone is not "Battlefield",
            Pump pump => Negative(pump.Power) || Negative(pump.Toughness),
            PutCounters counters => counters.Counters?.Kind is { } kind && kind.StartsWith('-'),
            _ => false,
        };

    static bool Negative(Quantity quantity) => quantity is Fixed { Value: < 0 } or Negated;

    /// <summary>Whether the effect's own object selectors (not those of effects inside it) use one of the quantifiers.</summary>
    static bool Selects(Effect effect, params Quantifier[] quantifiers) =>
        NodeWalker.Nodes(effect).OfType<ObjectSelector>().Any(x => quantifiers.Contains(x.Quantifier));
}
