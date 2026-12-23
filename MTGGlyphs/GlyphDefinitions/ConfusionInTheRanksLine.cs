namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Confusion in the Ranks, held whole with what it means.</summary>
/// <exampledoc>Confusion in the Ranks</exampledoc>
[WholeLine]
public class ConfusionInTheRanksLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an artifact, creature, or enchantment enters, its controller chooses target permanent another player controls that shares a card type with it. exchange control of those permanents"];

    // The entering permanent's controller chooses the target (another player's permanent sharing a card type with it); the two are exchanged. The second sentence is folded in.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Artifact, CardType.Creature, CardType.Enchantment]),
                Binding: "#1"),
            ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChooseEffect(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its", "permanent")),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [CardType.Permanent],
                            Controller: new(
                                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its", "permanent")),
                                Negated: true),
                            With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#1", "it", "permanent"))]),
                        Binding: "#2")]),
            new Ir.ExchangeControl([new Ir.Reference("#1", "it", "permanent"), new Ir.Reference("#2", "those permanents")])));
}
