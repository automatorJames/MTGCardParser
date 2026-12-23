namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Until the next card is exiled by the same source: "until you exile another card with this artifact".</summary>
/// <exampledoc>Furious Rise</exampledoc>
/// <examplecapture>until you exile another card with this enchantment</examplecapture>
[Dependent]
public class UntilAnotherExiled : Glyph
{
    public override Nib[] Nibs => ["until you exile another card with", Prop(Source)];

    public OneOf<This, ThisCreature> Source { get; set; }
}
