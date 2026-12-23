namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hall of Gemstone, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hall of Gemstone</exampledoc>
[Fallback]
public class HallOfGemstoneRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, lands tapped for mana produce mana of the chosen color instead of any other color"];

    // The upkeep player's color is chosen, then for the turn colored mana from lands tapped for mana becomes that color; colorless mana stays.
    public Ir.IrNode Means => new Ir.Lasting(
        new Ir.ManaProductionChange(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land]), Binding: "#2"),
            Instead: "TheChosenColor",
            Of: "Color"),
        new Ir.UntilPhase(new("EndOfTurn")));
}
