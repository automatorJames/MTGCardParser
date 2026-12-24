namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Aura Barbs, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Aura Barbs</exampledoc>
[Fallback]
public class AuraBarbsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each enchantment deals 2 damage to its controller, then each aura attached to a creature deals 2 damage to the creature it's attached to"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Enchantment])),
                [new(2, new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")))]),
            new Ir.DealDamage(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new(
                        [CreatureType.Aura],
                        With: [
                            new Ir.Related(
                                Ir.Relation.AttachedTo,
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])))]),
                    Binding: "#2"),
                [new(2, new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature])))])));
}
