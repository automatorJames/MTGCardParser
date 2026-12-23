namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Portcullis, held whole with what it means.</summary>
/// <exampledoc>Portcullis</exampledoc>
[WholeLine]
public class PortcullisLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature enters, if there are two or more other creatures on the battlefield, exile that creature. return that card to the battlefield under its owner's control when this artifact leaves the battlefield"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Exile(new Ir.Reference("#1", "that creature"), new Ir.UntilThisLeaves()),
        new Ir.CompareCount(
            new Ir.CountOf(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Zone: new("Battlefield")), Other: true)),
            Ir.Comparison.GreaterOrEqual,
            2));
}
