namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards milled recently, a qualifier on cards in a graveyard: "that was milled this turn", "that were milled this turn".</summary>
/// <exampledoc>Tato Farmer</exampledoc>
/// <examplecapture>that was milled this turn</examplecapture>
[Dependent]
public class MilledRecently : Glyph
{
    public override Nib[] Nibs => [Alt("that was milled", "that were milled"), Prop(Span)];

    public TurnSpan Span { get; set; }
}
