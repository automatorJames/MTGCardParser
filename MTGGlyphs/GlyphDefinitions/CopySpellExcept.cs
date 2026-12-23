namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Copying a spell so that the copy differs from it: "copy that spell, except the copy isn't legendary", "copy it, except the copy is an artifact in addition to its other types", "copy target creature spell you control, except it isn't legendary if the spell is legendary".</summary>
/// <exampledoc>Iron Man, Bleeding Edge</exampledoc>
/// <examplecapture>copy it, except the copy isn't legendary</examplecapture>
public class CopySpellExcept : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Alt("copy", "copies"), Prop(Spell), ",", Prop(Change), Prop(IfLegendary)];

    public OneOf<CopiedSpell?, TargetSpell> Spell { get; set; }

    public OneOf<CopyLegendary, CopyIsDescribed> Change { get; set; }

    [RegexPattern("if the spell is legendary")]
    public bool IfLegendary { get; set; }
}
