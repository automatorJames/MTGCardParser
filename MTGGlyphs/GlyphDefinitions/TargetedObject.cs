namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a spell or ability targets, named by that: "the creature it targets".</summary>
/// <exampledoc>Warrior's Blades</exampledoc>
/// <examplecapture>the creature it targets</examplecapture>
[Dependent]
public class TargetedObject : Glyph
{
    public override Nib[] Nibs => ["the", Prop(CardType), "it targets"];

    public CardType CardType { get; set; }
}
