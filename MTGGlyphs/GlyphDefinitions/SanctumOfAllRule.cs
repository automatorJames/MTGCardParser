namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sanctum of All, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sanctum of All</exampledoc>
[Fallback]
public class SanctumOfAllRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a triggered ability of another shrine you control triggers while you control six or more shrines, that ability triggers an additional time"];

    // AdditionalTriggers static guarded by controlling 6+ Shrines.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.AdditionalTriggers(
            null,
            null,
            new Ir.ObjectSelector(Ir.Quantifier.All, new([new("Shrine", "EnchantmentType")], Controller: YouControl), Other: true)),
        new Ir.CountCondition(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([new("Shrine", "EnchantmentType")], Controller: YouControl)),
            Ir.Comparison.GreaterOrEqual,
            6));
}
