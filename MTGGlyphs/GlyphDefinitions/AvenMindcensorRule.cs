namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Aven Mindcensor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Aven Mindcensor</exampledoc>
[Fallback]
public class AvenMindcensorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if an opponent would search a library, that player searches the top four cards of that library instead"];

    // A standing search replacement (Game.SearchDepth): an opponent's search of any library looks only at its top four cards.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                Player(Ir.PlayerKind.AnyOpponent),
                new Ir.SearchLibrary(Player(Ir.PlayerKind.AnyOpponent), "Library", [])),
            new Ir.SearchLibrary(
                Player(Ir.PlayerKind.ThatPlayer),
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                        4)])));
}
