namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Spells taken one by one: "each creature spell you cast" (has emerge), "each noncreature spell you cast from exile".</summary>
/// <exampledoc>Herigast, Erupting Nullkite</exampledoc>
/// <examplecapture>each creature spell you cast</examplecapture>
[Dependent]
public class EachSpellCast : Glyph
{
    public override Nib[] Nibs => ["each", Prop(Spells)];

    public SpellsCast Spells { get; set; }
}
