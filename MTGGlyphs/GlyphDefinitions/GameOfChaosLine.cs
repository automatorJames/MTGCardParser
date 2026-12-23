namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Game of Chaos, held whole with what it means.</summary>
/// <exampledoc>Game of Chaos</exampledoc>
[WholeLine]
public class GameOfChaosLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["flip a coin. if you win the flip, you gain 1 life and target opponent loses 1 life, and you decide whether to flip again. if you lose the flip, you lose 1 life and that opponent gains 1 life, and that player decides whether to flip again. double the life stakes with each flip"];

    // Flips for doubling life stakes against target opponent.
    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.FlipCoinForStakes(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")));
}
