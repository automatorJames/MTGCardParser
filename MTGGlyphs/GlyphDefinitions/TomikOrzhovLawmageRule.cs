namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tomik, Orzhov Lawmage, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tomik, Orzhov Lawmage</exampledoc>
[Fallback]
public class TomikOrzhovLawmageRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["planeswalkers you control have \"no more than one creature can attack this planeswalker each combat"];

    // Planeswalkers you control have "no more than one creature can attack this planeswalker each combat.".
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Planeswalker], Controller: YouControl)),
            new Ir.StaticAbility(new Ir.CombatantLimit(1, "Attack", ThisCard))));
}
