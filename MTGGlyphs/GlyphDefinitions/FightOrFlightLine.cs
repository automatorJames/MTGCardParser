namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fight or Flight, held whole with what it means.</summary>
/// <exampledoc>Fight or Flight</exampledoc>
[WholeLine]
public class FightOrFlightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on each opponent's turn, separate all creatures that player controls into two piles. only creatures in the pile of their choice can attack this turn"];

    // The player picks the pile that can't attack rather than the one that can.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", Player(Ir.PlayerKind.EachOpponent))),
        Steps(
            new Ir.SeparateIntoPiles(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.ThatPlayer)))),
                2,
                By: You),
            new Ir.CombatRestriction(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer))]),
                    1),
                ["Attack"],
                Duration: new Ir.ThisTurn())));
}
