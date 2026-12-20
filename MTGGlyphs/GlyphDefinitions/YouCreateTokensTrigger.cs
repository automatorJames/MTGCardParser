namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A trigger on its controller making tokens: "whenever you create a token, …", "whenever you create one or more creature tokens, …", "… for the first time each turn, …" - the tokens entering under that player's control.</summary>
/// <exampledoc>Staff of the Storyteller</exampledoc>
/// <examplecapture>whenever you create one or more creature tokens, put a story counter on this artifact</examplecapture>
public class YouCreateTokensTrigger : Glyph
{
    public override Nib[] Nibs => [Alt("when", "whenever"), "you create", Prop(Tokens), Prop(FirstTime), ",", Prop(Effect)];

    public OneOf<OneOrMorePermanents, IndefinitePermanent> Tokens { get; set; }
    [Optional]
    [RegexPattern("for the first time each turn")]
    public bool FirstTime { get; set; }
    public DynamicGlyph Effect { get; set; }
}
