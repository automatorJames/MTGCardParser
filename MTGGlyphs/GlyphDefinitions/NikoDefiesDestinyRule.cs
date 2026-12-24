namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Niko Defies Destiny, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Niko Defies Destiny</exampledoc>
[Fallback]
public class NikoDefiesDestinyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — you gain 2 life for each foretold card you own in exile"];

    // Cards foretold, not every exiled card with foretell.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1],
        new Ir.GainLife(
            You,
            new Ir.Product(
                2,
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            [new("Foretold", Vocabulary: "CardState")],
                            Controller: new(You, "Own"),
                            Zone: new("Exile")))))));
}
