namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player playing a land, as the first of two events: "you play a land from exile" (or cast a spell from exile).</summary>
/// <exampledoc>Pia Nalaar, Consul of Revival</exampledoc>
/// <examplecapture>you play a land from exile</examplecapture>
[Dependent]
public class PlayerPlaysLand : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Pattern("plays?"), "a land", Prop(From)];

    public WhichPlayer Player { get; set; }

    public FromZone From { get; set; }
}
