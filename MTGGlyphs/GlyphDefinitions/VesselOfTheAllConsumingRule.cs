namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Vessel of the All-Consuming, held whole with what it means.</summary>
/// <exampledoc>Vessel of the All-Consuming</exampledoc>
[Fallback]
public class VesselOfTheAllConsumingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals damage to a player, if it has dealt 10 or more damage to that player this turn, they lose the game"];

    // Ten from this creature to that player this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsDamageToAPlayer"]),
        new Ir.GameOutcome(new Ir.Reference(null, "that player"), "Lose"),
        new Ir.Happened(
            new Ir.PlayerAction(
                new Ir.Reference(null, "that player"),
                "WasDealtDamageAmount",
                ThisCard,
                Count: new Ir.Bound(10, Ir.Comparison.GreaterOrEqual)),
            "ThisTurn"));
}
