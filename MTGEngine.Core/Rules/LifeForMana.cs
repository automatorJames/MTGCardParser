using System.Collections.Immutable;
using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// "As an additional cost to cast green permanent spells, you may pay 2 life. Those spells cost {g} less to cast if you paid
/// life this way. This effect reduces only the amount of green mana you pay." A permanent's offer to the spells its controller
/// casts: an optional life payment that takes one mana of a color off what the spell costs, and only mana of that color.
/// </summary>
public sealed partial class Game
{
    /// <summary>A permanent's offer of colored mana for life: the spells it's for, the life, and the color it takes off.</summary>
    sealed record LifeForManaOffer(ObjectId Holder, ObjectFilter Spells, int Life, Color Color);

    /// <summary>The offer a card's abilities make, if they make one the engine reads.</summary>
    static LifeForManaOffer OfferOf(CardDefinition card, ObjectId holder)
    {
        var abilities = card.Abilities;
        var cost = abilities.OfType<AdditionalCost>().FirstOrDefault(x => x is
        {
            Spells: ObjectSelector { Filter: not null },
            Cost: ActionCost { Action: Optional { Effect: PayCost { Cost: PayLife { Amount: Fixed { Value: > 0 } } } } },
        });
        var reduction = abilities.OfType<StaticAbility>().Select(x => x.Effect).OfType<CostModification>()
            .FirstOrDefault(x => x is { Change: "Less", Action: "Cast", Condition: OutcomeCondition { Result: "Did" }, Amount.Symbols: [var symbol] } && ManaCost.Parse(symbol).Colored.Count == 1);
        if (cost is null || reduction is null)
            return null;
        var life = ((Fixed)((PayLife)((PayCost)((Optional)((ActionCost)cost.Cost).Action).Effect).Cost).Amount).Value;
        return new LifeForManaOffer(holder, ((ObjectSelector)cost.Spells).Filter, life, ManaCost.Parse(reduction.Amount.Symbols[0]).Colored.Keys.Single());
    }

    /// <summary>Whether <paramref name="card"/> makes a life-for-mana offer the engine reads (for the report).</summary>
    public static bool OffersLifeForMana(CardDefinition card) => OfferOf(card, default) is not null;

    /// <summary>The offers <paramref name="player"/>'s permanents make to <paramref name="spell"/> as they cast it.</summary>
    IEnumerable<LifeForManaOffer> LifeForManaOffers(GameObject spell, PlayerId player)
    {
        var asSpell = spell with { Zone = Zone.Stack, Controller = player };
        foreach (var holder in State.Battlefield.Where(x => x.Controller == player))
            if (CardFacts.Of(holder.Card).TakesLifeForMana && OfferOf(holder.Card, holder.Id) is { } offer && Filters.Matches(State, offer.Spells with { Zone = null }, asSpell, player, holder.Id))
                yield return offer;
    }

    /// <summary>What <paramref name="cost"/> comes to with every offer taken that <paramref name="player"/> has the life for and that takes something off.</summary>
    ManaCost WithLifeForMana(GameObject spell, PlayerId player, ManaCost cost)
    {
        if (CantPayLife(player))
            return cost;
        var life = State.Player(player).Life;
        foreach (var offer in LifeForManaOffers(spell, player))
            if (cost.Colored.GetValueOrDefault(offer.Color) > 0 && life >= offer.Life)
            {
                cost = Less(cost, offer.Color);
                life -= offer.Life;
            }
        return cost;
    }

    /// <summary>As the spell is cast: each offer the caster takes adds its life to the costs and takes its mana off <paramref name="total"/>.</summary>
    ManaCost TakeLifeForMana(GameObject spell, PlayerId player, ManaCost total, List<Effect> actions, ImmutableHashSet<string>.Builder options)
    {
        if (CantPayLife(player))
            return total;
        var life = State.Player(player).Life;
        foreach (var offer in LifeForManaOffers(spell, player).ToList())
        {
            if (total.Colored.GetValueOrDefault(offer.Color) == 0 || life < offer.Life)
                continue;
            if (!Decide(new YesNo(player, $"Pay {offer.Life} life to cast {spell.Card.Name} for one {offer.Color} mana less?") { LifeCost = offer.Life }).Yes)
                continue;
            actions.Add(new PayCost(new PayLife(new Fixed(offer.Life))));
            options.Add($"PaidLifeFor:{offer.Holder.Value}");
            total = Less(total, offer.Color);
            life -= offer.Life;
        }
        return total;
    }

    static ManaCost Less(ManaCost cost, Color color)
    {
        var colored = cost.Colored.SetItem(color, cost.Colored[color] - 1);
        return cost with { Colored = colored.Where(x => x.Value > 0).ToImmutableDictionary() };
    }
}
