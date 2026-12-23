namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Primitive Justice, held whole with what it means.</summary>
/// <exampledoc>Primitive Justice</exampledoc>
[WholeLine]
public class PrimitiveJusticeSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target artifact. for each additional {1}{r} you paid, destroy another target artifact. for each additional {1}{g} you paid, destroy another target artifact, and you gain 1 life"];

    // One target plus one per {1}{r} and per {1}{g} paid; 1 life per {1}{g}.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Artifact]),
                    new Ir.Arithmetic(
                        new Ir.Arithmetic(1, "Plus", new Ir.TimesKickedWith("{1}{r}")),
                        "Plus",
                        new Ir.TimesKickedWith("{1}{g}")),
                    Binding: "#1")),
            new Ir.GainLife(You, new Ir.TimesKickedWith("{1}{g}"))));
}
