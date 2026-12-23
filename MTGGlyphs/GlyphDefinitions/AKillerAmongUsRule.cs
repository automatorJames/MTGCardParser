namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of A Killer Among Us, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>A Killer Among Us</exampledoc>
[Fallback]
public class AKillerAmongUsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["then secretly choose human, merfolk, or goblin"];

    // Three 1/1 tokens, then a secret choice among their types.
    public Ir.IrNode Means => new Ir.ChooseOption(You, [CreatureType.Human, CreatureType.Merfolk, CreatureType.Goblin]);
}
