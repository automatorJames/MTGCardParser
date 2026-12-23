namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell's place among those you cast: "it was the second spell you cast this turn", "it's the second creature spell you cast this turn", "this spell is the first spell you've cast this game".</summary>
/// <exampledoc>Vengevine</exampledoc>
/// <examplecapture>it's the second creature spell you cast this turn</examplecapture>
[Dependent]
public class IsNthSpell : Glyph
{
    public override Nib[] Nibs => [Prop(Subject), "the", Prop(Ordinal), Prop(Spell), Alt("you cast", "you've cast"), Prop(ThisGame), Prop(ThisTurn)];

    public OneOf<ItIs, ItWas, ThisSpellIs> Subject { get; set; }

    public SpellOrdinal Ordinal { get; set; }

    public OneOf<QualifiedSpellNoun, SpellNoun> Spell { get; set; }

    [Optional]
    [RegexPattern("this game")]
    public bool ThisGame { get; set; }

    [Optional]
    [RegexPattern("this turn")]
    public bool ThisTurn { get; set; }
}
