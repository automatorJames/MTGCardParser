namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ashiok, Dream Render, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ashiok, Dream Render</exampledoc>
[Fallback]
public class AshiokDreamRenderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spells and abilities your opponents control can't cause their controller to search their library"];

    // A standing rule about each opponent: a spell or ability they control can't have them search their own library.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.PlayerCant(Player(Ir.PlayerKind.YourOpponents), "SearchOwnLibraryByOwnEffects"));
}
