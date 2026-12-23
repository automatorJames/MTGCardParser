namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Enchanter's Bane, held whole with what it means.</summary>
/// <exampledoc>Enchanter's Bane</exampledoc>
[WholeLine]
public class EnchantersBaneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, target enchantment deals damage equal to its mana value to its controller unless that player sacrifices it"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Enchantment]), Binding: "#1")]),
            new Ir.Optional(
                new Ir.Sacrifice(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
                    new Ir.Reference("#1", "it")),
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its"))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
                    "DidNot"),
                new Ir.DealDamage(
                    new Ir.Reference("#1", "it"),
                    [
                        new(
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "ManaValue"),
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")))]))));
}
