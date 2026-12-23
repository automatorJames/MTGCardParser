namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of V.A.T.S., held whole with what it means.</summary>
/// <exampledoc>V.A.T.S.</exampledoc>
[WholeLine]
public class VATSLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose any number of target creatures with equal toughness. destroy the chosen creatures"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], With: [new Ir.ShareAspect("Toughness")]),
                new Ir.Special("AnyNumber"))));
}
