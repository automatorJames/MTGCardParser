namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One effect on something a legend named by its short name does, or on another event: "whenever carth enters or a planeswalker you control dies, …".</summary>
/// <exampledoc>Carth the Lion</exampledoc>
/// <examplecapture>whenever carth enters or a planeswalker you control dies, look at the top seven cards of your library</examplecapture>
[TokenizationOrder(-1)]
public class LegendEitherTrigger : Glyph
{
    public override Nib[] Nibs => [Alt("when", "whenever"), Prop(Legend), Prop(Event), "or", Prop(Second), ",", Prop(Effect)];

    public ShortName Legend { get; set; }
    public PermanentEvent Event { get; set; }
    public PermanentDoes Second { get; set; }
    public DynamicGlyph Effect { get; set; }
}
