namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One of the creatures something may become: "a 2/2 creature with flying".</summary>
/// <exampledoc>Primal Plasma</exampledoc>
/// <examplecapture>a 2/2 creature with flying</examplecapture>
[Dependent]
public class CreatureOfSizeOption : Glyph
{
    public override Nib[] Nibs => [Pattern("an?"), Prop(Creature)];

    public CreatureOfSize Creature { get; set; }
}
