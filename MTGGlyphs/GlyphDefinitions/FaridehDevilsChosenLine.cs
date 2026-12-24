namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Farideh, Devil's Chosen, held whole with what it means.</summary>
/// <exampledoc>Farideh, Devil's Chosen</exampledoc>
[WholeLine]
public class FaridehDevilsChosenLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["dark one's own luck — whenever you roll one or more dice, farideh gains flying and menace until end of turn. if any of those results was 10 or higher, draw a card"];

    // Whenever you roll one or more dice, gains flying and menace until end of turn; if any of the dice showed 10 or more, draw a card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "RollsOneOrMoreDice"),
        Steps(
            new Ir.Pump(ThisCard, Keywords: [new("Flying"), new("Menace")], Duration: new Ir.ThisTurn()),
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.Special("RollsOfTenOrMore"), Ir.Comparison.GreaterOrEqual, 1),
                new Ir.Draw(You, 1))));
}
