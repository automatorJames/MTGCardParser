namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Iridian Maelstrom, held whole with what it means.</summary>
/// <exampledoc>Iridian Maelstrom</exampledoc>
[Fallback]
public class IridianMaelstromRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy each creature that isn't all colors"];

    // Each creature with fewer than five colors (not all colors) is destroyed.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], With: [new Ir.CharacteristicBound(["Colors"], 5, Ir.Comparison.Less)]),
                Binding: "#1")));
}
