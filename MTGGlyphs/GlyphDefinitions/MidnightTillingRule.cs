namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Midnight Tilling, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Midnight Tilling</exampledoc>
[Fallback]
public class MidnightTillingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["mill four cards, then you may return a permanent card from among them to your hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Mill(You, 4),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [CardType.Permanent, Ir.AffectedThisWay.MilledThisWay]),
                        1),
                    new("Hand", You)),
                You)));
}
