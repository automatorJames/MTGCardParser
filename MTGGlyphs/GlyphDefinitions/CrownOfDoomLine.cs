namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Crown of Doom, held whole with what it means.</summary>
/// <exampledoc>Crown of Doom</exampledoc>
[WholeLine]
public class CrownOfDoomLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}: target player other than this artifact's owner gains control of it. activate only during your turn"];

    // With two players nobody else than the owner's opponent can be the target; whoever else activates it has it already.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{2}"])],
                new Ir.Conditional(
                    new Ir.CountCondition(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Permanent],
                                Controller: new(You, "Own"),
                                With: [new Ir.Related(Ir.Relation.Is, ThisCard)])),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.GainControl(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"), ThisCard))),
            new Ir.ActivationLimits([new("During", new("Turn", Whose: You))])]);
}
