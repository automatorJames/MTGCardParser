namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wasp, Shrinking Savior, held whole with what it means.</summary>
/// <exampledoc>Wasp, Shrinking Savior</exampledoc>
[WholeLine]
public class WaspShrinkingSaviorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever wasp attacks, up to one other target creature gets -3/-0 until your next turn. then draw a card for each creature with power less than 0 on the battlefield"];

    // Oko, Lorwyn Liege's -x/-0 until your next turn, then a draw per creature with power below 0.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 1, true, true, "#1"),
                -3,
                0,
                Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true))),
            new Ir.Draw(
                You,
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], With: [new Ir.CharacteristicBound(["Power"], 0, Ir.Comparison.Less)]),
                        Binding: "#2")))));
}
