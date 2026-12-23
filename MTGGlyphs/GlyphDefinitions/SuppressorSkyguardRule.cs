namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Suppressor Skyguard, held whole with what it means.</summary>
/// <exampledoc>Suppressor Skyguard</exampledoc>
[Fallback]
public class SuppressorSkyguardRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player attacks you, if that player has another opponent who isn't being attacked, prevent all combat damage that would be dealt to you this combat"];

    // Two players: the attacking player has no other opponent.
    public Ir.IrNode Means => Nothing;
}
