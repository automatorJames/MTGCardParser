namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Keeper of the Dead, held whole with what it means.</summary>
/// <exampledoc>Keeper of the Dead</exampledoc>
[WholeLine]
public class KeeperOfTheDeadLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{b}, {t}: choose target opponent who has at least two fewer creature cards in their graveyard than you do as you activate this ability. destroy target nonblack creature that player controls"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{b}"]), new Ir.TapSelf()],
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [PlayerIdentity.Opponent],
                            [TargetPlayerProviso.AsYouActivate],
                            With: [
                                new Ir.Satisfying(
                                    new Ir.CompareCount(
                                        new Ir.CountOf(
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.All,
                                                new(
                                                    [Ir.ObjectKind.Card],
                                                    [CardType.Creature],
                                                    Zone: new("Graveyard", new Ir.Reference(null, "who"))))),
                                        Ir.Comparison.LessOrEqual,
                                        new Ir.Arithmetic(
                                            new Ir.CountOf(
                                                new Ir.ObjectSelector(
                                                    Ir.Quantifier.All,
                                                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)))),
                                            "Minus",
                                            2)))]),
                        Binding: "#1")]),
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], [Not(ManaColor.Black)], new(new Ir.Reference("#1", "that player"))),
                    Binding: "#2"))));
}
