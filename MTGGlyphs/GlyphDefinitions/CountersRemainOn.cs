namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something keeping its counters where it would lose them: "counters remain on {this} as it moves to any zone other than a player's hand or library".</summary>
/// <exampledoc>Skullbriar, the Walking Grave</exampledoc>
/// <examplecapture>counters remain on skullbriar as it moves to any zone other than a player's hand or library</examplecapture>
public class CountersRemainOn : Glyph
{
    public override Nib[] Nibs => ["counters remain on", Prop(On), "as it moves to any zone other than a player's hand or library"];

    public OneOf<This, ThisCreature, ShortName> On { get; set; }
}
