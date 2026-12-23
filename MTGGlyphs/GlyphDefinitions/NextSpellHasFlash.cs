namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The next spell cast this turn castable at instant speed: "the next sorcery spell you cast this turn can be cast as though it had flash".</summary>
/// <exampledoc>Quicken</exampledoc>
/// <examplecapture>the next sorcery spell you cast this turn can be cast as though it had flash</examplecapture>
public class NextSpellHasFlash : Glyph
{
    public override Nib[] Nibs => ["the next", Prop(Spell), Prop(Chosen), "you cast this turn can be cast as though it had flash"];

    [Referent]
    [Singular]
    public OneOf<QualifiedSpellNoun, SpellNoun> Spell { get; set; }

    [Optional]
    public ChosenAspect? Chosen { get; set; }
}
