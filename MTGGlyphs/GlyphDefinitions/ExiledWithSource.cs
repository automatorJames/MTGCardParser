namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Which exiled cards: "exiled with this enchantment".</summary>
/// <exampledoc>Omenpath Journey</exampledoc>
/// <examplecapture>exiled with this enchantment</examplecapture>
[Dependent]
public class ExiledWithSource : Glyph
{
    public override Nib[] Nibs => ["exiled with", Prop(Source)];

    public OneOf<ThisCreature, This, ShortNameObject, It> Source { get; set; }
}
