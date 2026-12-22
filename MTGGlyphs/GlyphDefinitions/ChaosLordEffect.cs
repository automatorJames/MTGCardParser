namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Chaos Lord, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Chaos Lord</exampledoc>
[Dependent]
public class ChaosLordEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent gains control of this creature if the number of permanents is even"];

    // Target opponent gains control of it if the number of permanents is even (Comparison.Even).
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.CompareCount(
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent]))),
            Ir.Comparison.Even,
            0),
        new Ir.GainControl(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#2"), ThisCard));
}
