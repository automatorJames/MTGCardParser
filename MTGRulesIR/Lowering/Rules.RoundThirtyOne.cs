namespace MTGRulesIR.Lowering;

/// <summary>
/// The thirty-first round: the costs a keyword names ("flashback costs you pay"), loyalty abilities activated twice a
/// turn, what a permanent tapped for mana produces instead, "the chosen cards", and energy paid in an amount chosen or
/// counted.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundThirtyOne()
    {
        // "Equip costs you pay", "flashback costs your opponents pay", "all morph costs": the abilities of that keyword, by who pays.
        Rule<G.KeywordCosts>((g, ctx) =>
            new ObjectSelector(Quantifier.All, new ObjectFilter(
                Kinds: [Kind(ObjectKind.Ability)],
                Qualifiers: [Q(g.Keyword)],
                Controller: g.Payer switch
                {
                    G.CostPayer.You => new Controlled(new PlayerSelector(PlayerKind.You), "Activate"),
                    G.CostPayer.Opponents => new Controlled(new PlayerSelector(PlayerKind.EachOpponent), "Activate"),
                    _ => null,
                })));

        // "A land is tapped for mana", "… for two or more mana": the first half of a production change (ConditionalEffect joins the halves).
        Rule<G.PermanentTappedForMana>((g, ctx) =>
            new ManaProductionChange(LowerAs<Selector>(g.Permanent, ctx), AtLeast: g.Amount is null ? null : LowerAs<Quantity>(g.Amount, ctx)));
        // "Produces {b} instead of any other type and amount", "produces colorless mana instead of any other type": the second half.
        Rule<G.ProducesManaInstead>((g, ctx) => g.Mana.GetResolvedValue() switch
        {
            G.ProducedManaKind kind => new ManaProductionChange(null, Instead: kind.ToString(), AndAmount: g.AndAmount == true),
            G.ManaCost { Items: [var symbol] } => new ManaProductionChange(null, Instead: SymbolText(symbol), AndAmount: g.AndAmount == true),
            _ => Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ProducesManaInstead)),
        });
        // "If you tap a permanent for mana, it produces twice as much of that mana instead."
        Rule<G.ManaProductionReplacement>((g, ctx) => g.Factor switch
        {
            G.ScaleFactor.Twice => new StaticAbility(new ManaProductionChange(LowerAs<Selector>(g.Permanent, ctx), Player(g.Player), Times: 2)),
            G.ScaleFactor.ThreeTimes => new StaticAbility(new ManaProductionChange(LowerAs<Selector>(g.Permanent, ctx), Player(g.Player), Times: 3)),
            _ => Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.ManaProductionReplacement)),
        });

        // "Put the chosen cards into your graveyard": the ones just chosen.
        Rule<G.TheChosenCards>((g, ctx) =>
            new ObjectSelector(Quantifier.Those, new ObjectFilter(Qualifiers: [new Qualifier("Chosen", false, "Provenance")])));

        // "Who has more cards in hand than they do": what is measured, the cards in a hand.
        Rule<G.HasCardsInHandCompared>((g, ctx) =>
            new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(ObjectKind.Card)], Zone: new ZoneRef(nameof(Zone.Hand)))));

        // "An amount of {e} equal to that permanent's mana value."
        Rule<G.EnergyEqualTo>((g, ctx) => LowerAs<Quantity>(g.EqualTo, ctx));
    }
}
