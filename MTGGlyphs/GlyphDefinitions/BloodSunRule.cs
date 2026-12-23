namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Blood Sun, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Blood Sun</exampledoc>
[Fallback]
public class BloodSunRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["all lands lose all abilities except mana abilities"];

    // LoseAllAbilities.Except ManaAbilities.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.LoseAllAbilities(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land]), Binding: "#1"), "ManaAbilities"));
}
