namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Simic Manipulator, held whole with what it means.</summary>
/// <exampledoc>Simic Manipulator</exampledoc>
[WholeLine]
public class SimicManipulatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, remove one or more +1/+1 counters from this creature: gain control of target creature with power less than or equal to the number of +1/+1 counters removed this way"];

    public override Joiner Joiner => Joiner.None;

    // The number to remove is announced before the target is chosen, as an X is that can't be 0.
    public Ir.IrNode Means => new Ir.AbilityGroup([
        new Ir.ActivatedAbility(
            [new Ir.TapSelf(), new Ir.ActionCost(new Ir.RemoveCounters(ThisCard, new("+1/+1", new Ir.Variable("X"))))],
            new Ir.GainControl(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [CardType.Creature],
                        With: [new Ir.CharacteristicBound(["Power"], new Ir.Variable("X"), Ir.Comparison.LessOrEqual)]),
                    Binding: "#1"))),
        new Ir.ActivationLimits([new("XCantBeZero")])]);
}
