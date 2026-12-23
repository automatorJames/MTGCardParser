namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Chandra's Phoenix, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Chandra's Phoenix</exampledoc>
[Fallback]
public class ChandrasPhoenixRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent is dealt damage by a red instant or sorcery spell you control or by a red planeswalker you control, return this card from your graveyard to your hand"];

    // Triggers from the graveyard.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Spell],
                            [ManaColor.Red],
                            YouControl,
                            [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])])),
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Planeswalker], [ManaColor.Red], YouControl))],
                Ir.Connective.Or),
            ["DealsDamageToAnOpponent"]),
        new Ir.ChangeZone(ThisCard, new("Hand", You)));
}
