namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Well-Laid Plans, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Well-Laid Plans</exampledoc>
[Fallback]
public class WellLaidPlansRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent all damage that would be dealt to a creature by another creature if they share a color"];

    // The source is another creature sharing a color with the creature the damage would be dealt to.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.PreventDamage(
            new Ir.Special("All"),
            To: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
            Source: new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "a creature", "creature")),
                        new Ir.SharesCharacteristic("Color", new Ir.Reference("#1", "a creature", "creature"))]))));
}
