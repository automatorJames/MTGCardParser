namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fevered Suspicion, held whole with what it means.</summary>
/// <exampledoc>Fevered Suspicion</exampledoc>
[WholeLine]
public class FeveredSuspicionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent exiles cards from the top of their library until they exile a nonland card. you may cast any number of spells from among those nonland cards without paying their mana costs"];

    public Ir.IrNode Means => new Ir.SpellAbility(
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
                You)));
}
