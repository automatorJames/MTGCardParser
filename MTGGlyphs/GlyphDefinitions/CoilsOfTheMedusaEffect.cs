namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Coils of the Medusa, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Coils of the Medusa</exampledoc>
[Dependent]
public class CoilsOfTheMedusaEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy all non-wall creatures blocking enchanted creature"];

    public Ir.IrNode Means => new Ir.Destroy(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [CardType.Creature],
                [Not(CreatureType.Wall)],
                With: [
                    new Ir.InCombatWith(
                        new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                        "Blocking")])));
}
