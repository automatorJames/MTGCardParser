namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nacatl War-Pride, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Nacatl War-Pride</exampledoc>
[Fallback]
public class NacatlWarPrideRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature must be blocked by exactly one creature if able"];

    // It must be blocked, and by no more than one.
    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.MustBeBlocked(ThisCard),
            new Ir.CombatRestriction(
                ThisCard,
                ["BeBlocked"],
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]), new Ir.Bound(1, Ir.Comparison.Greater)))));
}
