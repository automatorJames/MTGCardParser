namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Rampaging Raptor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rampaging Raptor</exampledoc>
[Dependent]
public class RampagingRaptorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it deals that much damage to target planeswalker that player controls or battle that player protects"];

    // 'battle that player protects' written as a battle that player controls.
    public Ir.IrNode Means => new Ir.DealDamage(
        ThisCard,
        [
            new(
                new Ir.Special("ThatMuch"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Planeswalker, CardType.Battle], Controller: new(Player(Ir.PlayerKind.ThatPlayer)))))]);
}
