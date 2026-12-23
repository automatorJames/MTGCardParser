namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whatever is on the battlefield, or a player: "a permanent or player", as what a spell might target.</summary>
/// <exampledoc>Radiate</exampledoc>
/// <examplecapture>permanent or player</examplecapture>
[Dependent]
public class AnyPermanentOrPlayer : Glyph
{
    public override Nib[] Nibs => ["permanent or player"];
}
