namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of River Song, held whole with what it means.</summary>
/// <exampledoc>River Song</exampledoc>
[Fallback]
public class RiverSongRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["meet in reverse — you draw cards from the bottom of your library rather than the top"];

    public Ir.IrNode Means => new Ir.FlavorAbility("Meet in Reverse", new Ir.StaticAbility(new Ir.DrawsFromBottom(You)));
}
