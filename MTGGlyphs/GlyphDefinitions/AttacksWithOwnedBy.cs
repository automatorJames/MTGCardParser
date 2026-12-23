namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"You attack with a creature an opponent owns".</summary>
/// <exampledoc>Nihiloor</exampledoc>
/// <examplecapture>you attack with a creature an opponent owns</examplecapture>
[Dependent]
public class AttacksWithOwnedBy : Glyph
{
    public override Nib[] Nibs => ["you attack with", Prop(Creature)];

    public IndefinitePermanent Creature { get; set; }
}
