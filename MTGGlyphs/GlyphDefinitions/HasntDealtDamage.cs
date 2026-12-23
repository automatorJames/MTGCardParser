namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something that hasn't dealt damage yet: "as long as this creature hasn't dealt damage yet".</summary>
/// <exampledoc>Palladia-Mors, the Ruiner</exampledoc>
/// <examplecapture>{this} hasn't dealt damage yet</examplecapture>
[Dependent]
public class HasntDealtDamage : Glyph
{
    public override Nib[] Nibs => [Prop(Source), "hasn't dealt damage yet"];

    public OneOf<PermanentPhrase, ShortName> Source { get; set; }
}
