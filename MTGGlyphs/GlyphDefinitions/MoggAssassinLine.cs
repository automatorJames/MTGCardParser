namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mogg Assassin, held whole with what it means.</summary>
/// <exampledoc>Mogg Assassin</exampledoc>
[WholeLine]
public class MoggAssassinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: you choose target creature an opponent controls, and that opponent chooses target creature. flip a coin. if you win the flip, destroy the creature you chose. if you lose the flip, destroy the creature your opponent chose"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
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
                new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.AnyOpponent))]), Binding: "#2")))));
}
