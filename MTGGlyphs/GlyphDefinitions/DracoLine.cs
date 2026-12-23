namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Draco, held whole with what it means.</summary>
/// <exampledoc>Draco</exampledoc>
[WholeLine]
public class DracoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["domain — at the beginning of your upkeep, sacrifice this creature unless you pay {10}. this cost is reduced by {2} for each basic land type among lands you control"];

    // {10} less {2} per basic land type among lands you control, as {1} paid that many times.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Domain",
        new Ir.TriggeredAbility(
            new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
            new Ir.UnlessPaid(
                new Ir.Sacrifice(You, ThisCard),
                new(
                    new Ir.PayMana(["{1}"]),
                    PerEach: new Ir.Arithmetic(
                        10,
                        "Minus",
                        new Ir.Product(
                            2,
                            new Ir.DistinctCount(
                                "BasicLandType",
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))))))));
}
