namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lost in Thought, held whole with what it means.</summary>
/// <exampledoc>Lost in Thought</exampledoc>
[WholeLine]
public class LostInThoughtLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature can't attack or block, and its activated abilities can't be activated. its controller may exile three cards from their graveyard for that player to ignore this effect until end of turn"];

    // The exile-three-cards escape is not represented.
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
                        new Ir.Exile(
                            new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)), 3)))],
                new Ir.IgnoreThisEffect()),
            new Ir.ActivationLimits([new("EnchantedControllerOnly"), new("If", If: new Ir.Not(new Ir.IgnoresThis(You)))])]);
}
