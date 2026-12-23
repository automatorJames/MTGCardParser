namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Scriv, the Obligator, held whole with what it means.</summary>
/// <exampledoc>Scriv, the Obligator</exampledoc>
[WholeLine]
public class ScrivTheObligatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever scriv enters or attacks, create a white aura enchantment token named contract attached to target creature an opponent controls. the token has enchant creature and \"whenever enchanted creature attacks, it gets +2/+0 until end of turn if it's attacking one of your opponents. otherwise, its controller loses 2 life"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent([new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]), new Ir.ObjectEvent(ThisCard, ["Attacks"])]),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Enchantment"],
                ["Aura"],
                ["White"],
                Name: "Contract",
                Abilities: [
                    new Ir.EnchantAbility(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]))),
                    new Ir.TriggeredAbility(
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                            ["Attacks"]),
                        new Ir.Conditional(
                            new Ir.IsKind(
                                new Ir.Reference(null, "it"),
                                [CardType.Creature],
                                Qualified: new(
                                    [CardType.Creature],
                                    With: [new Ir.InCombatWith(Player(Ir.PlayerKind.YourOpponents), "Attacking")])),
                            new Ir.Pump(new Ir.Reference(null, "it"), 2, 0, Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                            new Ir.LoseLife(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")), 2)))],
                AttachedTo: new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#1")),
            1));
}
