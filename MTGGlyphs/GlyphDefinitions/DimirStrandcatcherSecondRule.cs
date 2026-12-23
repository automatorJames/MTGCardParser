namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Dimir Strandcatcher, held whole with what it means.</summary>
/// <exampledoc>Dimir Strandcatcher</exampledoc>
[Fallback]
public class DimirStrandcatcherSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each end step, if three or more cards were put into your graveyard from anywhere other than the battlefield this turn, draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        new Ir.Draw(You, 1),
        new Ir.Happened(new Ir.NamedEvent("ThreeCardsToYourGraveyardFromElsewhere"), "ThisTurn"));
}
