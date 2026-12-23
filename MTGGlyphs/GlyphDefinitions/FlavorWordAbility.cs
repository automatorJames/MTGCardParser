namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An ability under a one-off flavor word, which has no rules meaning: "keen senses — when this creature enters, draw a card", "fire breath — …". Like <see cref="AbilityWordAbility"/>, but the name is free text (one to eight words, not starting "each", which is a villainous choice's, with an ellipsis at either end: "... catch"); tried after it, so real ability words keep their lines.</summary>
/// <exampledoc>Owlbear</exampledoc>
/// <examplecapture>keen senses — when this creature enters, draw a card</examplecapture>
[YieldsTo(typeof(Glyph))]
public class FlavorWordAbility : Glyph
{
    public override Nib[] Nibs => [Pattern("(?!each )(?:∞|[0-9]+,[0-9]+(?: [a-z]+)+|(?:take [0-9]+|raid)(?: \\(?[a-z]+\\)?)+|(?:\\.\\.\\. )?[a-zà-ž][a-zà-ž0-9'!?-]*(,? [a-zà-ž][a-zà-ž0-9'!?-]*){0,7}(?: ?\\.\\.\\.\\??)?)"), "—", Prop(Ability)];

    public DynamicGlyph Ability { get; set; }
}
