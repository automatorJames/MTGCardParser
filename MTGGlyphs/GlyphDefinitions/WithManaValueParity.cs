namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"With an odd mana value", "with even mana values".</summary>
/// <exampledoc>Void Winnower</exampledoc>
/// <examplecapture>with even mana values</examplecapture>
[Dependent]
public class WithManaValueParity : Glyph
{
    public override Nib[] Nibs => [Pattern("with(?: an)?"), Prop(Parity), Pattern("mana values?")];

    public ManaValueParity Parity { get; set; }
}
