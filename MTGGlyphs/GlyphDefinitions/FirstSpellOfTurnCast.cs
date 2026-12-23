namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"The first noncreature spell of a turn is cast": by any player.</summary>
/// <exampledoc>Nullstone Gargoyle</exampledoc>
/// <examplecapture>the first noncreature spell of a turn is cast</examplecapture>
[Dependent]
public class FirstSpellOfTurnCast : Glyph
{
    public override Nib[] Nibs => ["the first", Prop(Qualifiers), "spell of a turn is cast"];

    [Optional]
    public QualifierWords Qualifiers { get; set; }
}
