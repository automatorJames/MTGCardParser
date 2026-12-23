namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rampant Frogantua, held whole with what it means.</summary>
/// <exampledoc>Rampant Frogantua</exampledoc>
[Fallback]
public class RampantFrogantuaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature gets +10/+10 for each player who has lost the game"];

    // The game is over once a player has lost.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.Pump(ThisCard, 10, 10, PerEach: 0));
}
