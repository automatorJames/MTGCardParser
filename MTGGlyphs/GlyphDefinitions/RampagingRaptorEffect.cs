namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Rampaging Raptor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rampaging Raptor</exampledoc>
[Dependent]
public class RampagingRaptorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it deals that much damage to target planeswalker that player controls or battle that player protects"];

    // One target, of either kind.
    public Ir.IrNode Means => new Ir.DealDamage(
        ThisCard,
        [
            new(
                new Ir.Special("ThatMuch"),
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Planeswalker], Controller: new(Player(Ir.PlayerKind.ThatPlayer)))),
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Battle], Controller: new(Player(Ir.PlayerKind.ThatPlayer), "Protect")))],
                    Ir.Connective.Or))]);
}
