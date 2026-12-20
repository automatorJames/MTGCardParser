namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The active form of a replacement that adds a token to those created: "if you would create one or more treasure tokens, instead create those tokens plus an additional treasure token", "if you would create one or more tokens, instead create those tokens plus an additional food token" (see <see cref="TokenSubstitutionReplacement"/> for "… are created instead").</summary>
/// <exampledoc>Xorn</exampledoc>
/// <examplecapture>if you would create one or more treasure tokens, instead create those tokens plus an additional treasure token</examplecapture>
public class TokenCreationReplacement : Glyph
{
    public override Nib[] Nibs => ["if you would create one or more", Prop(Kind), "tokens, instead create those tokens plus an additional", Prop(Extra), "token"];

    [Optional]
    public OneOf<PredefinedToken?, CardType?> Kind { get; set; }
    public PredefinedToken Extra { get; set; }
}
