namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Tokens with an ability in quotation marks, and what "x" is after the closing one: the definition is the number of tokens and no part of the ability.</summary>
/// <exampledoc>Tend the Pests</exampledoc>
[TokenizationOrder(0)]
public class CreateTokensWhereXIs : Glyph
{
    public override Nib[] Nibs => [Prop(Create), ",\"", "where x is", Prop(Definition)];

    public CreateToken Create { get; set; }
    public DynamicGlyph Definition { get; set; }
}
