namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Either of two conditions, each with its own "if": "you do or if you control a dragon", "that creature's power is 2 or less or if you control another lizard".</summary>
/// <exampledoc>Dragon's Disciple</exampledoc>
/// <examplecapture>you do or if you control a dragon</examplecapture>
[Dependent]
public class EitherIf : Glyph
{
    public override Nib[] Nibs => [Prop(First), "or if", Prop(Second)];

    public OneOf<Outcome, GameState> First { get; set; }

    public GameState Second { get; set; }
}
