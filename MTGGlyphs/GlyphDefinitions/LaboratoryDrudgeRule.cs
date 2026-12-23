namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Laboratory Drudge, held whole with what it means.</summary>
/// <exampledoc>Laboratory Drudge</exampledoc>
[Fallback]
public class LaboratoryDrudgeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each end step, draw a card if you've cast a spell from a graveyard or activated an ability of a card in a graveyard this turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        new Ir.Conditional(new Ir.Happened(new Ir.NamedEvent("CastOrActivatedFromAGraveyard"), "ThisTurn"), new Ir.Draw(You, 1)));
}
