namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Uba Mask, held whole with what it means.</summary>
/// <exampledoc>Uba Mask</exampledoc>
[WholeLine]
public class UbaMaskLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a player would draw a card, that player exiles that card face up instead"];

    // The card that would be drawn: the top of that player's library, exiled face up.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(Player(Ir.PlayerKind.AnyPlayer), new Ir.Draw(Player(Ir.PlayerKind.AnyPlayer), 1)),
            new Ir.Instead(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                        1),
                    Manner: "FaceUp"))));
}
