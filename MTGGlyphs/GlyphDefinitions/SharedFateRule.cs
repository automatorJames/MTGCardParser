namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Shared Fate, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Shared Fate</exampledoc>
[Fallback]
public class SharedFateRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a player would draw a card, that player exiles the top card of one of their opponents' libraries face down instead"];

    // Draws become the top of the opponent's library, exiled face down by the drawer.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(Player(Ir.PlayerKind.AnyPlayer), new Ir.Draw(Player(Ir.PlayerKind.AnyPlayer), 1)),
            new Ir.Instead(
                new Ir.PlayerDoes(
                    Player(Ir.PlayerKind.ThatPlayer),
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.AnyOpponent))),
                            1),
                        Manner: "FaceDown")))));
}
