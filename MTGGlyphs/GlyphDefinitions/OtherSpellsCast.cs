namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Spells but not the one the card itself is: "other dragon spells you cast".</summary>
/// <exampledoc>The Ur-Dragon</exampledoc>
/// <examplecapture>other dragon spells you cast</examplecapture>
[Dependent]
public class OtherSpellsCast : Glyph
{
    public override Nib[] Nibs => ["other", Prop(Spells)];

    public SpellsCast Spells { get; set; }
}
