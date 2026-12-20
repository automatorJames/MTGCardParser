namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"with no abilities": a creature or card with neither abilities nor keywords (vanilla); "with abilities", one that has some.</summary>
/// <exampledoc>Ruxa, Patient Professor</exampledoc>
/// <examplecapture>with no abilities</examplecapture>
[Dependent]
public class WithNoAbilities : Glyph
{
    public override Nib[] Nibs => ["with", Prop(No), "abilities"];

    [Optional]
    [RegexPattern("no")]
    public bool? No { get; set; }
}
