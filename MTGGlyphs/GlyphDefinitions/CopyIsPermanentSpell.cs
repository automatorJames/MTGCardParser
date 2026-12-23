namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whether a copy just made is of a permanent spell.</summary>
/// <exampledoc>Spider-Verse</exampledoc>
/// <examplecapture>the copy is a permanent spell</examplecapture>
[Dependent]
public class CopyIsPermanentSpell : Glyph
{
    public override Nib[] Nibs => ["the copy is a permanent spell"];
}
