namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player drawing a card as one half of a compound trigger: "whenever an opponent draws a card except the first one they draw in each of their draw steps", after "when this creature enters and".</summary>
/// <exampledoc>Orcish Bowmasters</exampledoc>
/// <examplecapture>whenever an opponent draws a card except the first one they draw in each of their draw steps</examplecapture>
[Dependent]
public class DrawTriggerEvent : Glyph
{
    public override Nib[] Nibs => [Alt("when", "whenever"), Prop(Player), Alt("draw", "draws"), "a card", Prop(ExceptFirst)];

    public OneOf<WhichPlayer?, PlayerGroup?> Player { get; set; }
    [Optional]
    public ExceptFirstDraw ExceptFirst { get; set; }
}
