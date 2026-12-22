namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Loss of the legendary supertype after a copy's other exception.</summary>
/// <exampledoc>Irenicus's Vile Duplication</exampledoc>
/// <examplecapture>and it isn't legendary</examplecapture>
[Dependent]
public class CopyNotLegendaryTail : Glyph
{
    public override Nib[] Nibs => [Alt("and it isn't legendary", "and they aren't legendary")];
}
