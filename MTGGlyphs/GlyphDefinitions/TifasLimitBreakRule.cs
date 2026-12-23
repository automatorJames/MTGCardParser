namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tifa's Limit Break, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tifa's Limit Break</exampledoc>
[Fallback]
public class TifasLimitBreakRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• final heaven — {6}{g} — triple target creature's power and toughness until end of turn"];

    // Doubling's effect with a factor of three.
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.DoubleStats(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
            "PowerAndToughness",
            new Ir.UntilPhase(new("EndOfTurn")),
            3),
        new Ir.PayMana(["{6}", "{g}"]));
}
