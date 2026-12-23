namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player controlling more of a kind than another by a margin: "an opponent controls at least four more creatures than you".</summary>
/// <exampledoc>Avatar of Might</exampledoc>
/// <examplecapture>an opponent controls at least four more creatures than you</examplecapture>
[Dependent]
public class ControlsManyMore : Glyph
{
    public override Nib[] Nibs => [Prop(Player), "controls at least", Prop(Margin), "more", Prop(Kind), "than you"];

    public WhichPlayer Player { get; set; }

    public Quantity Margin { get; set; }

    public PluralKind Kind { get; set; }
}
