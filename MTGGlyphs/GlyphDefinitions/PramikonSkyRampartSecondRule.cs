namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Pramikon, Sky Rampart, held whole with what it means.</summary>
/// <exampledoc>Pramikon, Sky Rampart</exampledoc>
[Fallback]
public class PramikonSkyRampartSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may attack only the nearest opponent in the chosen direction and planeswalkers controlled by that opponent"];

    // With two players the nearest opponent in either direction is the one opponent, so the choice and the attack limit change nothing.
    public Ir.IrNode Means => Nothing;
}
