namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The first card cycled in a turn, whose cycling cost is another: "you may pay {0} rather than pay the cycling cost of the first card you cycle each turn".</summary>
/// <exampledoc>Gavi, Nest Warden</exampledoc>
/// <examplecapture>of the first card you cycle each turn</examplecapture>
[Dependent]
public class FirstCardCycled : Glyph
{
    public override Nib[] Nibs => ["of the first card you cycle each turn"];
}

