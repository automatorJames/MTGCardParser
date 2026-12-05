namespace MTGRulesIR.Lowering;

/// <summary>
/// The twenty-ninth round: what would be done to something ("would be destroyed", "would be dealt damage"), damage of
/// any kind a source would deal, abilities activated as though creatures had haste, equipment attachable only to some
/// creatures, a payment "plus an additional {1} for each …", mana and life paid together, an object's mana cost as a
/// payment, a card put somewhere instead of into a graveyard, and spells cast only at some times.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundTwentyNine()
    {
        // "If this creature would be destroyed", "… would be dealt damage": the thing done, to the subject.
        Rule<G.BeAffected>((g, ctx) => g.Events.GetResolvedValue() switch
        {
            G.PassiveEvent.Destroyed => new Destroy(ctx.Subject ?? new Self()),
            G.PassiveEvent.DealtDamage => new DealDamage(null, [new DamagePortion(null, ctx.Subject ?? new Self())]),
            _ => Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.BeAffected)),
        });
        // "If equipped creature would deal combat damage", "if a red spell you control would deal damage": to anything.
        Rule<G.DealAnyDamage>((g, ctx) =>
            new DealDamage(ctx.Subject, [new DamagePortion(null, null)], Kind: g.Combat == true ? "Combat" : null));
        // "You may activate abilities of creatures you control as though those creatures had haste."
        Rule<G.ActivateAsThoughHaste>((g, ctx) => new CanAsThough(LowerAs<Selector>(g.Creatures, ctx), "Activate", "Haste", true));
        // "This equipment can be attached only to a creature with toughness 4 or greater."
        Rule<G.AttachableOnlyTo>((g, ctx) => new AttachableOnlyTo(LowerAs<Selector>(g.Host, ctx)));
        // "Unless its controller pays {2} plus an additional {1} for each faerie you control": the further payment, for each.
        Rule<G.PlusAdditionalForEach>((g, ctx) =>
            new PayCost(new PayMana(g.Cost.Items.Select(SymbolText).ToList()), PerEach: LowerAs<Quantity>(g.PerEach, ctx)));
        // "Pay {b} and 1 life."
        Rule<G.ManaAndLifeCost>((g, ctx) =>
            new CompoundCost([new PayMana(g.Mana.Items.Select(SymbolText).ToList()), new PayLife(QuantityOf(g.Life.Quantity))]));
        // "Unless you pay its mana cost", "its mana cost reduced by {2}", "pay enchanted creature's mana cost".
        Rule<G.ObjectManaCost>((g, ctx) =>
            new PayManaCostOf(g.Owner.GetResolvedValue() is G.ObjectPossessive whose ? LowerAs<Selector>(whose, ctx) : new Reference(null, "its"),
                g.Reduction is { } less ? less.Reduction.Items.Select(SymbolText).ToList() : null));
        // "Put it onto the battlefield instead of putting it into your graveyard."
        Rule<G.PutInsteadOfGraveyard>((g, ctx) => new Instead(LowerAs<Effect>(g.Put, ctx)));
        // "Players can cast spells only during their own turns", "each opponent can cast spells only any time they could cast a sorcery".
        Rule<G.CastOnlyWhen>((g, ctx) =>
            new PlayOnlyWhen(Actor(ctx), g.Verb.ToString(), LowerAs<Selector>(g.What, ctx), g.AndActivate == true,
                g.When.GetResolvedValue() is G.SorcerySpeed ? "SorcerySpeed" : ctx.TextOf(g)?.Contains("own turn") == true || ctx.TextOf(g)?.Contains("your turn") == true ? "OwnTurn" : ctx.TextOf(g)));
    }
}
