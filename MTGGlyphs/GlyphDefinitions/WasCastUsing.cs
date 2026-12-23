namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent having been cast by an alternative cost: "they were cast using web-slinging", "that creature was cast for its warp cost".</summary>
/// <exampledoc>Full Bore</exampledoc>
/// <examplecapture>that creature was cast for its warp cost</examplecapture>
[Dependent]
public class WasCastUsing : Glyph
{
    public override Nib[] Nibs => [Prop(Spell), Alt("was", "were"), Alt("cast using", "cast for its"), Prop(Keyword), Prop(Cost)];

    public OneOf<It, They, ThatCard> Spell { get; set; }

    public Keyword Keyword { get; set; }

    [Optional]
    [RegexPattern("cost")]
    public bool Cost { get; set; }
}
