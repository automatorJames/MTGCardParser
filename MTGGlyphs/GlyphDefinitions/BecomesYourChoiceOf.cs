namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Becoming one of several creatures: "becomes your choice of a 3/3 creature, a 2/2 creature with flying, or a 1/6 creature with defender".</summary>
/// <exampledoc>Primal Plasma</exampledoc>
/// <examplecapture>becomes your choice of a 3/3 creature, a 2/2 creature with flying, or a 1/6 creature with defender</examplecapture>
[Dependent]
public class BecomesYourChoiceOf : Glyph, IPredicate
{
    public override Nib[] Nibs => [Alt("becomes", "become"), "your choice of", Prop(Options), Prop(InAddition)];

    public ManyOf<CreatureOfSizeOption> Options { get; set; }

    [RegexPattern("in addition to (its|their) other types")]
    public bool InAddition { get; set; }
}
