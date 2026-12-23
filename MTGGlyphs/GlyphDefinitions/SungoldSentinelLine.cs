namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sungold Sentinel, held whole with what it means.</summary>
/// <exampledoc>Sungold Sentinel</exampledoc>
[WholeLine]
public class SungoldSentinelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["coven — {1}{w}: choose a color. this creature gains hexproof from that color until end of turn and can't be blocked by creatures of that color this turn. activate only if you control three or more creatures with different powers"];

    // "Creatures of that color": the color chosen as the ability resolved.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.LabeledAbility(
                "Coven",
                new Ir.ActivatedAbility(
                    [new Ir.PayMana(["{1}", "{w}"])],
                    Steps(
                        new Ir.ChooseEffect(You, ["Color"]),
                        new Ir.Pump(
                            ThisCard,
                            Keywords: [new("Hexproof", Parameter: "that color")],
                            Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                        new Ir.CombatRestriction(
                            ThisCard,
                            ["BeBlocked"],
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], With: [new Ir.OfChosen("OfTheChosenColor")])),
                            Duration: new Ir.ThisTurn())))),
            new Ir.ActivationLimits(
                [
                    new(
                        "If",
                        If: new Ir.Controls(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([CardType.Creature], With: [new Ir.Distinct("Power")]),
                                new Ir.Bound(3, Ir.Comparison.GreaterOrEqual),
                                Binding: "#2")))])]);
}
