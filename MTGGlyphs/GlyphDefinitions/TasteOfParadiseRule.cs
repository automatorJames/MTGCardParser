namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Taste of Paradise, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Taste of Paradise</exampledoc>
[Fallback]
public class TasteOfParadiseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you gain 3 life plus an additional 3 life for each additional {1}{g} you paid"];

    // 3 life, and 3 more for each extra {1}{G} paid.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.GainLife(
            You,
            new Ir.Arithmetic(3, "Plus", new Ir.Arithmetic(3, "Times", new Ir.Special("TimesAdditionalCostPaid")))));
}
