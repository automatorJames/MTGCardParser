namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mishra, Claimed by Gix, held whole with what it means.</summary>
/// <exampledoc>Mishra, Claimed by Gix // Mishra, Lost to Phyrexia</exampledoc>
[WholeLine]
public class MishraClaimedByGixLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack, each opponent loses x life and you gain x life, where x is the number of attacking creatures. if mishra, claimed by gix and a creature named phyrexian dragon engine are attacking, and you both own and control them, exile them, then meld them into mishra, lost to phyrexia. it enters tapped and attacking"];

    // Drain, then meld with an attacking Phyrexian Dragon Engine, the melded one tapped and attacking.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "Attacks"),
        Steps(
            new Ir.LetVariable(
                Steps(
                    new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), new Ir.Variable("X")),
                    new Ir.GainLife(You, new Ir.Variable("X"))),
                "X",
                new Ir.CountOf(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CombatState.Attacking]), Binding: "#1"))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.Controls(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    Qualifiers: [CombatState.Attacking],
                                    Controller: new(You, "BothOwnAndControl"),
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard)]))),
                        new Ir.Controls(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [CardType.Creature],
                                    [CombatState.Attacking],
                                    new(You, "BothOwnAndControl"),
                                    [new Ir.Named("phyrexian dragon engine")])))]),
                new Ir.Meld(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            [CombatState.Attacking],
                            new(You, "BothOwnAndControl"),
                            [new Ir.Named("phyrexian dragon engine")])),
                    "mishra, lost to phyrexia",
                    ["TappedAndAttacking"]))));
}
