namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Remove Enchantments, held whole with what it means.</summary>
/// <exampledoc>Remove Enchantments</exampledoc>
[WholeLine]
public class RemoveEnchantmentsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return to your hand all enchantments you both own and control, all auras you own attached to permanents you control, and all auras you own attached to attacking creatures your opponents control. then destroy all other enchantments you control, all other auras attached to permanents you control, and all other auras attached to attacking creatures your opponents control"];

    // Its side's enchantments back to hand if owned, destroyed otherwise.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChangeZone(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Enchantment], Controller: new(You, "BothOwnAndControl"))),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [new("Aura", "EnchantmentType")],
                                Controller: new(You, "Own"),
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.AttachedTo,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new([CardType.Permanent], Controller: YouControl)))])),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [new("Aura", "EnchantmentType")],
                                Controller: new(You, "Own"),
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.AttachedTo,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new(
                                                [CardType.Creature],
                                                [CombatState.Attacking],
                                                new(Player(Ir.PlayerKind.AnyOpponent)))))]))]),
                new("Hand", You)),
            new Ir.Destroy(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Enchantment], Controller: YouControl)),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [new("Aura", "EnchantmentType")],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.AttachedTo,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new([CardType.Permanent], Controller: YouControl)))])),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [new("Aura", "EnchantmentType")],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.AttachedTo,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new(
                                                [CardType.Creature],
                                                [CombatState.Attacking],
                                                new(Player(Ir.PlayerKind.AnyOpponent)))))]))]))));
}
