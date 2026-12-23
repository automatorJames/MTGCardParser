namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Milling, discarding or sacrificing a fraction of something, the rounding left to another sentence: "discards half the cards in their hand", "sacrifices a third of the creatures they control of their choice".</summary>
/// <exampledoc>Pox Plague</exampledoc>
/// <examplecapture>discards half the cards in their hand</examplecapture>
[Dependent]
public class HalvingActionExact : Glyph, IPredicate
{
    public override Nib[] Nibs => [Prop(Action), Prop(Factor), Prop(What)];

    public HalvingAction Action { get; set; }

    public ScaleFactor Factor { get; set; }

    public OneOf<PlayersZone, HalvedObjects> What { get; set; }
}
