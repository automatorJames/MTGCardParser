namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Some spell you cast this turn: "a creature spell you cast this turn".</summary>
/// <exampledoc>Summoning Trap</exampledoc>
/// <examplecapture>a creature spell you cast this turn</examplecapture>
[Dependent]
public class SpellYouCastThisTurn : Glyph
{
    public override Nib[] Nibs => [Pattern("an?"), Prop(Qualifiers), "spell you cast this turn"];

    [Optional]
    public QualifierWords Qualifiers { get; set; }
}
