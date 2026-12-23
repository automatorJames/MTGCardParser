namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sphinx Ambassador, held whole with what it means.</summary>
/// <exampledoc>Sphinx Ambassador</exampledoc>
[WholeLine]
public class SphinxAmbassadorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a player, search that player's library for a card, then that player chooses a card name. if you searched for a creature card that doesn't have that name, you may put it onto the battlefield under your control. then that player shuffles"];

    // You find a card in their library; unless they name it, a creature card may be put onto the battlefield under your control.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        new Ir.SearchLibrary(
            Player(Ir.PlayerKind.ThatPlayer),
            "Library",
            [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Zone: new("Library")), 1, Binding: "#5")],
            Placement: Steps(
                new Ir.ChooseEffect(Player(Ir.PlayerKind.ThatPlayer), ["CardName"]),
                new Ir.Conditional(
                    new Ir.IsKind(
                        new Ir.Reference("#5", "it"),
                        [CardType.Creature],
                        Qualified: new(With: [new Ir.OfChosen("WithTheChosenName", true)])),
                    new Ir.Optional(new Ir.ChangeZone(new Ir.Reference("#5", "it"), new("Battlefield"), UnderControlOf: You), You))),
            Ending: new Ir.Shuffle(Player(Ir.PlayerKind.ThatPlayer)),
            By: You));
}
