namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Winter's Chill, held whole with what it means.</summary>
/// <exampledoc>Winter's Chill</exampledoc>
[WholeLine]
public class WintersChillLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose x target attacking creatures. for each of those creatures, its controller may pay {1} or {2}. if that player doesn't, destroy that creature at end of combat. if that player pays only {1}, prevent all combat damage that would be dealt to and dealt by that creature this combat"];

    // Each target's controller pays {2} (nothing), {1} (its combat damage prevented) or neither (destroyed at end of combat).
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], [CombatState.Attacking]),
                        new Ir.Variable("X"),
                        Binding: "#1")]),
            new Ir.ForEachOf(
                Steps(
                    new Ir.Optional(
                        new Ir.PayCost(
                            new Ir.PayMana(["{2}"]),
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "that creature", "creature"))),
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "that creature", "creature"))),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "that creature", "creature")),
                            "DidNot"),
                        Steps(
                            new Ir.Optional(
                                new Ir.PayCost(
                                    new Ir.PayMana(["{1}"]),
                                    new Ir.PlayerSelector(
                                        Ir.PlayerKind.ControllerOf,
                                        new Ir.Reference("#2", "that creature", "creature"))),
                                new Ir.PlayerSelector(
                                    Ir.PlayerKind.ControllerOf,
                                    new Ir.Reference("#2", "that creature", "creature"))),
                            new Ir.Conditional(
                                new Ir.OutcomeCondition(
                                    new Ir.PlayerSelector(
                                        Ir.PlayerKind.ControllerOf,
                                        new Ir.Reference("#2", "that creature", "creature")),
                                    "Did"),
                                new Ir.PreventDamage(
                                    new Ir.Special("All"),
                                    "Combat",
                                    new Ir.Reference("#2", "that creature", "creature"),
                                    Duration: new Ir.ThisTurn(),
                                    ToAndBy: true),
                                new Ir.Delayed(
                                    new Ir.PhaseEvent(new("EndOfCombatStep", "End")),
                                    new Ir.Destroy(new Ir.Reference("#2", "that creature", "creature"))))))),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those creatures"))]),
                        Binding: "#2")))));
}
