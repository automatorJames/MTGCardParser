namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fiery Gambit, held whole with what it means.</summary>
/// <exampledoc>Fiery Gambit</exampledoc>
[WholeLine]
public class FieryGambitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["flip a coin until you lose a flip or choose to stop flipping. if you lose a flip, ", Nib.This, " has no effect. if you win one or more flips, ", Nib.This, " deals 3 damage to target creature. if you win two or more flips, ", Nib.This, " deals 6 damage to each opponent. if you win three or more flips, draw nine cards and untap all lands you control"];

    // Flip until a loss or the flipper stops (FlipCoin UntilLost, Count AsManyTimesAsChosen); a lost flip ends it with no effect; the flips won (FlipsWon) gate the three tiers.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.FlipCoin(You, UntilLost: true, Count: new Ir.Special("AsManyTimesAsChosen")),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "WonFlip"),
                Steps(
                    new Ir.DealDamage(
                        ThisCard,
                        [new(3, new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"))]),
                    new Ir.Conditional(
                        new Ir.CompareCount(new Ir.Special("FlipsWon"), Ir.Comparison.GreaterOrEqual, 2),
                        Steps(
                            new Ir.DealDamage(ThisCard, [new(6, Player(Ir.PlayerKind.EachOpponent))]),
                            new Ir.Conditional(
                                new Ir.CompareCount(new Ir.Special("FlipsWon"), Ir.Comparison.GreaterOrEqual, 3),
                                Steps(
                                    new Ir.Draw(You, 9),
                                    new Ir.Untap(
                                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))))))))));
}
