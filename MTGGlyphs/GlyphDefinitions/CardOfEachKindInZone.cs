namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card of one kind, of another, or one of each, from somewhere: "a creature card and/or a land card from your hand".</summary>
/// <exampledoc>Michelangelo, Improviser</exampledoc>
/// <examplecapture>a creature card and/or a land card from your hand</examplecapture>
[Dependent]
public class CardOfEachKindInZone : Glyph
{
    public override Nib[] Nibs => [Prop(First), "and/or", Prop(Second), "from", Prop(Zone)];

    public SingleCardOfKind First { get; set; }

    public SingleCardOfKind Second { get; set; }

    public PlayersZone Zone { get; set; }
}
