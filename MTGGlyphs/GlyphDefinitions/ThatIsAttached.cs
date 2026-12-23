namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"That's enchanted", "that's enchanted or equipped", after a noun and who controls it.</summary>
/// <exampledoc>Dogmeat, Ever Loyal</exampledoc>
/// <examplecapture>that's enchanted or equipped</examplecapture>
[Dependent]
public class ThatIsAttached : Glyph
{
    public override Nib[] Nibs => ["that's", Prop(Attachment), Prop(OrEquipped)];

    public AttachedBy Attachment { get; set; }
    [RegexPattern("or equipped")]
    public bool OrEquipped { get; set; }
}
