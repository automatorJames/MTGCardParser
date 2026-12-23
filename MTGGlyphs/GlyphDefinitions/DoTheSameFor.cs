namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An effect done over again to other cards, the second half of a sentence: "return all non-aura enchantment cards from your graveyard to the battlefield, then do the same for aura cards".</summary>
/// <exampledoc>Estrid, the Masked</exampledoc>
/// <examplecapture>do the same for aura cards</examplecapture>
[Dependent]
public class DoTheSameFor : Glyph
{
    public override Nib[] Nibs => [Pattern("(do|does) the same for"), Prop(Cards), "cards"];

    public QualifierWords Cards { get; set; }
}
