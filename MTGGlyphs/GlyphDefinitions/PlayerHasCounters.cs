namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player having counters of a kind, as a condition: "defending player has a rad counter", "you have three or more experience counters", "an opponent has ten or more rad counters". "A" is one or more.</summary>
/// <exampledoc>Nightkin Ambusher</exampledoc>
/// <examplecapture>defending player has a rad counter</examplecapture>
[Dependent]
public class PlayerHasCounters : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Pattern("(has|have)"), Prop(Count), Prop(Kind), Plural("counter")];

    public OneOf<WhichPlayer?, PlayerReference> Player { get; set; }
    public OneOf<AtLeastCount, Quantity?> Count { get; set; }
    public CounterType Kind { get; set; }
}
