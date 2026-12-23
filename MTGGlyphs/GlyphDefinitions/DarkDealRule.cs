namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dark Deal, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Dark Deal</exampledoc>
[Fallback]
public class DarkDealRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player discards all the cards in their hand, then draws that many cards minus one"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Discard(Player(Ir.PlayerKind.EachPlayer), new Ir.Special("All")),
            new Ir.Draw(Player(Ir.PlayerKind.EachPlayer), new Ir.Arithmetic(new Ir.Special("ThatMany"), "Minus", 1))));
}
