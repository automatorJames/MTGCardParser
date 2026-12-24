namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Reweave, held whole with what it means.</summary>
/// <exampledoc>Reweave</exampledoc>
[WholeLine]
public class ReweaveLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target permanent's controller sacrifices it. if the player does, they reveal cards from the top of their library until they reveal a permanent card that shares a card type with the sacrificed permanent, put that card onto the battlefield, then shuffle"];

    // If sacrificed, the player who sacrificed it reveals until a permanent card sharing a card type with it, puts that onto the battlefield, then shuffles.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Sacrifice(
                new Ir.PlayerSelector(
                    Ir.PlayerKind.ControllerOf,
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent]), Binding: "#1")),
                new Ir.Reference("#1", "it", "permanent")),
            new Ir.Conditional(
                new Ir.OutcomeCondition(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "the sacrificed permanent", "permanent")),
                    "Did"),
                Steps(
                    new Ir.RevealUntil(
                        new Ir.PlayerSelector(
                            Ir.PlayerKind.ControllerOf,
                            new Ir.Reference("#1", "the sacrificed permanent", "permanent")),
                        "Reveal",
                        new(
                            "Library",
                            new Ir.PlayerSelector(
                                Ir.PlayerKind.ControllerOf,
                                new Ir.Reference("#1", "the sacrificed permanent", "permanent"))),
                        new Ir.PlayerAction(
                            new Ir.PlayerSelector(
                                Ir.PlayerKind.ControllerOf,
                                new Ir.Reference("#1", "the sacrificed permanent", "permanent")),
                            "Reveal",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [CardType.Permanent],
                                    With: [
                                        new Ir.SharesCharacteristic(
                                            "CardType",
                                            new Ir.Reference("#1", "the sacrificed permanent", "permanent"))])))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Permanent],
                                With: [
                                    new Ir.SharesCharacteristic(
                                        "CardType",
                                        new Ir.Reference("#1", "the sacrificed permanent", "permanent"))])),
                        new("Battlefield"),
                        UnderControlOf: new Ir.PlayerSelector(
                            Ir.PlayerKind.ControllerOf,
                            new Ir.Reference("#1", "the sacrificed permanent", "permanent"))),
                    new Ir.Shuffle(
                        new Ir.PlayerSelector(
                            Ir.PlayerKind.ControllerOf,
                            new Ir.Reference("#1", "the sacrificed permanent", "permanent")))))));
}
