namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"You have the most life or are tied for most life".</summary>
/// <exampledoc>Preacher of the Schism</exampledoc>
/// <examplecapture>you have the most life or are tied for most life</examplecapture>
[Dependent]
public class HasMostLife : Glyph
{
    public override Nib[] Nibs => ["you have the most life or", Opt("are"), "tied for most life"];


}
