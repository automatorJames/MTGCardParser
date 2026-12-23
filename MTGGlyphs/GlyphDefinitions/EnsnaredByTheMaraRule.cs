namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ensnared by the Mara, held whole with what it means.</summary>
/// <exampledoc>Ensnared by the Mara</exampledoc>
[Fallback]
public class EnsnaredByTheMaraRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent faces a villainous choice — they exile cards from the top of their library until they exile a nonland card, then you may cast that card without paying its mana cost, or that player exiles the top four cards of their library and ", Nib.This, " deals damage equal to the total mana value of those exiled cards to that player"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChoiceOf(
            [
                Steps(
                    new Ir.RevealUntil(
                        Player(Ir.PlayerKind.EachOpponent),
                        "Exile",
                        new("Library", Player(Ir.PlayerKind.EachOpponent)),
                        new Ir.PlayerAction(
                            Player(Ir.PlayerKind.EachOpponent),
                            "Exile",
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)])))),
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Not(CardType.Land)])),
                            Free: true),
                        You)),
                Steps(
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.EachOpponent))),
                            4,
                            Binding: "#1")),
                    new Ir.DealDamage(
                        ThisCard,
                        [
                            new(
                                new Ir.TotalOf(new Ir.Reference("#1", "those cards"), "ManaValue"),
                                Player(Ir.PlayerKind.EachOpponent))]))],
            Chooser: Player(Ir.PlayerKind.EachOpponent)));
}
