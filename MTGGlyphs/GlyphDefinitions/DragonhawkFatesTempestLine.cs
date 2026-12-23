namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dragonhawk, Fate's Tempest, held whole with what it means.</summary>
/// <exampledoc>Dragonhawk, Fate's Tempest</exampledoc>
[WholeLine]
public class DragonhawkFatesTempestLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever dragonhawk enters or attacks, exile the top x cards of your library, where x is the number of creatures you control with power 4 or greater. you may play those cards until your next end step. at the beginning of your next end step, dragonhawk deals 2 damage to each opponent for each of those cards that are still exiled"];

    // Exile and play cards until your next end step; then 2 damage to the opponent per card still exiled.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield", "Attacks"]),
        Steps(
            new Ir.LetVariable(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        new Ir.Variable("X"),
                        Binding: "#3")),
                "X",
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            Controller: YouControl,
                            With: [new Ir.CharacteristicBound(["Power"], 4, Ir.Comparison.GreaterOrEqual)]),
                        Binding: "#2"))),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                    Duration: new Ir.UntilPhase(new("EndStep", Whose: You, Next: true))),
                You),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", You, true)),
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            new Ir.Product(
                                2,
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Card],
                                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#3", "those cards"))],
                                            Zone: new("Exile"))))),
                            Player(Ir.PlayerKind.EachOpponent))]))));
}
