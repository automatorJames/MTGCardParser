namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"it isn't being declared as an attacker".</summary>
/// <exampledoc>Verity Circle</exampledoc>
/// <examplecapture>it isn't being declared as an attacker</examplecapture>
[Dependent]
public class NotDeclaredAttacking : Glyph
{
    public override Nib[] Nibs => [Prop(Subject), "isn't being declared as an attacker"];

    public It Subject { get; set; }
}
