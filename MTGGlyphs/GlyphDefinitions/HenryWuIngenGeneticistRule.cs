namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Henry Wu, InGen Geneticist, held whole with what it means.</summary>
/// <exampledoc>Henry Wu, InGen Geneticist</exampledoc>
[Fallback]
public class HenryWuIngenGeneticistRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if the exploited creature had power 3 or greater, create a treasure token"];

    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.CompareCount(
            new Ir.CharacteristicOf(new Ir.Reference("#1", "the exploited creature"), "Power"),
            Ir.Comparison.GreaterOrEqual,
            3),
        new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1));
}
