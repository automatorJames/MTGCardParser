namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Duskmantle Guildmage, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Duskmantle Guildmage</exampledoc>
[Dependent]
public class DuskmantleGuildmageEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a card is put into an opponent's graveyard from anywhere this turn, that player loses 1 life"];

    public Ir.IrNode Means => new Ir.Lasting(
        new Ir.Delayed(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card])),
                ["IsPutIntoAGraveyardFromAnywhere"],
                ZoneOwner: Player(Ir.PlayerKind.AnyOpponent)),
            new Ir.LoseLife(Player(Ir.PlayerKind.ThatPlayer), 1)),
        new Ir.ThisTurn());
}
