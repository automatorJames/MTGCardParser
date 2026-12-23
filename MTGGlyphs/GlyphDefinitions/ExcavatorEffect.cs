namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Excavator, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Excavator</exampledoc>
[Dependent]
public class ExcavatorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature gains landwalk of each of the land types of the sacrificed land until end of turn"];

    // Landwalk of each land type the land sacrificed for the cost had (Keywords.NamesChosenNow, LandTypesOfTheSacrificedLandwalk).
    public Ir.IrNode Means => new Ir.Pump(
        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2"),
        Keywords: [new("Landwalk", Parameter: "land types of the sacrificed land")],
        Duration: new Ir.UntilPhase(new("EndOfTurn")));
}
