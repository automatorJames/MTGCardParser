namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sorrow's Path, held whole with what it means.</summary>
/// <exampledoc>Sorrow's Path</exampledoc>
[WholeLine]
public class SorrowsPathLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: choose two target blocking creatures controlled by the same opponent. if each of those creatures could block all creatures that the other is blocking, remove both of them from combat. each one then blocks all creatures the other was blocking"];

    // The two trade their blocks, if each could take the other's.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.SwapBlocks(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], [CombatState.Blocking], With: [new Ir.SharedController("SameOpponent")]),
                2,
                Binding: "#1")));
}
