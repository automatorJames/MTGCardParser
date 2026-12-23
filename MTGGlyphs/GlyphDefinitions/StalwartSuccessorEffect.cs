namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Stalwart Successor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Stalwart Successor</exampledoc>
/// <examplecapture>if it's the first time counters have been put on that creature this turn, put a +1/+1 counter on that creature</examplecapture>
[Dependent]
public class StalwartSuccessorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if it's the first time counters have been put on that creature this turn, put a +1/+1 counter on that creature"];

    // Puts a +1/+1 counter on the creature if this is the first time this turn counters were put on it.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.CompareCount(new Ir.Special("TimesCountersPutOnItThisTurn"), Ir.Comparison.Equal, 1),
        new Ir.PutCounters(new Ir.Reference("#1", "that creature", "creature"), new("+1/+1", 1)));
}
