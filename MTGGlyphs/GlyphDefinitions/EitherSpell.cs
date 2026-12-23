namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two kinds of spell of which either will do, each said in full: "an equipment spell or a spell that targets a creature you control", "a noncreature spell or a dragon spell".</summary>
/// <exampledoc>Danitha, Sword of Hope</exampledoc>
/// <examplecapture>an equipment spell or a spell that targets a creature you control</examplecapture>
[Dependent]
public class EitherSpell : Glyph
{
    public override Nib[] Nibs => [Prop(First), "or", Prop(Second), Prop(Narrowed)];

    public IndefiniteSpell First { get; set; }

    public IndefiniteSpell Second { get; set; }

    [Optional]
    public SpellNarrowing Narrowed { get; set; }
}
