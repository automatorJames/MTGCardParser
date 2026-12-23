namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell cast with mana that this card made, whatever else was spent: "using mana produced by" this land.</summary>
/// <exampledoc>Barracks of the Thousand</exampledoc>
/// <examplecapture>using mana produced by {this}</examplecapture>
[Dependent]
public class UsingManaFromThis : Glyph
{
    public override Nib[] Nibs => ["using mana produced by", Nib.This];
}
