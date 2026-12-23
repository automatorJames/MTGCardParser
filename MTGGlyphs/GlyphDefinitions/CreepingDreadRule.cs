namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Creeping Dread, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Creeping Dread</exampledoc>
[Fallback]
public class CreepingDreadRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent who discarded a card that shares a card type with the card you discarded loses 3 life"];

    // At your upkeep, each player discards a card; each opponent who discarded a card sharing a card type with the card you discarded loses 3 life.
    public Ir.IrNode Means => new Ir.LoseLife(
        new Ir.PlayerSelector(
            Ir.PlayerKind.EachOpponent,
            Where: new Ir.Happened(new Ir.NamedEvent("DiscardedCardSharingTypeWithYours"), "ThisTurn")),
        3);
}
