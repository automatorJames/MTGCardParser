namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Toggo, Goblin Weaponsmith, held whole with what it means.</summary>
/// <exampledoc>Toggo, Goblin Weaponsmith</exampledoc>
[Fallback]
public class ToggoGoblinWeaponsmithRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["landfall — whenever a land you control enters, create a colorless equipment artifact token named rock with \"equipped creature has '{1}, {t}, sacrifice rock: this creature deals 2 damage to any target'\" and equip {1}"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Landfall",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: YouControl)),
                ["EntersTheBattlefield"]),
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Artifact"],
                    ["Equipment"],
                    ["Colorless"],
                    Name: "rock",
                    Abilities: [
                        new Ir.StaticAbility(
                            new Ir.GrantAbility(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Attached,
                                    new([CardType.Creature], [AttachedBy.Equipped]),
                                    Binding: "#1"),
                                new Ir.ActivatedAbility(
                                    [
                                        new Ir.PayMana(["{1}"]),
                                        new Ir.TapSelf(),
                                        new Ir.ActionCost(new Ir.Sacrifice(You, new Ir.Reference("#granter", "{this}")))],
                                    new Ir.DealDamage(
                                        ThisCard,
                                        [new(2, new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))])))),
                        new Ir.KeywordLine([new("Equip", Cost: new Ir.PayMana(["{1}"]))])]),
                1)));
}
