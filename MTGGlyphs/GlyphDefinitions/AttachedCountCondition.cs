namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A number of Auras or Equipment attached to a permanent, as a condition: "two or more equipment are attached to it".</summary>
/// <exampledoc>Balan, Wandering Knight</exampledoc>
/// <examplecapture>two or more equipment are attached to it</examplecapture>
[Dependent]
public class AttachedCountCondition : Glyph
{
    public override Nib[] Nibs => [Prop(Count), Prop(Kind), Pattern("(?:are|is) attached to"), Prop(Holder)];

    public OneOf<AtLeastCount, AtLeastQuantity> Count { get; set; }
    public PluralKind Kind { get; set; }
    public PermanentPhrase Holder { get; set; }
}
