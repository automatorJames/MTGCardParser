namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shredder, Shadow Master, held whole with what it means.</summary>
/// <exampledoc>Shredder, Shadow Master</exampledoc>
[WholeLine]
public class ShredderShadowMasterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever shredder attacks a player, for each other opponent, create a token that's a copy of shredder tapped and attacking that player, except it isn't legendary. sacrifice those tokens at end of combat"];

    // Two players: there is no other opponent to make a copy for.
    public Ir.IrNode Means => Nothing;
}
