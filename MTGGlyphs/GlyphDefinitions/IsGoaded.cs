namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature goaded for as long as a static ability says, as a predicate: "enchanted creature gets +2/+2 and is goaded", "equipped creature gets +2/+0 and is goaded". With two players it attacks each combat if able.</summary>
/// <exampledoc>Shiny Impetus</exampledoc>
/// <examplecapture>is goaded</examplecapture>
[Dependent]
public class IsGoaded : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["is goaded"];
}
