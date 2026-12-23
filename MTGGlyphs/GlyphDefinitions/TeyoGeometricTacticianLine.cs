namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Teyo, Geometric Tactician, held whole with what it means.</summary>
/// <exampledoc>Teyo, Geometric Tactician</exampledoc>
[WholeLine]
public class TeyoGeometricTacticianLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−2]: choose left or right. until your next turn, each player may attack only the nearest opponent in the last chosen direction and planeswalkers controlled by that opponent"];

    // With two players the nearest opponent in either direction is the one opponent, so the choice and the attack limit change nothing: the ability is a loyalty cost alone.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(-2, Steps());
}
