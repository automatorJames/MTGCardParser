namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Volrath's Curse, held whole with what it means.</summary>
/// <exampledoc>Volrath's Curse</exampledoc>
[WholeLine]
public class VolrathsCurseLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature can't attack or block, and its activated abilities can't be activated. that creature's controller may sacrifice a permanent of their choice for that player to ignore this effect until end of turn"];

    // The sacrifice-a-permanent escape is not represented.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                Steps(
                    new Ir.CombatRestriction(
                        new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                        ["Attack", "Block"]),
                    new Ir.CantBeActivated(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Ability],
                                [Ir.AbilityCategory.Activated],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.AbilityOf,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Attached,
                                            new([CardType.Creature], [AttachedBy.Enchanted])))])))),
                new Ir.Not(
                    new Ir.IgnoresThis(
                        new Ir.PlayerSelector(
                            Ir.PlayerKind.ControllerOf,
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])))))),
            new Ir.ActivatedAbility(
                [
                    new Ir.ActionCost(
                        new Ir.Sacrifice(
                            You,
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], Controller: YouControl))))],
                new Ir.IgnoreThisEffect()),
            new Ir.ActivationLimits([new("EnchantedControllerOnly"), new("If", If: new Ir.Not(new Ir.IgnoresThis(You)))])]);
}
