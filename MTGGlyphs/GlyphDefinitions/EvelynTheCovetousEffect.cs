namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Evelyn, the Covetous, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Evelyn, the Covetous</exampledoc>
[Dependent]
public class EvelynTheCovetousEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top card of each player's library with a collection counter on it"];

    // Each player's top card exiled, each with a collection counter.
    public Ir.IrNode Means => Steps(
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.EachPlayer))),
                1,
                Binding: "#2")),
        new Ir.PutCounters(new Ir.Reference("#2", "those cards"), new("collection", 1)));
}
