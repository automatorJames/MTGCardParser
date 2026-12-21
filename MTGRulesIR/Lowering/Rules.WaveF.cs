namespace MTGRulesIR.Lowering;

/// <summary>
/// Grammar added by wave-3 agent F (static-ability and miscellaneous leftovers) that needed lowering rules of its own.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterWaveF()
    {
        // "Put target nonland permanent into its owner's library just beneath the top x cards of that library": x cards
        // above it (read with the effect's x: the spell's X, or "where x is the result").
        Rule<G.PutBeneathTopCards>((g, ctx) =>
            new ChangeZone(LowerAs<Selector>(g.Moved, ctx), new ZoneRef("Library", new PlayerSelector(PlayerKind.OwnerOf, new Reference(null, "its")), "BeneathTheTopX")));
        // "Put onto the battlefield under your control all creature cards in all graveyards that were put there from the
        // battlefield this turn": the destination first, as "return to the battlefield all …" words it.
        Rule<G.PutOntoBattlefieldFirst>((g, ctx) => ToBattlefield(LowerAs<Selector>(g.Moved, ctx), g.Destination, ctx));
        // "Target land card in a graveyard that was milled this turn": milled (and still where it was milled to) in the span.
        Rule<G.MilledRecently>((g, ctx) => new Satisfying(new Happened(new ObjectEvent(null, ["Milled"]), g.Span.ToString())));
    }
}
