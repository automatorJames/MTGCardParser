namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Takklemaggot, held whole with what it means.</summary>
/// <exampledoc>Takklemaggot</exampledoc>
[WholeLine]
public class TakklemaggotLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when enchanted creature dies, that creature's controller chooses a creature that this card could enchant. if the player does, return this card to the battlefield under your control attached to that creature. if they don't, return this card to the battlefield under your control as a non-aura enchantment. it loses \"enchant creature\" and gains \"at the beginning of that player's upkeep, this enchantment deals 1 damage to that player"];

    // When the enchanted creature dies, its controller picks a creature for it to return attached to; with none, it returns as a non-Aura enchantment pinging that player each upkeep.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
            ["Dies"]),
        Steps(
            new Ir.ChooseEffect(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature", "creature")),
                [],
                [new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.Related(Ir.Relation.CouldEnchant, ThisCard)]), Binding: "#2")]),
            new Ir.Conditional(
                new Ir.IsInZone(new Ir.Reference("#2", "that creature", "creature"), new("Battlefield")),
                new Ir.ChangeZone(
                    ThisCard,
                    new("Battlefield"),
                    UnderControlOf: You,
                    With: [new Ir.Attach(ThisCard, new Ir.Reference("#2", "that creature", "creature"))]),
                new Ir.ChangeZone(
                    ThisCard,
                    new("Battlefield"),
                    UnderControlOf: You,
                    States: ["NonAura"],
                    With: [
                        new Ir.GrantAbility(
                            ThisCard,
                            new Ir.TriggeredAbility(
                                new Ir.PhaseEvent(
                                    new(
                                        "Upkeep",
                                        "Beginning",
                                        new Ir.PlayerSelector(
                                            Ir.PlayerKind.ControllerOf,
                                            new Ir.Reference("#1", "that creature", "creature")))),
                                new Ir.DealDamage(
                                    ThisCard,
                                    [
                                        new(
                                            1,
                                            new Ir.PlayerSelector(
                                                Ir.PlayerKind.ControllerOf,
                                                new Ir.Reference("#1", "that creature", "creature")))])))]))));
}
