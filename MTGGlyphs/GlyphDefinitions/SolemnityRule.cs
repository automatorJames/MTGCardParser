namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Solemnity, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Solemnity</exampledoc>
[Fallback]
public class SolemnityRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counters can't be put on artifacts, creatures, enchantments, or lands"];

    // Melira's Keepers' rule, of every artifact, creature, enchantment and land.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantHaveCounters(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Artifact, CardType.Creature, CardType.Enchantment, CardType.Land]))));
}
