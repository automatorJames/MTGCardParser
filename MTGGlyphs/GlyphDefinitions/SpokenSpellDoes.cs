namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell spoken of before, or the copy made of it, and what it gains or does: "that spell gains sunburst", "the copy gains haste".</summary>
/// <exampledoc>Solar Array</exampledoc>
/// <examplecapture>that spell gains sunburst</examplecapture>
public class SpokenSpellDoes : Glyph
{
    public override Nib[] Nibs => [Prop(Spell), Prop(Predicate)];

    public OneOf<ThatStackObject, TheCopy> Spell { get; set; }

    [TypeFilter(typeof(IPredicate))]
    public DynamicGlyph Predicate { get; set; }
}
