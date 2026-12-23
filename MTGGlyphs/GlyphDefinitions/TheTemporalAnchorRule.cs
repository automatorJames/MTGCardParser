namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Temporal Anchor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Temporal Anchor</exampledoc>
[Fallback]
public class TheTemporalAnchorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you choose to put one or more cards on the bottom of your library while scrying, exile that many cards from the bottom of your library"];

    // Whenever you put one or more cards on the bottom of your library while scrying, exile that many cards from the bottom of your library.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "PutsCardsOnBottomWhileScrying"),
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([Ir.ObjectKind.Card], [Ir.Position.Bottom], Zone: new("Library", You)),
                new Ir.Special("ThatMany"))));
}
