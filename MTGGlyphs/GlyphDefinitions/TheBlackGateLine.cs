namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Black Gate, held whole with what it means.</summary>
/// <exampledoc>The Black Gate</exampledoc>
[WholeLine]
public class TheBlackGateLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{b}, {t}: choose a player with the most life or tied for most life. target creature can't be blocked by creatures that player controls this turn"];

    // Of two players, the one with more life, or the chooser's pick.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}", "{b}"]), new Ir.TapSelf()],
        Steps(
            new Ir.ChooseEffect(You, From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")]),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.LifeTotal(Player(Ir.PlayerKind.AnyOpponent)),
                    Ir.Comparison.Greater,
                    new Ir.LifeTotal(You)),
                new Ir.CombatRestriction(
                    new Ir.Reference("#1", "target creature"),
                    ["BeBlocked"],
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent)))),
                    Duration: new Ir.ThisTurn()),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.LifeTotal(Player(Ir.PlayerKind.AnyOpponent)),
                        Ir.Comparison.Equal,
                        new Ir.LifeTotal(You)),
                    new Ir.ChoiceOf(
                        [
                            new Ir.CombatRestriction(
                                new Ir.Reference("#1", "target creature"),
                                ["BeBlocked"],
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent)))),
                                Duration: new Ir.ThisTurn()),
                            new Ir.CombatRestriction(
                                new Ir.Reference("#1", "target creature"),
                                ["BeBlocked"],
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                                Duration: new Ir.ThisTurn())],
                        Chooser: You),
                    new Ir.CombatRestriction(
                        new Ir.Reference("#1", "target creature"),
                        ["BeBlocked"],
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        Duration: new Ir.ThisTurn())))));
}
