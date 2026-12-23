namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Orzhov Advokist, held whole with what it means.</summary>
/// <exampledoc>Orzhov Advokist</exampledoc>
[WholeLine]
public class OrzhovAdvokistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, each player may put two +1/+1 counters on a creature they control. if a player does, creatures that player controls can't attack you or planeswalkers you control until your next turn"];

    // Your own creatures don't attack you.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Optional(
                new Ir.PutCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                    new("+1/+1", 2)),
                You),
            new Ir.Optional(
                new Ir.PutCounters(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))),
                        Binding: "#2"),
                    new("+1/+1", 2)),
                Player(Ir.PlayerKind.EachOpponent)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.EachOpponent), "Did"),
                new Ir.CombatRestriction(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
                    ["Attack"],
                    Recipient: "YouOrYourPlaneswalkers",
                    Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true))))));
}
