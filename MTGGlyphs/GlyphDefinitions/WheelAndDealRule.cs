namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wheel and Deal, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wheel and Deal</exampledoc>
[Fallback]
public class WheelAndDealRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["any number of target opponents each discard their hands, then draw seven cards"];

    // 'any number of target opponents' as a target opponent.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Discard(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"), new Ir.Special("All")),
            new Ir.Draw(Player(Ir.PlayerKind.ThatPlayer), 7)));
}
