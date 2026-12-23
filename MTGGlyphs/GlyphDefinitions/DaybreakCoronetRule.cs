namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Daybreak Coronet, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Daybreak Coronet</exampledoc>
[Fallback]
public class DaybreakCoronetRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchant creature with another aura attached to it"];

    // Enchant creature with another aura attached to it: the host of an aura other than this one (checked as a state-based action too).
    public Ir.IrNode Means => new Ir.EnchantAbility(
        new Ir.ObjectSelector(
            Ir.Quantifier.Any,
            new(
                [CardType.Creature],
                With: [
                    new Ir.Related(
                        Ir.Relation.HostOf,
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Aura]), Other: true))])));
}
