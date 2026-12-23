namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Guff Rewrites History, held whole with what it means.</summary>
/// <exampledoc>Guff Rewrites History</exampledoc>
[WholeLine]
public class GuffRewritesHistoryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each player, choose target nonenchantment, nonland permanent that player controls. those permanents' owners shuffle them into their libraries. each player who controlled one of those permanents exiles cards from the top of their library until they exile a nonland card, then puts the rest on the bottom of their library in a random order. each player may cast the nonland card they exiled without paying its mana cost"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ShuffleInto(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Permanent], [Not(CardType.Enchantment), Not(CardType.Land)], YouControl),
                            Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [CardType.Permanent],
                                [Not(CardType.Enchantment), Not(CardType.Land)],
                                new(Player(Ir.PlayerKind.AnyOpponent))),
                            Binding: "#2")]),
                new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")))),
            new Ir.PlayerDoes(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
                Steps(
                    new Ir.RevealUntil(
                        You,
                        "Exile",
                        new("Library", You),
                        new Ir.PlayerAction(
                            You,
                            "Exile",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Card], [Not(CardType.Land)]),
                                Binding: "#found1"))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                        new("Library", You, "Bottom", "RandomOrder")))),
            new Ir.PlayerDoes(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "its")),
                Steps(
                    new Ir.RevealUntil(
                        You,
                        "Exile",
                        new("Library", You),
                        new Ir.PlayerAction(
                            You,
                            "Exile",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Card], [Not(CardType.Land)]),
                                Binding: "#found2"))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                        new("Library", You, "Bottom", "RandomOrder")))),
            new Ir.PlayerDoes(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#found1", "it"), Free: true), You)),
            new Ir.PlayerDoes(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "its")),
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#found2", "it"), Free: true), You))));
}
