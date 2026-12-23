namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Amplifire, held whole with what it means.</summary>
/// <exampledoc>Amplifire</exampledoc>
[WholeLine]
public class AmplifireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, reveal cards from the top of your library until you reveal a creature card. until your next turn, this creature's base power becomes twice that card's power and its base toughness becomes twice that card's toughness. put the revealed cards on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.RevealUntil(
                You,
                "Reveal",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Reveal",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature]), Binding: "#1"))),
            new Ir.Pump(
                ThisCard,
                BaseStats: new(
                    new Ir.Product(new Ir.CharacteristicOf(new Ir.Reference("#1", "that card"), "Power"), 2),
                    new Ir.Product(new Ir.CharacteristicOf(new Ir.Reference("#1", "that card"), "Toughness"), 2)),
                Duration: new Ir.UntilPhase(new("YourNextTurn"))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [ThisWayAction.Revealed])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
