namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Plargg and Nassari, held whole with what it means.</summary>
/// <exampledoc>Plargg and Nassari</exampledoc>
[WholeLine]
public class PlarggAndNassariLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, each player exiles cards from the top of their library until they exile a nonland card. an opponent chooses a nonland card exiled this way. you may cast up to two spells from among the other cards exiled this way without paying their mana costs"];

    // Etali's exile-until; an opponent picks one nonland card found; you may cast up to two of the others free.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.RevealUntil(
                Player(Ir.PlayerKind.EachPlayer),
                "Exile",
                new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                new Ir.PlayerAction(
                    new Ir.Reference(null, "they"),
                    "Exile",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)])))),
            new Ir.ChooseCards(
                Player(Ir.PlayerKind.EachOpponent),
                1,
                new([Ir.ObjectKind.Card], [Not(CardType.Land)]),
                new Ir.Reference(null, "them")),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Spell], [new("Rest", Vocabulary: "LeftoverCards")]),
                        2,
                        true),
                    Free: true),
                You)));
}
