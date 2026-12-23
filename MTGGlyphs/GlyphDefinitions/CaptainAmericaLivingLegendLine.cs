namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Captain America, Living Legend, held whole with what it means.</summary>
/// <exampledoc>Captain America, Living Legend</exampledoc>
[WholeLine]
public class CaptainAmericaLivingLegendLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control becomes tapped during your turn, if it's the first time that creature has become tapped this turn, untap it"];

    // 'first time that creature' as the once-each-turn-for-each limiter.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["BecomesTapped"],
            Only: "ItsFirstTimeEachTurn"),
        new Ir.Untap(new Ir.Reference("#1", "it", "creature")),
        new Ir.ItsPhase(new("Turn", Whose: You)));
}
