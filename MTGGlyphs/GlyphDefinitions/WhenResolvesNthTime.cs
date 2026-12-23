namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What is done as an ability resolves for the second or third time in a turn, its targets chosen then.</summary>
/// <exampledoc>Gimli, Mournful Avenger</exampledoc>
/// <examplecapture>when this ability resolves for the third time this turn, gimli fights up to one target creature you don't control</examplecapture>
public class WhenResolvesNthTime : Glyph
{
    public override Nib[] Nibs => ["when this ability resolves for the", Prop(Ordinal), "time this turn,", Prop(Effect)];

    public SpellOrdinal Ordinal { get; set; }

    public DynamicGlyph Effect { get; set; }
}
