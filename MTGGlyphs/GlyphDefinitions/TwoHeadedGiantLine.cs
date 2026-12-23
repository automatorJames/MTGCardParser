namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Two-Headed Giant, held whole with what it means.</summary>
/// <exampledoc>Two-Headed Giant</exampledoc>
[WholeLine]
public class TwoHeadedGiantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, flip two coins. if both coins come up heads, this creature gains double strike until end of turn. if both coins come up tails, this creature gains menace until end of turn"];

    // Two coins flipped at once; the heads counted, two for double strike, none for menace.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.FlipCoin(You, Count: 2),
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.Special("ThatMany"), Ir.Comparison.Equal, 2),
                new Ir.Pump(ThisCard, Keywords: [new("DoubleStrike")], Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                new Ir.Conditional(
                    new Ir.CompareCount(new Ir.Special("ThatMany"), Ir.Comparison.Equal, 0),
                    new Ir.Pump(ThisCard, Keywords: [new("Menace")], Duration: new Ir.UntilPhase(new("EndOfTurn")))))));
}
