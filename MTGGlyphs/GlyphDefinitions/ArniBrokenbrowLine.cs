namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Arni Brokenbrow, held whole with what it means.</summary>
/// <exampledoc>Arni Brokenbrow</exampledoc>
[WholeLine]
public class ArniBrokenbrowLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["boast — {1}: you may have arni's base power become 1 plus the greatest power among other creatures you control until end of turn. (activate only if this creature attacked this turn and only once each turn"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Boast",
        new Ir.ActivatedAbility(
            [new Ir.PayMana(["{1}"])],
            new Ir.Optional(
                new Ir.Lasting(
                    new Ir.SetStats(
                        ThisCard,
                        "Power",
                        new Ir.Arithmetic(
                            1,
                            "Plus",
                            new Ir.Extreme(
                                "Power",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Creature], Controller: YouControl),
                                    Other: true),
                                Other: true))),
                    new Ir.UntilPhase(new("EndOfTurn"))),
                You)));
}
