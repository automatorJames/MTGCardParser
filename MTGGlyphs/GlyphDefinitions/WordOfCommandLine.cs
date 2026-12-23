namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Word of Command, held whole with what it means.</summary>
/// <exampledoc>Word of Command</exampledoc>
[WholeLine]
public class WordOfCommandLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at target opponent's hand and choose a card from it. you control that player until ", Nib.This, " finishes resolving. the player plays that card if able. while doing so, the player can activate mana abilities only if they're from lands that player controls and only if mana they produce is spent to activate other mana abilities of lands the player controls and/or to play that card. if the chosen card is cast as a spell, you control the player while that spell is resolving"];

    // Look at an opponent's hand and choose a card; controlling them, they play it if able, paying only with their lands, and you control them as it resolves.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        Zone: new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))))),
            new Ir.ChooseCards(
                You,
                1,
                new([Ir.ObjectKind.Card]),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
            new Ir.CommandPlay(new Ir.Reference("#1", "that player", "opponent"), new Ir.Reference(null, "that card", "card"))));
}
