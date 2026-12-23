namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rakdos, the Showstopper, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rakdos, the Showstopper</exampledoc>
[Fallback]
public class RakdosTheShowstopperRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy each creature whose coin comes up tails"];

    // ForEachOf over objects of a FlipCoin: a coin for each, Last the objects whose coin came up tails; destroyed together.
    public Ir.IrNode Means => new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature])));
}
