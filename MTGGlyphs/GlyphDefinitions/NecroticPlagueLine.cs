namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Necrotic Plague, held whole with what it means.</summary>
/// <exampledoc>Necrotic Plague</exampledoc>
[WholeLine]
public class NecroticPlagueLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when enchanted creature dies, its controller chooses target creature one of their opponents controls. return this card from its owner's graveyard to the battlefield attached to that creature"];

    // Its controller picks the target, one of their opponent's creatures, and the aura returns on it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
            ["Dies"]),
        Steps(
            new Ir.ChooseEffect(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "enchanted creature")),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [CardType.Creature],
                            Controller: new(
                                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "enchanted creature")),
                                Negated: true)),
                        Binding: "#2")]),
            new Ir.ChangeZone(
                ThisCard,
                new("Battlefield"),
                With: [new Ir.Attach(ThisCard, new Ir.Reference("#2", "that creature", "creature"))])));
}
