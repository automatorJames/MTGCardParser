namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Bumi, Unleashed, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Bumi, Unleashed</exampledoc>
[Fallback]
public class BumiUnleashedRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["only land creatures can attack during that combat phase"];

    // 'during that combat phase' as the rest of this turn.
    public Ir.IrNode Means => new Ir.CombatRestriction(
        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Not(CardType.Land)]), Binding: "#2"),
        ["Attack"],
        Duration: new Ir.ThisTurn());
}
