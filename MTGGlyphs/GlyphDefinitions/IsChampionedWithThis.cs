namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"A faerie is championed with this creature": exiled as it entered.</summary>
/// <exampledoc>Mistbind Clique</exampledoc>
/// <examplecapture>a faerie is championed with this creature</examplecapture>
[Dependent]
public class IsChampionedWithThis : Glyph
{
    public override Nib[] Nibs => [Prop(Championed), "is championed with", Prop(By)];

    public IndefinitePermanent Championed { get; set; }
    public ThisCreature By { get; set; }
}
