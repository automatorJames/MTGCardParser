namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Someone's spell as what a trigger is about: "an instant or sorcery spell you control".</summary>
/// <exampledoc>Bloodfeather Phoenix</exampledoc>
/// <examplecapture>an instant or sorcery spell you control</examplecapture>
[Dependent]
public class SpellOf : Glyph
{
    public override Nib[] Nibs => [Prop(Spell), Prop(Controller)];

    public IndefiniteSpell Spell { get; set; }

    public ControlledBy Controller { get; set; }
}
