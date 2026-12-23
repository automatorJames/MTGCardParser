namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Being a creature of a size, as a standing state: "is a 4/4 human soldier creature with indestructible that's still a planeswalker", "are 2/2 creatures with first strike".</summary>
/// <exampledoc>Natural Emergence</exampledoc>
/// <examplecapture>are 2/2 creatures with first strike</examplecapture>
[Dependent]
public class IsCreatureOfSize : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Prop(Verb), Prop(Creature), Prop(InAddition), Prop(Duration)];

    public TypeCopula Verb { get; set; }

    public CreatureOfSize Creature { get; set; }

    [RegexPattern("in addition to (its|their) other (colors and types|types)")]
    public bool InAddition { get; set; }

    [Optional]
    public EffectDuration Duration { get; set; }
}
