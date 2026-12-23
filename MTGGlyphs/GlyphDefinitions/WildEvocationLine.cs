namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wild Evocation, held whole with what it means.</summary>
/// <exampledoc>Wild Evocation</exampledoc>
[WholeLine]
public class WildEvocationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each player's upkeep, that player reveals a card at random from their hand. if it's a land card, the player puts it onto the battlefield. otherwise, the player casts it without paying its mana cost if able"];

    // The player puts the land onto the battlefield under their own control (PlayerDoes); otherwise they cast it free if able (PlayerDoes of a free PlayCard is a cast they must make).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.EachPlayer, Binding: "#1"))),
        Steps(
            new Ir.Reveal(
                new Ir.Reference("#1", "that player", "player"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(Qualifiers: [Ir.Manner.AtRandom], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))),
                    1)),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), [CardType.Land]),
                new Ir.PlayerDoes(
                    new Ir.Reference("#1", "that player", "player"),
                    new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Battlefield"))),
                new Ir.PlayerDoes(
                    new Ir.Reference("#1", "that player", "player"),
                    new Ir.PlayCard(
                        new Ir.Reference("#1", "that player", "player"),
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                        Free: true)))));
}
