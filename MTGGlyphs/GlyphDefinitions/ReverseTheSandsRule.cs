namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Reverse the Sands, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Reverse the Sands</exampledoc>
[Fallback]
public class ReverseTheSandsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["redistribute any number of players' life totals"];

    // Redistribute any number of players' life totals.
    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.ExchangeLifeTotals(Player(Ir.PlayerKind.EachPlayer)));
}
