namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A sentence saying what the object just named now is, with no "in addition": "it's an enchantment", of a creature card just returned to the battlefield. Said as a condition it is <see cref="CardIsKind"/> or <see cref="ItIsOfType"/> with more words.</summary>
/// <exampledoc>Enduring Curiosity</exampledoc>
/// <examplecapture>it's an enchantment</examplecapture>
public class ItIsNowType : Glyph
{
    public override Nib[] Nibs => [Prop(It), Pattern("an?"), Prop(Kind)];

    public ItIs It { get; set; }
    public CardType Kind { get; set; }
}
