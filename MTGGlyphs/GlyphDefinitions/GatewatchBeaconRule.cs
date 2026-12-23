namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Gatewatch Beacon, held whole with what it means.</summary>
/// <exampledoc>Gatewatch Beacon</exampledoc>
[Fallback]
public class GatewatchBeaconRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a planeswalker you control enters, if this artifact has loyalty counters on it, you may move a loyalty counter from this artifact onto that planeswalker"];

    // Afiya Grove's counter move, onto the planeswalker that entered.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Planeswalker], Controller: YouControl), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Optional(
            new Ir.MoveCounters(new("loyalty", 1), ThisCard, new Ir.Reference("#1", "that planeswalker", "planeswalker")),
            You),
        new Ir.HasCountersCondition(ThisCard, new("loyalty", null), Tense: "Has"));
}
