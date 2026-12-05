namespace MTGRulesIR.Lowering;

/// <summary>
/// The twenty-fifth round: what solves a Case, a life total that is exactly a number, how many cards of a kind are in
/// a zone, each blocker beyond the first, a second target with the first's controller, one of several numbers, and
/// a keyword an Aura is named for.
/// </summary>
/// <summary>
/// A duration or condition said before the steps it covers ("until end of turn, A, and B", "if it's a creature, A, and
/// B"), on its way to the sequence that gives it to them; one no sequence takes up is made opaque by the repair.
/// </summary>
sealed record LeadIn(Duration Lasts = null, Condition If = null) : Effect;

public sealed partial class Lowerer
{
    static readonly Term _solved = new("Solved", nameof(G.PermanentDesignation));

    void RegisterRoundTwentyFive()
    {
        // "To solve — three or more creatures attacked this turn."
        Rule<G.CaseOfTheGatewayExpressRule>((g, ctx) =>
            ToSolve(new Happened(new ObjectEvent(AtLeast(3, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)])), ["Attacked"]), "ThisTurn")));
        // "To solve — three or more creature cards were put into graveyards from anywhere this turn."
        Rule<G.CaseOfTheGorgonsKissRule>((g, ctx) =>
            ToSolve(new Happened(new ObjectEvent(AtLeast(3, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q(G.CardType.Creature)], Zone: new ZoneRef("Graveyard"))), ["PutIntoZone"]), "ThisTurn")));
        // "To solve — three or more sources you controlled dealt damage this turn."
        Rule<G.CaseOfTheBurningMasksRule>((g, ctx) =>
            ToSolve(new Happened(new ObjectEvent(AtLeast(3, new ObjectFilter(Controller: new Controlled(new PlayerSelector(PlayerKind.You), "Control"))), ["SourceDealtDamage"]), "ThisTurn")));
        // "If you have exactly 1 life", "if you have exactly 13 life".
        Rule<G.LifeExactly>((g, ctx) => new CompareCount(new LifeTotal(LowerAs<Selector>(g.Player, ctx)), Comparison.Equal, QuantityOf(g.Life)));
        // "If twenty or more creature cards are in your graveyard", "if eight or more cards are in your graveyard".
        Rule<G.CardsAreInZone>((g, ctx) =>
        {
            if (ZoneOf(g.Zone, ctx) is not { } zone)
                return Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.CardsAreInZone));
            var cards = new ObjectSelector(Quantifier.All, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")], Zone = zone });
            return g.Count.GetResolvedValue() switch
            {
                G.AtLeastCount atLeast => new CountCondition(cards, Comparison.GreaterOrEqual, QuantityOf(atLeast.Count)),
                G.FewerThanCount fewer => new CountCondition(cards, Comparison.Less, QuantityOf(fewer.Count)),
                _ => Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.CardsAreInZone)),
            };
        });
        // "For each creature blocking it beyond the first": the blockers, less one (the count leaves one out).
        Rule<G.BlockerBeyondFirst>((g, ctx) =>
            new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], Qualifiers: [Q(Distinction.BeyondTheFirst)], With: [new InCombatWith(new Self(), "Blocking")])));
        // "Another target creature with the same controller": as the target chosen before it.
        Rule<G.WithSameController>((g, ctx) => new SharedController("WithEarlier"));
        // "With mana value 4 or 5", "with power 4, 5, or 6": any one of the numbers.
        Rule<ManyOf<G.Quantity>>((g, ctx) => g.Items.Select(QuantityOf).ToList() is { Count: > 1 } values && values.All(x => x is not (null or IOpaque))
            ? new AnyOf(values)
            : Opaque(typeof(Quantity), ctx.TextOf(g), "ManyOf<Quantity>"));
        // "Enchanted creature has {this}", on an Aura named for the keyword it gives.
        Rule<G.FearRule>((g, ctx) =>
            ctx.Document?.Name is { Length: > 0 } name && Enum.TryParse<G.Keyword>(name.Replace(" ", ""), ignoreCase: true, out var keyword)
                ? new StaticAbility(new Pump(new ObjectSelector(Quantifier.Attached, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], Qualifiers: [Q(G.AttachedBy.Enchanted)])), Keywords: [new KeywordInstance(keyword.ToString())]))
                : new OpaqueAbility(ctx.TextOf(g), nameof(G.FearRule)));
    }

    static ObjectSelector AtLeast(int count, ObjectFilter filter) =>
        new(Quantifier.Count, filter, new Bound(new Fixed(count), Comparison.GreaterOrEqual));

    /// <summary>
    /// "To solve — {condition}": at the beginning of its controller's end step, a Case that isn't solved becomes solved
    /// if the condition holds.
    /// </summary>
    static Ability ToSolve(Condition condition) =>
        new FlavorAbility("to solve", new TriggeredAbility(
            new PhaseEvent(new PhaseRef(nameof(G.Phase.EndStep), "Beginning", new PlayerSelector(PlayerKind.You))),
            new BecomesAspect(new Self(), [_solved]),
            new And([new ObjectIs(new Self(), [_solved], Negated: true), condition])));
}
