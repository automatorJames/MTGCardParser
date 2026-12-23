namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Invasion Plans, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Invasion Plans</exampledoc>
[Fallback]
public class InvasionPlansRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the attacking player chooses how each creature blocks each combat"];

    // The attacking player declares the blocks.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.ChooseBlocks(Player(Ir.PlayerKind.AttackingPlayer)));
}
