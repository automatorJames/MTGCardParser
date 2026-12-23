namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Masako the Humorless, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Masako the Humorless</exampledoc>
[Fallback]
public class MasakoTheHumorlessRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["tapped creatures you control can block as though they were untapped"];

    // Read where blockers are gathered: a tapped creature with the allowance may block.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CanAsThough(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            "Block",
            "Untapped",
            true));
}
