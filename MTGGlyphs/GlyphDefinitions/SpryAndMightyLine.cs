namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Spry and Mighty, held whole with what it means.</summary>
/// <exampledoc>Spry and Mighty</exampledoc>
[WholeLine]
public class SpryAndMightyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose exactly two creatures you control. you draw x cards and the chosen creatures get +x/+x and gain trample until end of turn, where x is the difference between the chosen creatures' powers"];

    // Choose two creatures you control; draw X cards and give them +X/+X and trample until end of turn where X is the difference between their powers. With fewer than two it does nothing (ruling).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.CountCondition(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                Ir.Comparison.GreaterOrEqual,
                2),
            Steps(
                new Ir.ChooseCards(
                    You,
                    2,
                    new([CardType.Creature], Controller: YouControl),
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))),
                new Ir.LetVariable(
                    Steps(
                        new Ir.Draw(You, new Ir.Variable("X")),
                        new Ir.Pump(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature], [Ir.Provenance.Chosen])),
                            new Ir.Variable("X"),
                            new Ir.Variable("X"),
                            [new("Trample")],
                            Duration: new Ir.UntilPhase(new("EndOfTurn")))),
                    "X",
                    new Ir.Special("PowerDifferenceOfChosen")))));
}
