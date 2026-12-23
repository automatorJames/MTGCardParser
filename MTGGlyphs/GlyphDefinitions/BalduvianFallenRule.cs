namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Balduvian Fallen, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Balduvian Fallen</exampledoc>
[Fallback]
public class BalduvianFallenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature's cumulative upkeep is paid, it gets +1/+0 until end of turn for each {b} or {r} spent this way"];

    // Cumulative upkeep paid; 'spent this way' is AmountOfManaSpent For Reference 'this way', read from the payment's CumulativeUpkeepPaid event.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["CumulativeUpkeepPaid"]),
        new Ir.Pump(
            ThisCard,
            1,
            0,
            Duration: new Ir.UntilPhase(new("EndOfTurn")),
            PerEach: new Ir.Arithmetic(
                new Ir.AmountOfManaSpent(new Ir.Reference(null, "this way"), "Black"),
                "Plus",
                new Ir.AmountOfManaSpent(new Ir.Reference(null, "this way"), "Red"))));
}
