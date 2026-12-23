namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Getaway Glamer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Getaway Glamer</exampledoc>
[Fallback]
public class GetawayGlamerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["+ {2} — destroy target creature if no other creature has greater power"];

    public Ir.IrNode Means => new Ir.Mode(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], With: [new Ir.HasExtreme("Power", "Greatest")]),
                Binding: "#1")),
        new Ir.PayMana(["{2}"]));
}
