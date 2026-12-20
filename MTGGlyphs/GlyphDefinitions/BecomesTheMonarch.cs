namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player other than you taking the monarch: "target opponent becomes the monarch", "target player becomes the monarch" ("you become the monarch" is a keyword action).</summary>
/// <exampledoc>Garland, Royal Kidnapper</exampledoc>
/// <examplecapture>becomes the monarch</examplecapture>
[Dependent]
public class BecomesTheMonarch : Glyph, IPredicate
{
    public override Nib[] Nibs => ["becomes the monarch"];
}
