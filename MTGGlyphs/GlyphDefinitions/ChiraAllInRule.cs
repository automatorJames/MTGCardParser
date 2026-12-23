namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Chira, All In, held whole with what it means.</summary>
/// <exampledoc>Chira, All In</exampledoc>
[Fallback]
public class ChiraAllInRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you discard one or more cards at random, select one or more targets at random, choose one or more modes at random, flip one or more coins, or roll one or more dice, put a +1/+1 counter on chira and create a tapped treasure token"];

    // One trigger for each kind of chance taken, however many cards, targets, coins or dice.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "TakesAChance"),
        Steps(
            new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
            new Ir.CreateTokens(new Ir.TokenSpec(Tapped: true, Predefined: "Treasure"), 1, Player: You)));
}
