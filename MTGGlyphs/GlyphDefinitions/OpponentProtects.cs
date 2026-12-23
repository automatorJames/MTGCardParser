namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A battle an opponent has to protect: "if an opponent protects it, …".</summary>
/// <exampledoc>Portent Tracker</exampledoc>
/// <examplecapture>an opponent protects it</examplecapture>
[Dependent]
public class OpponentProtects : Glyph
{
    public override Nib[] Nibs => ["an opponent protects", Prop(Battle)];

    public It Battle { get; set; }
}
