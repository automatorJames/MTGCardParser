namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Breaking Wave, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Breaking Wave</exampledoc>
[Fallback]
public class BreakingWaveRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["simultaneously untap all tapped creatures and tap all untapped creatures"];

    // 'simultaneously' as two steps selecting by prior state.
    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.ToggleTapped(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]))));
}
