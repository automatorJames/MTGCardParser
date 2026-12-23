namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Botanical Brawler, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Botanical Brawler</exampledoc>
/// <examplecapture>if it's the first time +1/+1 counters have been put on that permanent this turn, put a +1/+1 counter on this creature</examplecapture>
[Dependent]
public class BotanicalBrawlerEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if it's the first time +1/+1 counters have been put on that permanent this turn, put a +1/+1 counter on this creature"];

    // A +1/+1 counter on this creature if this is the first time this turn +1/+1 counters were put on that permanent.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.CompareCount(new Ir.Special("TimesPlusOneCountersPutOnItThisTurn"), Ir.Comparison.Equal, 1),
        new Ir.PutCounters(ThisCard, new("+1/+1", 1)));
}
