namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Creating tokens of different kinds in one effect: "create a 1/1 white human soldier creature token and a food token", "create a clue token, a food token, and a treasure token", "create x 1/1 white halfling creature tokens and x food tokens", or as what a subject does, "(enchanted opponent) creates a clue token, a food token, and a junk token".</summary>
/// <exampledoc>Fae Offering</exampledoc>
/// <examplecapture>create a clue token, a food token, and a treasure token</examplecapture>
public class CreateSeveralTokens : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Pattern("creates?"), Prop(Tokens)];

    public ManyOf<OneOf<TokenWithQuotedAbility, NamedLegendaryToken, TokenDescription, PredefinedTokenWithCounters, PredefinedTokens>> Tokens { get; set; }
}
