namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player with so many cards in hand or poison counters: "with four or more cards in hand".</summary>
/// <exampledoc>Wolfcaller's Howl</exampledoc>
/// <examplecapture>with four or more cards in hand</examplecapture>
[Dependent]
public class HoldingAtLeast : Glyph
{
    public override Nib[] Nibs => [Alt("with", "who has", "who have"), Prop(Count), Prop(What)];

    public AtLeastCount Count { get; set; }

    public HeldByPlayer What { get; set; }
}
