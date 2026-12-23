namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Life and Limb, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Life and Limb</exampledoc>
[Fallback]
public class LifeAndLimbRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["all forests and all saprolings are 1/1 green saproling creatures and forest lands in addition to their other types"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Animate(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([LandType.Forest])),
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Saproling]))]),
            1,
            1,
            ["Green"],
            ["Saproling", "Forest"],
            ["Creature", "Land"],
            InAddition: true));
}
