namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The life paid for a permanent as it entered: "the life paid as it entered", "the life paid as this artifact entered".</summary>
/// <exampledoc>Minion of the Wastes</exampledoc>
/// <examplecapture>the life paid as it entered</examplecapture>
[Dependent]
public class LifePaidAsEntered : Glyph
{
    public override Nib[] Nibs => ["the life paid as", Prop(Permanent), "entered"];

    public OneOf<It, This, ThisCreature> Permanent { get; set; }
}
