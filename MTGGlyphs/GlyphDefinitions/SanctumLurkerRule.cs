namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sanctum Lurker, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sanctum Lurker</exampledoc>
[Fallback]
public class SanctumLurkerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["planeswalkers you control aren't put into their owners' graveyards for having 0 loyalty"];

    // Your planeswalkers stay with 0 loyalty.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.StateRuleExemption(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Planeswalker], Controller: YouControl)),
            "ZeroLoyalty"));
}
