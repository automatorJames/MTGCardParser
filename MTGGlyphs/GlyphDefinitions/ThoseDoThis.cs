namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One or another of creatures spoken of before doing something: "any of those creatures deals combat damage to a player", "either of those creatures attacks".</summary>
/// <exampledoc>Tamiyo, Field Researcher</exampledoc>
/// <examplecapture>either of those creatures deals combat damage</examplecapture>
[Dependent]
public class ThoseDoThis : Glyph
{
    public override Nib[] Nibs => [Alt("any", "either", "one"), "of those creatures", Prop(Event), Prop(Turn)];

    public PermanentEvent Event { get; set; }

    [Optional]
    public TurnSpan? Turn { get; set; }
}
