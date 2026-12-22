namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Predator's Rapport, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Predator's Rapport</exampledoc>
[TokenizationOrder(-1)]
public class PredatorsRapportRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you gain life equal to that creature's power plus its toughness"];

    public Ir.IrNode Means => new Ir.GainLife(
        You,
        new Ir.Arithmetic(
            new Ir.CharacteristicOf(new Ir.Reference("#1", "that creature's"), "Power"),
            "Plus",
            new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Toughness")));
}
