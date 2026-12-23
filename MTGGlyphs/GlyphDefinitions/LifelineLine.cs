namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lifeline, held whole with what it means.</summary>
/// <exampledoc>Lifeline</exampledoc>
[WholeLine]
public class LifelineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature dies, if another creature is on the battlefield, return the first card to the battlefield under its owner's control at the beginning of the next end step"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"), ["Dies"]),
        new Ir.Delayed(
            new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                new("Battlefield"),
                UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")))),
        new Ir.ThereAre(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Zone: new("Battlefield")), Other: true)));
}
