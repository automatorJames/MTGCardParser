namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bello, Bard of the Brambles, held whole with what it means.</summary>
/// <exampledoc>Bello, Bard of the Brambles</exampledoc>
[WholeLine]
public class BelloBardOfTheBramblesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during your turn, each non-equipment artifact and non-aura enchantment you control with mana value 4 or greater is a 4/4 elemental creature in addition to its other types and has indestructible, haste, and \"whenever this creature deals combat damage to a player, draw a card"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Animate(
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Artifact],
                                    [Not(CreatureType.Equipment)],
                                    YouControl,
                                    [new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.GreaterOrEqual)])),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Enchantment],
                                    [Not(CreatureType.Aura)],
                                    YouControl,
                                    [new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.GreaterOrEqual)]))]),
                    4,
                    4,
                    Subtypes: ["Elemental"],
                    Types: ["Creature"],
                    Keywords: [new("Indestructible"), new("Haste")],
                    InAddition: true),
                new Ir.ItsPhase(new("Turn", Whose: You))),
            new Ir.StaticAbility(
                new Ir.GrantAbility(
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Artifact],
                                    [Not(CreatureType.Equipment)],
                                    YouControl,
                                    [new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.GreaterOrEqual)])),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Enchantment],
                                    [Not(CreatureType.Aura)],
                                    YouControl,
                                    [new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.GreaterOrEqual)]))]),
                    new Ir.TriggeredAbility(new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]), new Ir.Draw(You, 1))),
                new Ir.ItsPhase(new("Turn", Whose: You)))]);
}
