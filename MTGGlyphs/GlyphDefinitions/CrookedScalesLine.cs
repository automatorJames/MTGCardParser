namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Crooked Scales, held whole with what it means.</summary>
/// <exampledoc>Crooked Scales</exampledoc>
[WholeLine]
public class CrookedScalesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}, {t}: flip a coin. if you win the flip, destroy target creature an opponent controls. if you lose the flip, destroy target creature you control unless you pay {3} and repeat this process"];

    // Both targets are chosen as the ability is activated.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{4}"]), new Ir.TapSelf()],
        Steps(
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "WonFlip"),
                new Ir.Destroy(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#1"))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "LostFlip"),
                Steps(
                    new Ir.UnlessPaid(
                        new Ir.Destroy(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([CardType.Creature], Controller: YouControl),
                                Binding: "#2")),
                        new(new Ir.PayMana(["{3}"]), You)),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.Repeat())))));
}
