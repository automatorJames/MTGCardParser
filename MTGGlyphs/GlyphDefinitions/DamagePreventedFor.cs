namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"Damage that would be dealt to you is prevented".</summary>
/// <exampledoc>Selfless Squire</exampledoc>
/// <examplecapture>damage that would be dealt to you is prevented</examplecapture>
[Dependent]
public class DamagePreventedFor : Glyph
{
    public override Nib[] Nibs => ["damage that would be dealt to", Prop(Player), "is prevented"];

    public WhichPlayer Player { get; set; }
}
