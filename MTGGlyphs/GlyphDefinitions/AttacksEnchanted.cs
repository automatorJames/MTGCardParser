namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"You attack enchanted player": with one or more creatures.</summary>
/// <exampledoc>Archnemesis</exampledoc>
/// <examplecapture>you attack enchanted player</examplecapture>
[Dependent]
public class AttacksEnchanted : Glyph
{
    public override Nib[] Nibs => ["you attack enchanted player"];


}
