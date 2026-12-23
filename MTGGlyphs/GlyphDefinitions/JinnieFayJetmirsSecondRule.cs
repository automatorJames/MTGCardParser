namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Jinnie Fay, Jetmir's Second, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Jinnie Fay, Jetmir's Second</exampledoc>
/// <examplecapture>if you would create one or more tokens, you may instead create that many 2/2 green cat creature tokens with haste or that many 3/1 green dog creature tokens with vigilance</examplecapture>
[Fallback]
public class JinnieFayJetmirsSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would create one or more tokens, you may instead create that many 2/2 green cat creature tokens with haste or that many 3/1 green dog creature tokens with vigilance"];

    // Optional token substitution, chosen once per event.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.CreateTokens(new Ir.TokenSpec())),
            new Ir.Instead(
                new Ir.Optional(
                    new Ir.ChoiceOf(
                        [
                            new Ir.CreateTokens(
                                new Ir.TokenSpec(["Creature"], ["Cat"], ["Green"], 2, 2, Keywords: [new("Haste")]),
                                new Ir.Special("ThatMany")),
                            new Ir.CreateTokens(
                                new Ir.TokenSpec(["Creature"], ["Dog"], ["Green"], 3, 1, Keywords: [new("Vigilance")]),
                                new Ir.Special("ThatMany"))]),
                    You))));
}
