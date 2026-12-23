namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Brothers Yamazaki, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Brothers Yamazaki</exampledoc>
[Fallback]
public class BrothersYamazakiRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if there are exactly two permanents named", Nib.This, "on the battlefield, the \"legend rule\" doesn't apply to them"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.LegendRuleOff(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], [Ir.Distinction.NamedThis])), 2));
}
