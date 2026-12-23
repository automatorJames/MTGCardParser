namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rainbow Knights, held whole with what it means.</summary>
/// <exampledoc>Rainbow Knights</exampledoc>
[Fallback]
public class RainbowKnightsThirdRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{w}{w}: +0/+0, +1/+0 or +2/+0 until end of turn chosen at random"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{w}", "{w}"])],
        new Ir.LetVariable(
            new Ir.Pump(ThisCard, new Ir.Variable("X"), 0, Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            "X",
            new Ir.RandomNumber(0, 2)));
}
