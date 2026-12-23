namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Old-Growth Troll, held whole with what it means.</summary>
/// <exampledoc>Old-Growth Troll</exampledoc>
[WholeLine]
public class OldGrowthTrollLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " dies, if it was a creature, return it to the battlefield. it's an aura enchantment with enchant forest you control and \"enchanted forest has '{t}: add {g}{g}' and '{1}, {t}, sacrifice this land: create a tapped 4/4 green troll warrior creature token with trample"];

    // Back as an aura making a Forest tap for {g}{g} or into a troll.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.Conditional(
            new Ir.And(
                [
                    new Ir.IsKind(ThisCard, [CardType.Creature]),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Forest])))]),
            Steps(
                new Ir.ChangeZone(ThisCard, new("Battlefield")),
                new Ir.Animate(ThisCard, Subtypes: ["Aura"], Types: ["Enchantment"]),
                new Ir.LoseAllAbilities(ThisCard),
                new Ir.GrantAbility(
                    ThisCard,
                    new Ir.StaticAbility(
                        new Ir.GrantAbility(
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Land], [AttachedBy.Enchanted])),
                            new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaAmount(["{g}", "{g}"])]))))),
                new Ir.GrantAbility(
                    ThisCard,
                    new Ir.StaticAbility(
                        new Ir.GrantAbility(
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Land], [AttachedBy.Enchanted])),
                            new Ir.ActivatedAbility(
                                [new Ir.PayMana(["{1}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
                                new Ir.CreateTokens(
                                    new Ir.TokenSpec(
                                        ["Creature"],
                                        ["Troll", "Warrior"],
                                        ["Green"],
                                        4,
                                        4,
                                        Keywords: [new("Trample")],
                                        Tapped: true),
                                    1))))),
                new Ir.Attach(
                    ThisCard,
                    new Ir.ObjectSelector(Ir.Quantifier.Count, new([LandType.Forest], Controller: YouControl), 1)))));
}
