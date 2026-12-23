namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What you were told to do and can't: "you can't sacrifice a creature".</summary>
/// <exampledoc>Xathrid Demon</exampledoc>
/// <examplecapture>you can't sacrifice a creature</examplecapture>
[Dependent]
public class YouCannot : Glyph
{
    public override Nib[] Nibs => [Pattern("you (can't|don't)"), "sacrifice", Prop(What)];

    public IndefinitePermanent What { get; set; }
}
