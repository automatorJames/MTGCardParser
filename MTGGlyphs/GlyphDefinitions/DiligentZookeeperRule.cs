namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Diligent Zookeeper, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Diligent Zookeeper</exampledoc>
[Fallback]
public class DiligentZookeeperRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each non-human creature you control gets +1/+1 for each of its creature types, to a maximum of 10"];

    // The creature's own types, ten at most.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Not(CreatureType.Human)], YouControl)),
            1,
            1,
            PerEach: new Ir.Arithmetic(new Ir.DistinctCount("CreatureTypes", new Ir.Reference(null, "its")), "Min", 10)));
}
