namespace MTGRulesIR.Lowering;

/// <summary>Short sentences beside an effect: where its excess damage goes, who may activate an ability and when, which creatures crewed, mana by the number.</summary>
public sealed partial class Lowerer
{
    void RegisterShortSentences()
    {
        // "Excess damage is dealt to that creature's controller instead": what was beyond lethal, once it is known.
        Rule<G.ExcessGoesToController>((g, ctx) =>
            new DealDamage(new Self(), [new DamagePortion(new AmountThisWay(nameof(ThisWayAmountKind.ExcessDamage)), new PlayerSelector(PlayerKind.ControllerOf, LowerAs<Selector>(g.Whose, ctx)))]));
        Rule<G.EachSpellCast>((g, ctx) => LowerAs<Selector>(g.Spells, ctx));
        Rule<G.AndOnly>((g, ctx) => new ActivationLimits(TimingsOf(g, ctx)));
        Rule<G.ThatCrewedIt>((g, ctx) =>
            new Satisfying(new Happened(new ObjectEvent(null, [g.How == G.CrewedOrSaddled.Crewed ? "CrewsAVehicle" : "SaddlesAMount"]), nameof(G.TurnSpan.ThisTurn))));
        Rule<G.RepeatedMana>((g, ctx) =>
            QuantityOf(g.Count) is Fixed { Value: var count }
                ? new ManaAmount(Enumerable.Repeat(SymbolText(g.Symbol), count).ToList())
                : new ManaAmount([SymbolText(g.Symbol)], QuantityOf(g.Count)));
    }

    /// <summary>"And only as a sorcery", "but only during their turn": the limit as a timing.</summary>
    List<Timing> TimingsOf(G.AndOnly only, LoweringContext ctx) =>
        only is null ? []
        : Lower(only.When, ctx) switch
        {
            Timing timing => [timing],
            ActivationLimits limits => [.. limits.Timings],
            _ => [new Timing(OpenSlots.Placeholder)],
        };
}
