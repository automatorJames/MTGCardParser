namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Gisela, Blade of Goldnight, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Gisela, Blade of Goldnight</exampledoc>
[TokenizationOrder(-9)]
public class GiselaBladeOfGoldnightRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a source would deal damage to you or a permanent you control, prevent half that damage, rounded up"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source])),
                new Ir.DealDamage(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source])),
                    [
                        new(
                            null,
                            new Ir.Union(
                                [You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], Controller: YouControl))],
                                Ir.Connective.Or))])),
            new Ir.PreventDamage(new Ir.Scaled(new Ir.Special("ThatMuch"), "Half", "Up"))));
}
