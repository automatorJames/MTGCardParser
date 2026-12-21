namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two spells of different kinds, each one wanted: "both a creature spell and a noncreature spell" ("if you've cast both a creature spell and a noncreature spell this turn").</summary>
/// <exampledoc>Fae Offering</exampledoc>
/// <examplecapture>both a creature spell and a noncreature spell</examplecapture>
[Dependent]
public class BothSpells : Glyph
{
    public override Nib[] Nibs => ["both", Prop(First), "and", Prop(Second)];

    public IndefiniteSpell First { get; set; }
    public IndefiniteSpell Second { get; set; }
}
