namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Demonic Stench, held whole with what it means.</summary>
/// <exampledoc>Demonic Stench</exampledoc>
[WholeLine]
public class DemonicStenchLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature that blocked this turn gets -1/-1 until end of turn. (then exile this card. you may cast the creature later from exile"];

    // Creatures that blocked this turn get -1/-1 (as "creatures that blocked this turn get …" reads); the adventure's reminder is the card's adventure.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["Blocked"]), "ThisTurn"))]),
                Binding: "#1"),
            -1,
            -1,
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
