namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Karn Liberated, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Karn Liberated</exampledoc>
[Dependent]
public class KarnLiberatedEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["restart the game, leaving in exile all non-aura permanent cards exiled with karn"];

    // Restart the game, leaving Karn's exiled non-aura permanent cards in exile, then put them onto the battlefield under your control.
    public Ir.IrNode Means => new Ir.RestartGame(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [Ir.ObjectKind.Card],
                [CardType.Permanent, new("Aura", true, "EnchantmentType"), FromAmongCards.AmongExiledWithThis],
                Zone: new("Exile"))));
}
